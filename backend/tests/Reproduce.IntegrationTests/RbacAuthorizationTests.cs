using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Reproduce.Domain.Enums;
using Reproduce.Infrastructure.Persistence;

namespace Reproduce.IntegrationTests;

public class RbacAuthorizationTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;
    private readonly ApiFactory _factory;

    public RbacAuthorizationTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<string> CreateSuperAdminTokenAsync()
    {
        var email = $"sa-{Guid.NewGuid():N}@kinetixqa.dev";
        await _client.PostAsJsonAsync("/api/v1/auth/register", new { email, password = "Password123!", fullName = "Super Admin" });
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ReproduceDbContext>();
        db.Users.First(u => u.Email == email).IsSuperAdmin = true;
        db.SaveChanges();
        var login = await _client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "Password123!" });
        login.EnsureSuccessStatusCode();
        var json = await login.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("data").GetProperty("accessToken").GetString()!;
    }

    [Fact]
    public async Task AllFourRoles_EnforceProjectIsolation_Tasks_Permissions_And_Suspension()
    {
        // 0. Unauthenticated returns 401
        var unauth = await _client.GetAsync("/api/v1/projects");
        unauth.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var saToken = await CreateSuperAdminTokenAsync();

        // 1. Register Org & Org Admin
        var adminEmail = $"admin-{Guid.NewGuid():N}@org.dev";
        var reg = await _client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = adminEmail,
            password = "Password123!",
            fullName = "Org Admin",
            organizationName = "FinTech Corp"
        });
        reg.EnsureSuccessStatusCode();
        var regJson = await reg.Content.ReadFromJsonAsync<JsonElement>();
        var adminToken = regJson.GetProperty("data").GetProperty("accessToken").GetString()!;
        var orgId = regJson.GetProperty("data").GetProperty("organizations")[0].GetProperty("id").GetGuid();

        // Approve via Super Admin
        using (var req = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/super-admin/organizations/{orgId}/approve"))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", saToken);
            (await _client.SendAsync(req)).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // Org Admin cannot access Super Admin portal
        using (var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/super-admin/organizations"))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
            (await _client.SendAsync(req)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        // Org Admin creates Project A and Project B
        Guid projAId, projBId;
        using (var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/projects"))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
            req.Content = JsonContent.Create(new { name = "MoneyWise", key = "MW", baseUrl = "https://mw.example.com" });
            var resp = await _client.SendAsync(req);
            resp.EnsureSuccessStatusCode();
            projAId = (await resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("id").GetGuid();
        }
        using (var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/projects"))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
            req.Content = JsonContent.Create(new { name = "Finora", key = "FIN", baseUrl = "https://finora.example.com" });
            var resp = await _client.SendAsync(req);
            resp.EnsureSuccessStatusCode();
            projBId = (await resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("id").GetGuid();
        }

        // Add Team Lead (Role 3) & Tester (Role 4) directly via Org Admin
        var leadEmail = $"lead-{Guid.NewGuid():N}@org.dev";
        var testerEmail = $"tester-{Guid.NewGuid():N}@org.dev";
        Guid leadUserId, testerUserId;

        using (var req = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/organizations/{orgId}/members/direct"))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
            req.Content = JsonContent.Create(new { email = leadEmail, fullName = "Team Lead", role = 3, password = "Password123!" });
            var resp = await _client.SendAsync(req);
            resp.EnsureSuccessStatusCode();
            leadUserId = (await resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("userId").GetGuid();
        }
        using (var req = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/organizations/{orgId}/members/direct"))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
            req.Content = JsonContent.Create(new { email = testerEmail, fullName = "QA Tester", role = 4, password = "Password123!" });
            var resp = await _client.SendAsync(req);
            resp.EnsureSuccessStatusCode();
            testerUserId = (await resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("userId").GetGuid();
        }

        // Assign both ONLY to Project A (not Project B)
        foreach (var (uid, r) in new[] { (leadUserId, 3), (testerUserId, 4) })
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/projects/{projAId}/members");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
            req.Content = JsonContent.Create(new { userId = uid, assignedRole = r });
            (await _client.SendAsync(req)).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        var leadLogin = await _client.PostAsJsonAsync("/api/v1/auth/login", new { email = leadEmail, password = "Password123!" });
        var leadToken = (await leadLogin.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("accessToken").GetString()!;
        var testerLogin = await _client.PostAsJsonAsync("/api/v1/auth/login", new { email = testerEmail, password = "Password123!" });
        var testerToken = (await testerLogin.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("accessToken").GetString()!;

        // 2. Team Lead sees only Project A, cannot access Project B, cannot create projects
        using (var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/projects"))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", leadToken);
            var list = (await (await _client.SendAsync(req)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
            list.GetArrayLength().Should().Be(1);
            list[0].GetProperty("id").GetGuid().Should().Be(projAId);
        }
        using (var req = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/projects/{projBId}"))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", leadToken);
            (await _client.SendAsync(req)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
        using (var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/projects"))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", leadToken);
            req.Content = JsonContent.Create(new { name = "Rogue", key = "ROG", baseUrl = "https://x.com" });
            (await _client.SendAsync(req)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        // Team Lead assigns a task to Tester on Project A
        Guid taskId;
        using (var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/tasks"))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", leadToken);
            req.Content = JsonContent.Create(new { projectId = projAId, title = "Verify Login", assignedToUserId = testerUserId });
            var resp = await _client.SendAsync(req);
            resp.StatusCode.Should().Be(HttpStatusCode.OK);
            taskId = (await resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("id").GetGuid();
        }

        // 3. Tester cannot assign tasks, cannot access Project B, CAN update own task status
        using (var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/tasks"))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", testerToken);
            req.Content = JsonContent.Create(new { projectId = projAId, title = "Unauthorized", assignedToUserId = leadUserId });
            (await _client.SendAsync(req)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
        using (var req = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/tasks/{taskId}/status"))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", testerToken);
            req.Content = JsonContent.Create(new { status = TestingTaskStatus.Completed });
            (await _client.SendAsync(req)).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // 4. Revoking Tester's project membership immediately blocks access
        using (var req = new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/projects/{projAId}/members/{testerUserId}"))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
            (await _client.SendAsync(req)).StatusCode.Should().Be(HttpStatusCode.OK);
        }
        using (var req = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/projects/{projAId}"))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", testerToken);
            (await _client.SendAsync(req)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        // 5. Suspending organization blocks Org Admin, restoring restores access
        using (var req = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/super-admin/organizations/{orgId}/status"))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", saToken);
            req.Content = JsonContent.Create(new { status = OrganizationStatus.Suspended });
            (await _client.SendAsync(req)).StatusCode.Should().Be(HttpStatusCode.OK);
        }
        using (var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/projects"))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
            (await _client.SendAsync(req)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
        using (var req = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/super-admin/organizations/{orgId}/status"))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", saToken);
            req.Content = JsonContent.Create(new { status = OrganizationStatus.Active });
            (await _client.SendAsync(req)).StatusCode.Should().Be(HttpStatusCode.OK);
        }
        using (var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/projects"))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
            (await _client.SendAsync(req)).StatusCode.Should().Be(HttpStatusCode.OK);
        }
    }
}
