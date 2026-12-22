using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Reproduce.Domain.Entities;
using Reproduce.Domain.Enums;
using Reproduce.Infrastructure.Persistence;

namespace Reproduce.IntegrationTests;

public class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = $"ReproduceTest_{Guid.NewGuid()}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("UseInMemoryDatabase", "true");
        builder.UseSetting("InMemoryDatabaseName", _dbName);
        builder.UseSetting("Jwt:SigningKey", "IntegrationTestSigningKey_AtLeast32Characters!");
    }
}

public class AuthAndTenantIsolationTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;
    private readonly ApiFactory _factory;

    public AuthAndTenantIsolationTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private void ApproveOrganization(Guid orgId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ReproduceDbContext>();
        var org = db.Organizations.First(o => o.Id == orgId);
        org.Status = OrganizationStatus.Active;
        org.ApprovedAt = DateTime.UtcNow;
        db.SaveChanges();
    }

    [Fact]
    public async Task HealthCheck_ReturnsOk()
    {
        var resp = await _client.GetAsync("/health");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task UnauthenticatedProjectsRequest_ReturnsUnauthorized()
    {
        var resp = await _client.GetAsync("/api/v1/projects");
        resp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TenantIsolation_UserInOrgA_CannotAccessOrgBProjects()
    {
        // Register User A in Org A
        var regA = await _client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = $"a-{Guid.NewGuid():N}@acme.com",
            password = "Password123!",
            fullName = "Alice A",
            organizationName = "Org Alpha"
        });
        regA.StatusCode.Should().Be(HttpStatusCode.OK);
        var jsonA = await regA.Content.ReadFromJsonAsync<ApiEnvelope<AuthPayload>>();

        // Register User B in Org B
        var regB = await _client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = $"b-{Guid.NewGuid():N}@beta.com",
            password = "Password123!",
            fullName = "Bob B",
            organizationName = "Org Beta"
        });
        regB.StatusCode.Should().Be(HttpStatusCode.OK);
        var jsonB = await regB.Content.ReadFromJsonAsync<ApiEnvelope<AuthPayload>>();
        var orgBId = jsonB!.Data.Organizations[0].Id;

        // User A attempts to query Org B's projects via X-Organization-Id or query param
        using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/projects?organizationId={orgBId}");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jsonA!.Data.AccessToken);
        var forbiddenResp = await _client.SendAsync(req);

        forbiddenResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task FullLifecycle_Register_CreateSession_GenerateBug_And_DashboardAnalytics()
    {
        var reg = await _client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = $"qa-{Guid.NewGuid():N}@acme.com",
            password = "Password123!",
            fullName = "Meera QA",
            organizationName = "Acme QA"
        });
        reg.EnsureSuccessStatusCode();
        var auth = (await reg.Content.ReadFromJsonAsync<ApiEnvelope<AuthPayload>>())!.Data;
        ApproveOrganization(auth.Organizations[0].Id);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

        var projectsResp = await _client.GetFromJsonAsync<ApiEnvelope<List<IdItem>>>("/api/v1/projects");
        var projectId = projectsResp!.Data[0].Id;

        // Start session
        var sessResp = await _client.PostAsJsonAsync("/api/v1/sessions", new
        {
            projectId,
            title = "Employee Form Bug",
            applicationUrl = "https://staging.acme.example/employees/new",
            browserName = "Chrome",
            browserVersion = "131",
            operatingSystem = "Windows",
            viewportWidth = 1440,
            viewportHeight = 900
        });
        sessResp.EnsureSuccessStatusCode();
        var sessionId = (await sessResp.Content.ReadFromJsonAsync<ApiEnvelope<IdItem>>())!.Data.Id;

        // Ingest step + 500 error
        var evResp = await _client.PostAsJsonAsync($"/api/v1/sessions/{sessionId}/events", new
        {
            steps = new[] { new { stepOrder = 1, actionType = 2, description = "Click Save", recordedAt = DateTime.UtcNow, elapsedMs = 100L } },
            networkLogs = new[] { new { method = "POST", url = "https://staging.acme.example/api/employees", statusCode = 500, isFailure = true, durationMs = 55L, responseBodyUnavailable = false, timestamp = DateTime.UtcNow } },
            consoleLogs = new[] { new { level = "error", message = "SQL error near 'Brien'", timestamp = DateTime.UtcNow } }
        });
        evResp.EnsureSuccessStatusCode();

        // Auto-generate bug
        var bugResp = await _client.PostAsJsonAsync($"/api/v1/sessions/{sessionId}/generate-bug", new { });
        bugResp.EnsureSuccessStatusCode();

        // Verify analytics reflects real data
        var dashResp = await _client.GetAsync("/api/v1/analytics/dashboard");
        dashResp.EnsureSuccessStatusCode();
        var dashText = await dashResp.Content.ReadAsStringAsync();
        dashText.Should().Contain("\"totalSessions\":1").And.Contain("\"totalBugs\":1");
    }

    [Fact]
    public async Task UniversalFieldTesting_RequiresExplicitAuthorizationConfirmation()
    {
        var reg = await _client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = $"ft-{Guid.NewGuid():N}@acme.com",
            password = "Password123!",
            fullName = "Field Tester",
            organizationName = "Field Org"
        });
        reg.EnsureSuccessStatusCode();
        var auth = (await reg.Content.ReadFromJsonAsync<ApiEnvelope<AuthPayload>>())!.Data;
        ApproveOrganization(auth.Organizations[0].Id);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var projectsResp = await _client.GetFromJsonAsync<ApiEnvelope<List<IdItem>>>("/api/v1/projects");
        var projectId = projectsResp!.Data[0].Id;
        var envsResp = await _client.GetFromJsonAsync<ApiEnvelope<List<IdItem>>>($"/api/v1/environments?projectId={projectId}");
        var envId = envsResp!.Data[0].Id;

        var resp = await _client.PostAsJsonAsync("/api/v1/field-testing/run", new
        {
            projectId,
            environmentId = envId,
            targetUrl = "http://localhost:4200/register",
            mode = 1,
            confirmAuthorized = false
        });
        resp.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var auditResp = await _client.PostAsJsonAsync("/api/v1/field-testing/app-audit", new
        {
            projectId,
            environmentId = envId,
            targetUrl = "http://localhost:4200/register",
            confirmAuthorized = false
        });
        auditResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task SuperAdmin_ApprovalWorkflow_EnforcesPendingBlockAndProjectIsolation()
    {
        var orgAdminEmail = $"pending-{Guid.NewGuid():N}@acme.com";
        var reg = await _client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = orgAdminEmail,
            password = "Password123!",
            fullName = "Pending Owner",
            organizationName = "Pending Org"
        });
        reg.EnsureSuccessStatusCode();
        var auth = (await reg.Content.ReadFromJsonAsync<ApiEnvelope<AuthPayload>>())!.Data;
        var orgId = auth.Organizations[0].Id;

        // 1. Pending org is blocked from workspace endpoints
        using (var reqPending = new HttpRequestMessage(HttpMethod.Get, "/api/v1/projects"))
        {
            reqPending.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
            var pendingResp = await _client.SendAsync(reqPending);
            pendingResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        // 2. Non-super-admin is blocked from super-admin endpoints
        using (var reqNonSa = new HttpRequestMessage(HttpMethod.Get, "/api/v1/super-admin/organizations"))
        {
            reqNonSa.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
            var nonSaResp = await _client.SendAsync(reqNonSa);
            nonSaResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        // 3. Create a Super Admin user and approve the org via Super Admin API
        var saEmail = $"super-{Guid.NewGuid():N}@kinetixqa.dev";
        var saReg = await _client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = saEmail,
            password = "Password123!",
            fullName = "Super Admin"
        });
        saReg.EnsureSuccessStatusCode();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ReproduceDbContext>();
            var saUser = db.Users.First(u => u.Email == saEmail);
            saUser.IsSuperAdmin = true;
            db.SaveChanges();
        }
        var saLogin = await _client.PostAsJsonAsync("/api/v1/auth/login", new { email = saEmail, password = "Password123!" });
        saLogin.EnsureSuccessStatusCode();
        var saToken = (await saLogin.Content.ReadFromJsonAsync<ApiEnvelope<AuthPayload>>())!.Data.AccessToken;

        using (var approveReq = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/super-admin/organizations/{orgId}/approve"))
        {
            approveReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", saToken);
            var approveResp = await _client.SendAsync(approveReq);
            approveResp.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // 4. Now org admin can access projects
        using (var reqApproved = new HttpRequestMessage(HttpMethod.Get, "/api/v1/projects"))
        {
            reqApproved.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
            var approvedResp = await _client.SendAsync(reqApproved);
            approvedResp.StatusCode.Should().Be(HttpStatusCode.OK);
        }
    }

    private record ApiEnvelope<T>(bool Success, T Data);
    private record AuthPayload(string AccessToken, List<IdItem> Organizations);
    private record IdItem(Guid Id);
}
