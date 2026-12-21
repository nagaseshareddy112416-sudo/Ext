using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Reproduce.Application.Common.Interfaces;

namespace Reproduce.Infrastructure.Storage;

public class SupabaseStorageService : IStorageService
{
    private readonly HttpClient _http;
    private readonly IConfiguration _config;
    private readonly ILogger<SupabaseStorageService> _logger;

    public SupabaseStorageService(HttpClient http, IConfiguration config, ILogger<SupabaseStorageService> logger)
    {
        _http = http;
        _config = config;
        _logger = logger;
    }

    private string? SupabaseUrl => _config["Supabase:Url"]?.TrimEnd('/');
    private string? ServiceRoleKey => _config["Supabase:ServiceRoleKey"];
    private string Bucket => _config["Supabase:StorageBucket"] ?? "reproduce-artifacts";

    private bool IsConfigured =>
        !string.IsNullOrWhiteSpace(SupabaseUrl) &&
        !SupabaseUrl.Contains("your-project-ref", StringComparison.OrdinalIgnoreCase) &&
        !string.IsNullOrWhiteSpace(ServiceRoleKey) &&
        !ServiceRoleKey.StartsWith("CHANGE_ME", StringComparison.OrdinalIgnoreCase);

    public async Task<string> UploadAsync(string path, Stream content, string contentType, CancellationToken ct = default)
    {
        var cleanPath = path.TrimStart('/');
        if (!IsConfigured)
        {
            // Local dev fallback when Supabase Storage credentials are not yet configured
            var localRoot = Path.Combine(AppContext.BaseDirectory, "local_artifacts");
            var fullPath = Path.Combine(localRoot, cleanPath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            await using var fs = File.Create(fullPath);
            await content.CopyToAsync(fs, ct);
            _logger.LogDebug("Saved artifact locally to {Path} (Supabase Storage not configured)", fullPath);
            return cleanPath;
        }

        using var ms = new MemoryStream();
        await content.CopyToAsync(ms, ct);
        var bytes = ms.ToArray();

        var resp = await SendUploadRequestAsync(cleanPath, bytes, contentType, ct);
        if (!resp.IsSuccessStatusCode)
        {
            var err = await resp.Content.ReadAsStringAsync(ct);
            if (err.Contains("NoSuchBucket", StringComparison.OrdinalIgnoreCase) || err.Contains("Bucket not found", StringComparison.OrdinalIgnoreCase))
            {
                await EnsureBucketExistsAsync(ct);
                resp = await SendUploadRequestAsync(cleanPath, bytes, contentType, ct);
                if (resp.IsSuccessStatusCode) return cleanPath;
                err = await resp.Content.ReadAsStringAsync(ct);
            }
            _logger.LogError("Supabase upload failed ({Status}): {Error}", resp.StatusCode, err);
            throw new InvalidOperationException($"Storage upload failed with status {(int)resp.StatusCode}");
        }

        return cleanPath;
    }

    private async Task<HttpResponseMessage> SendUploadRequestAsync(string cleanPath, byte[] bytes, string contentType, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, $"{SupabaseUrl}/storage/v1/object/{Bucket}/{cleanPath}");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ServiceRoleKey);
        req.Headers.Add("apikey", ServiceRoleKey);
        req.Headers.Add("x-upsert", "true");
        req.Content = new ByteArrayContent(bytes);
        req.Content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return await _http.SendAsync(req, ct);
    }

    private async Task EnsureBucketExistsAsync(CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, $"{SupabaseUrl}/storage/v1/bucket");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ServiceRoleKey);
        req.Headers.Add("apikey", ServiceRoleKey);
        req.Content = new StringContent(JsonSerializer.Serialize(new { id = Bucket, name = Bucket, @public = false }), Encoding.UTF8, "application/json");
        var resp = await _http.SendAsync(req, ct);
        _logger.LogInformation("Created Supabase Storage bucket {Bucket}: {Status}", Bucket, resp.StatusCode);
    }

    public async Task<string> GetSignedUrlAsync(string path, int expiresInSeconds = 3600, CancellationToken ct = default)
    {
        var cleanPath = path.TrimStart('/');
        if (!IsConfigured)
        {
            return $"/api/v1/artifacts/local/{Uri.EscapeDataString(cleanPath)}";
        }

        using var req = new HttpRequestMessage(HttpMethod.Post, $"{SupabaseUrl}/storage/v1/object/sign/{Bucket}/{cleanPath}");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ServiceRoleKey);
        req.Headers.Add("apikey", ServiceRoleKey);
        req.Content = new StringContent(JsonSerializer.Serialize(new { expiresIn = expiresInSeconds }), Encoding.UTF8, "application/json");

        var resp = await _http.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();
        var json = await resp.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(json);
        var signedPath = doc.RootElement.GetProperty("signedURL").GetString();
        return $"{SupabaseUrl}/storage/v1{signedPath}";
    }

    public async Task DeleteAsync(string path, CancellationToken ct = default)
    {
        var cleanPath = path.TrimStart('/');
        if (!IsConfigured)
        {
            var localRoot = Path.Combine(AppContext.BaseDirectory, "local_artifacts");
            var fullPath = Path.Combine(localRoot, cleanPath.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(fullPath)) File.Delete(fullPath);
            return;
        }

        using var req = new HttpRequestMessage(HttpMethod.Delete, $"{SupabaseUrl}/storage/v1/object/{Bucket}/{cleanPath}");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ServiceRoleKey);
        req.Headers.Add("apikey", ServiceRoleKey);
        await _http.SendAsync(req, ct);
    }
}
