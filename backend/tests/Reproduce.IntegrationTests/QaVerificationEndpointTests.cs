using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Reproduce.Domain.Enums;
using Reproduce.Infrastructure.Persistence;

namespace Reproduce.IntegrationTests;

public class QaVerificationEndpointTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;
    private readonly ApiFactory _factory;

    public QaVerificationEndpointTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task SelfTestFixtures_ReturnDeterministicHttpCodes()
    {
        var resp422 = await _client.GetAsync("/api/v1/qa-verification/self-test-fixtures/422");
        resp422.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var resp500 = await _client.GetAsync("/api/v1/qa-verification/self-test-fixtures/500");
        resp500.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
    }

    [Fact]
    public async Task RunVerificationAndReleaseGate_PersistsAndReturnsDashboard()
    {
        var reg = await _client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = $"qa-verify-{Guid.NewGuid():N}@reproduce.dev",
            password = "StrongPassword123!",
            fullName = "QA Verifier",
            organizationName = "Reproduce SelfTest Org"
        });
        reg.StatusCode.Should().Be(HttpStatusCode.OK);
        var regJson = await reg.Content.ReadFromJsonAsync<JsonElement>();
        var token = regJson.GetProperty("data").GetProperty("accessToken").GetString()!;
        var orgId = regJson.GetProperty("data").GetProperty("organizations")[0].GetProperty("id").GetString()!;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ReproduceDbContext>();
            var org = db.Organizations.First(o => o.Id == Guid.Parse(orgId));
            org.Status = OrganizationStatus.Active;
            db.SaveChanges();
        }

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        _client.DefaultRequestHeaders.Remove("X-Organization-Id");
        _client.DefaultRequestHeaders.Add("X-Organization-Id", orgId);

        var runResp = await _client.PostAsync("/api/v1/qa-verification/run", null);
        runResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var runJson = await runResp.Content.ReadFromJsonAsync<JsonElement>();
        var data = runJson.GetProperty("data");
        data.GetProperty("totalChecks").GetInt32().Should().BeGreaterThan(20);
        data.GetProperty("failedChecks").GetInt32().Should().Be(0);
        data.GetProperty("releaseGatePassed").GetBoolean().Should().BeTrue();

        var dashResp = await _client.GetAsync("/api/v1/qa-verification/dashboard");
        dashResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var dashJson = await dashResp.Content.ReadFromJsonAsync<JsonElement>();
        dashJson.GetProperty("data").GetProperty("hasData").GetBoolean().Should().BeTrue();
    }
}
