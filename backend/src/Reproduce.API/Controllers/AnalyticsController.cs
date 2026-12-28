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
    private readonly ICurrentUserService _currentUser;

    public AnalyticsController(IApplicationDbContext db, ITenantAuthorizationService tenantAuth, ICurrentUserService currentUser)
    {
        _db = db;
        _tenantAuth = tenantAuth;
        _currentUser = currentUser;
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

    [HttpGet("role-dashboard")]
    public async Task<ActionResult<ApiResponse<object>>> GetRoleDashboard(
        [FromQuery] Guid? organizationId,
        [FromQuery] Guid? projectId,
        [FromQuery] int? severity,
        [FromQuery] int days = 30,
        CancellationToken ct = default)
    {
        var orgId = await _tenantAuth.ResolveAndAuthorizeOrganizationAsync(organizationId, null, ct);
        var role = await _tenantAuth.EnsureOrganizationAccessAsync(orgId, null, ct);
        var userId = _currentUser.UserId!.Value;
        var allowedProjectIds = await _tenantAuth.GetAuthorizedProjectIdsAsync(orgId, ct);
        var since = DateTime.UtcNow.AddDays(-Math.Clamp(days, 1, 365));

        var projQuery = _db.Projects.AsNoTracking().Where(p => p.OrganizationId == orgId && !p.IsArchived);
        var bugQuery = _db.BugReports.AsNoTracking().Where(b => b.OrganizationId == orgId && b.CreatedAt >= since);
        if (severity.HasValue) bugQuery = bugQuery.Where(b => (int)b.Severity == severity.Value);
        var sessionQuery = _db.BrowserSessions.AsNoTracking().Where(s => s.OrganizationId == orgId && s.StartedAt >= since);
        var runQuery = _db.TestRuns.AsNoTracking().Where(r => r.OrganizationId == orgId && r.CreatedAt >= since);
        var taskQuery = _db.TestingTasks.AsNoTracking().Where(t => t.OrganizationId == orgId);

        if (projectId.HasValue)
        {
            await _tenantAuth.EnsureProjectAccessAsync(projectId.Value, null, ct);
            projQuery = projQuery.Where(p => p.Id == projectId.Value);
            bugQuery = bugQuery.Where(b => b.ProjectId == projectId.Value);
            sessionQuery = sessionQuery.Where(s => s.ProjectId == projectId.Value);
            runQuery = runQuery.Where(r => r.ProjectId == projectId.Value);
            taskQuery = taskQuery.Where(t => t.ProjectId == projectId.Value);
        }
        else if (allowedProjectIds is not null)
        {
            projQuery = projQuery.Where(p => allowedProjectIds.Contains(p.Id));
            bugQuery = bugQuery.Where(b => allowedProjectIds.Contains(b.ProjectId));
            sessionQuery = sessionQuery.Where(s => allowedProjectIds.Contains(s.ProjectId));
            runQuery = runQuery.Where(r => allowedProjectIds.Contains(r.ProjectId));
            taskQuery = taskQuery.Where(t => allowedProjectIds.Contains(t.ProjectId));
        }

        if (role <= OrganizationRole.Administrator)
        {
            var totalProjects = projectId.HasValue
                ? await projQuery.CountAsync(ct)
                : await _db.Projects.CountAsync(p => p.OrganizationId == orgId, ct);
            var activeProjects = await projQuery.CountAsync(ct);
            var totalTeamMembers = projectId.HasValue
                ? await _db.ProjectMembers.CountAsync(pm => pm.OrganizationId == orgId && pm.ProjectId == projectId.Value, ct)
                : await _db.OrganizationMembers.CountAsync(m => m.OrganizationId == orgId && m.IsActive, ct);
            var bugs = await bugQuery.Select(b => b.Status).ToListAsync(ct);
            var sessions = await sessionQuery.CountAsync(ct);
            var runs = await runQuery.Select(r => new { r.TotalCases, r.PassedCount }).ToListAsync(ct);
            var totalCases = runs.Sum(r => r.TotalCases);
            var progressPct = totalCases > 0 ? Math.Round(runs.Sum(r => r.PassedCount) * 100.0 / totalCases, 1) : 0.0;

            return Ok(ApiResponse<object>.Ok(new
            {
                roleKey = "org_admin",
                totalProjects,
                activeProjects,
                totalTeamMembers,
                totalBugs = bugs.Count,
                openBugs = bugs.Count(s => s != BugStatus.Closed && s != BugStatus.Verified),
                resolvedBugs = bugs.Count(s => s == BugStatus.Fixed || s == BugStatus.Verified || s == BugStatus.Closed),
                testingSessions = sessions,
                overallTestingProgressPct = progressPct
            }));
        }

        if (role == OrganizationRole.QaLead)
        {
            var assignedProjects = await projQuery.CountAsync(ct);
            var projIds = await projQuery.Select(p => p.Id).ToListAsync(ct);
            var assignedTeamMembers = await _db.ProjectMembers.AsNoTracking()
                .Where(pm => projIds.Contains(pm.ProjectId))
                .Select(pm => pm.UserId)
                .Distinct()
                .CountAsync(ct);
            var runs = await runQuery.Select(r => new { r.TotalCases, r.PassedCount, r.FailedCount }).ToListAsync(ct);
            var totalTestCases = runs.Sum(r => r.TotalCases);
            var completedTests = runs.Sum(r => r.PassedCount + r.FailedCount);
            var pendingTests = await taskQuery.CountAsync(t => t.Status != TestingTaskStatus.Completed, ct);
            var bugs = await bugQuery.Select(b => b.Status).ToListAsync(ct);

            return Ok(ApiResponse<object>.Ok(new
            {
                roleKey = "team_lead",
                assignedProjects,
                assignedTeamMembers,
                totalTestCases,
                completedTests,
                pendingTests,
                openBugs = bugs.Count(s => s == BugStatus.New || s == BugStatus.Assigned || s == BugStatus.InProgress || s == BugStatus.Reopened),
                bugsUnderReview = bugs.Count(s => s == BugStatus.ReadyForVerification || s == BugStatus.Reproduced),
                resolvedBugs = bugs.Count(s => s == BugStatus.Fixed || s == BugStatus.Verified || s == BugStatus.Closed)
            }));
        }

        // Employee / Tester / Developer
        var myTasks = await taskQuery.Where(t => t.AssignedToUserId == userId).Select(t => t.Status).ToListAsync(ct);
        var assignedBugs = await bugQuery.Where(b => b.AssigneeId == userId).Select(b => b.Status).ToListAsync(ct);
        var myBugs = await bugQuery.Where(b => b.ReporterId == userId).Select(b => b.Status).ToListAsync(ct);
        var mySessions = await sessionQuery.Where(s => s.UserId == userId).CountAsync(ct);

        var completedAssignedBugs = assignedBugs.Count(s => s == BugStatus.Fixed || s == BugStatus.Verified || s == BugStatus.Closed);
        var pendingAssignedBugs = assignedBugs.Count - completedAssignedBugs;

        return Ok(ApiResponse<object>.Ok(new
        {
            roleKey = "tester",
            myAssignedTasks = myTasks.Count + assignedBugs.Count,
            completedTasks = myTasks.Count(s => s == TestingTaskStatus.Completed) + completedAssignedBugs,
            pendingTasks = myTasks.Count(s => s != TestingTaskStatus.Completed) + pendingAssignedBugs,
            myBugReports = myBugs.Count,
            bugsUnderReview = myBugs.Count(s => s == BugStatus.ReadyForVerification || s == BugStatus.New || s == BugStatus.Assigned),
            approvedBugs = myBugs.Count(s => s == BugStatus.Verified || s == BugStatus.Fixed || s == BugStatus.Closed),
            myTestingSessions = mySessions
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
