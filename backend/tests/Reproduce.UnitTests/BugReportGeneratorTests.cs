using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Reproduce.Application.DTOs;
using Reproduce.Application.Services;
using Reproduce.Domain.Entities;
using Reproduce.Domain.Enums;
using Reproduce.Infrastructure.Persistence;

namespace Reproduce.UnitTests;

public class BugReportGeneratorTests
{
    private static ReproduceDbContext CreateDb()
    {
        var opts = new DbContextOptionsBuilder<ReproduceDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ReproduceDbContext(opts);
    }

    [Fact]
    public async Task GenerateFromSession_WithFailedPostAndConsoleError_CreatesCriticalBugReport()
    {
        await using var db = CreateDb();
        var org = new Organization { Name = "Acme", Slug = "acme" };
        var user = new User { Email = "tester@acme.com", FullName = "Meera", PasswordHash = "hash" };
        var project = new Project { Organization = org, Name = "HR Portal", Key = "HR", BaseUrl = "https://staging.acme.example" };
        var env = new ProjectEnvironment { OrganizationId = org.Id, Project = project, Name = "Staging", Type = EnvironmentType.Staging, BaseUrl = "https://staging.acme.example" };
        var session = new BrowserSession
        {
            OrganizationId = org.Id,
            Project = project,
            Environment = env,
            User = user,
            Title = "New employee form",
            ApplicationUrl = "https://staging.acme.example/employees/new",
            BrowserName = "Chrome",
            BrowserVersion = "131",
            OperatingSystem = "Windows"
        };
        session.Steps.Add(new SessionStep { OrganizationId = org.Id, StepOrder = 1, ActionType = StepActionType.Input, Description = "Enter Name", InputValue = "Sinéad O'Brien" });
        session.NetworkLogs.Add(new SessionNetworkLog { OrganizationId = org.Id, Method = "POST", Url = "https://staging.acme.example/api/employees", StatusCode = 500, IsFailure = true, DurationMs = 42 });
        session.ConsoleLogs.Add(new SessionConsoleLog { OrganizationId = org.Id, Level = "error", Message = "SQL error: unterminated quoted string" });

        db.AddRange(org, user, project, env, session);
        await db.SaveChangesAsync();

        var sut = new BugReportGeneratorService(db);
        var bug = await sut.GenerateFromSessionAsync(session.Id, user.Id, new GenerateBugFromSessionRequest(null, null, null, null, null, null));

        bug.BugKey.Should().Be("HR-1");
        bug.Severity.Should().Be(BugSeverity.Critical);
        bug.Title.Should().Contain("POST /api/employees").And.Contain("500");
        bug.StepsToReproduceMarkdown.Should().Contain("Sinéad O'Brien");
        bug.ActualResult.Should().Contain("HTTP 500");
    }
}
