using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Application.Common.Models;
using Reproduce.Domain.Enums;

namespace Reproduce.API.Controllers;

[ApiController]
[Route("api/v1/analytics")]
[Authorize]
public class AnalyticsController : ControllerBase
{
    private readonly IApplicationDbContext _db;
    private readonly ITenantAuthorizationService _tenantAuth;

    public AnalyticsController(IApplicationDbContext db, ITenantAuthorizationService tenantAuth)
    {
        _db = db;
        _tenantAuth = tenantAuth;
    }

    [HttpGet("dashboard")]
    public async Task<ActionResult<ApiResponse<object>>> GetDashboard(
        [FromQuery] Guid? organizationId,
        [FromQuery] Guid? projectId,
        [FromQuery] Guid? environmentId,
        [FromQuery] BugSeverity? severity,
        [FromQuery] BugStatus? status,
        [FromQuery] int days = 30,
        CancellationToken ct = default)
    {
        var orgId = await _tenantAuth.ResolveAndAuthorizeOrganizationAsync(organizationId, null, ct);
        var allowedProjectIds = await _tenantAuth.GetAuthorizedProjectIdsAsync(orgId, ct);
        var since = DateTime.UtcNow.AddDays(-Math.Clamp(days, 1, 365));

        var bugQuery = _db.BugReports.AsNoTracking().Where(b => b.OrganizationId == orgId && b.CreatedAt >= since);
        var sessionQuery = _db.BrowserSessions.AsNoTracking().Where(s => s.OrganizationId == orgId && s.StartedAt >= since);
        var testRunQuery = _db.TestRuns.AsNoTracking().Where(t => t.OrganizationId == orgId && t.CreatedAt >= since);

        if (projectId.HasValue)
        {
            await _tenantAuth.EnsureProjectAccessAsync(projectId.Value, null, ct);
            bugQuery = bugQuery.Where(b => b.ProjectId == projectId.Value);
            sessionQuery = sessionQuery.Where(s => s.ProjectId == projectId.Value);
            testRunQuery = testRunQuery.Where(t => t.ProjectId == projectId.Value);
        }
        else if (allowedProjectIds is not null)
        {
            bugQuery = bugQuery.Where(b => allowedProjectIds.Contains(b.ProjectId));
            sessionQuery = sessionQuery.Where(s => allowedProjectIds.Contains(s.ProjectId));
            testRunQuery = testRunQuery.Where(t => allowedProjectIds.Contains(t.ProjectId));
        }
        if (environmentId.HasValue)
        {
            bugQuery = bugQuery.Where(b => b.EnvironmentId == environmentId.Value);
            sessionQuery = sessionQuery.Where(s => s.EnvironmentId == environmentId.Value);
            testRunQuery = testRunQuery.Where(t => t.EnvironmentId == environmentId.Value);
        }
        if (severity.HasValue) bugQuery = bugQuery.Where(b => b.Severity == severity.Value);
        if (status.HasValue) bugQuery = bugQuery.Where(b => b.Status == status.Value);

        var bugs = await bugQuery.Select(b => new
        {
            b.Id, b.BugKey, b.Title, b.Status, b.Severity, b.ProjectId,
            ProjectName = b.Project.Name,
            EnvironmentName = b.Environment != null ? b.Environment.Name : "Unspecified",
            b.BrowserName, b.CreatedAt, b.ClosedAt, b.ReopenCount
        }).ToListAsync(ct);

        var totalSessions = await sessionQuery.CountAsync(ct);
        var totalBugs = bugs.Count;
        var openBugs = bugs.Count(b => b.Status != BugStatus.Closed && b.Status != BugStatus.Verified);
        var criticalBugs = bugs.Count(b => b.Severity == BugSeverity.Critical && b.Status != BugStatus.Closed);
        var reproducedBugs = bugs.Count(b => b.Status == BugStatus.Reproduced);
        var fixedBugs = bugs.Count(b => b.Status == BugStatus.Fixed);
        var pendingVerification = bugs.Count(b => b.Status == BugStatus.ReadyForVerification);
        var reopenedBugs = bugs.Count(b => b.ReopenCount > 0);

        var resolvedWithTimes = bugs.Where(b => b.ClosedAt.HasValue).ToList();
        var avgResolutionHours = resolvedWithTimes.Count > 0
            ? Math.Round(resolvedWithTimes.Average(b => (b.ClosedAt!.Value - b.CreatedAt).TotalHours), 1)
            : 0.0;

        var testStats = await testRunQuery.Select(r => new { r.TotalCases, r.PassedCount, r.FailedCount }).ToListAsync(ct);
        var totalTestCases = testStats.Sum(t => t.TotalCases);
        var testPassRate = totalTestCases > 0 ? Math.Round(testStats.Sum(t => t.PassedCount) * 100.0 / totalTestCases, 1) : 0.0;

        var replayStats = await _db.ReplayRuns.AsNoTracking()
            .Where(r => r.OrganizationId == orgId && r.CreatedAt >= since)
            .Select(r => new { r.ReproducedIssue })
            .ToListAsync(ct);
        var reproductionSuccessRate = replayStats.Count > 0
            ? Math.Round(replayStats.Count(r => r.ReproducedIssue) * 100.0 / replayStats.Count, 1)
            : 0.0;

        var bySeverity = Enum.GetValues<BugSeverity>().Select(s => new { Severity = s.ToString(), Count = bugs.Count(b => b.Severity == s) });
        var byProject = bugs.GroupBy(b => b.ProjectName).Select(g => new { Project = g.Key, Count = g.Count() });
        var byEnvironment = bugs.GroupBy(b => b.EnvironmentName).Select(g => new { Environment = g.Key, Count = g.Count() });
        var byBrowser = bugs.GroupBy(b => string.IsNullOrWhiteSpace(b.BrowserName) ? "Unknown" : b.BrowserName)
            .Select(g => new { Browser = g.Key, Count = g.Count() });

        var trends = bugs.GroupBy(b => b.CreatedAt.Date)
            .OrderBy(g => g.Key)
            .Select(g => new { Date = g.Key.ToString("yyyy-MM-dd"), Count = g.Count() });

        var recentBugs = bugs.OrderByDescending(b => b.CreatedAt).Take(8);

        return Ok(ApiResponse<object>.Ok(new
        {
            kpis = new
            {
                totalSessions,
                totalBugs,
                openBugs,
                criticalBugs,
                reproducedBugs,
                fixedBugs,
                pendingVerification,
                reopenedBugs,
                avgResolutionHours,
                reproductionSuccessRate,
                testPassRate
            },
            bySeverity,
            byProject,
            byEnvironment,
            byBrowser,
            trends,
            recentBugs
        }));
    }

    [HttpGet("export-csv")]
    public async Task<IActionResult> ExportCsv([FromQuery] Guid? organizationId, CancellationToken ct)
    {
        var orgId = await _tenantAuth.ResolveAndAuthorizeOrganizationAsync(organizationId, null, ct);
        var bugs = await _db.BugReports.AsNoTracking()
            .Where(b => b.OrganizationId == orgId)
            .OrderByDescending(b => b.CreatedAt)
            .Select(b => new { b.BugKey, b.Title, b.Status, b.Severity, b.Priority, Project = b.Project.Name, b.BrowserName, b.CreatedAt })
            .ToListAsync(ct);

        var sb = new StringBuilder();
        sb.AppendLine("BugKey,Title,Status,Severity,Priority,Project,Browser,CreatedAt");
        foreach (var b in bugs)
        {
            sb.AppendLine($"{b.BugKey},\"{b.Title.Replace("\"", "\"\"")}\",{b.Status},{b.Severity},{b.Priority},\"{b.Project}\",{b.BrowserName},{b.CreatedAt:O}");
        }
        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"reproduce-bugs-{DateTime.UtcNow:yyyyMMdd}.csv");
    }
}
