using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Application.Common.Models;
using Reproduce.Application.DTOs;
using Reproduce.Domain.Entities;
using Reproduce.Domain.Enums;
using Reproduce.Infrastructure.Automation;

namespace Reproduce.API.Controllers;

[ApiController]
[Authorize]
public class TestsController : ControllerBase
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly ITenantAuthorizationService _tenantAuth;
    private readonly IBreakerEngineService _breaker;

    public TestsController(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        ITenantAuthorizationService tenantAuth,
        IBreakerEngineService breaker)
    {
        _db = db;
        _currentUser = currentUser;
        _tenantAuth = tenantAuth;
        _breaker = breaker;
    }

    [HttpGet("api/v1/tests/presets")]
    public ActionResult<ApiResponse<IReadOnlyList<CreateTestCaseInput>>> GetPresets(
        [FromQuery] string fieldName = "name",
        [FromQuery] string fieldSelector = "input[name='name']")
    {
        return Ok(ApiResponse<IReadOnlyList<CreateTestCaseInput>>.Ok(_breaker.GetBuiltInEdgeCasePresets(fieldName, fieldSelector)));
    }

    [HttpGet("api/v1/test-suites")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<object>>>> GetSuites(
        [FromQuery] Guid? organizationId,
        [FromQuery] Guid? projectId,
        CancellationToken ct)
    {
        var orgId = await _tenantAuth.ResolveAndAuthorizeOrganizationAsync(organizationId, null, ct);
        var allowedProjectIds = await _tenantAuth.GetAuthorizedProjectIdsAsync(orgId, ct);
        var query = _db.TestSuites.AsNoTracking().Where(s => s.OrganizationId == orgId);
        if (projectId.HasValue)
        {
            await _tenantAuth.EnsureProjectAccessAsync(projectId.Value, null, ct);
            query = query.Where(s => s.ProjectId == projectId.Value);
        }
        else if (allowedProjectIds is not null)
        {
            query = query.Where(s => allowedProjectIds.Contains(s.ProjectId));
        }

        var suites = await query.OrderByDescending(s => s.CreatedAt)
            .Select(s => (object)new
            {
                s.Id, s.ProjectId, ProjectName = s.Project.Name, s.Name, s.Description,
                s.TargetFormUrl, CaseCount = s.TestCases.Count, s.CreatedAt
            })
            .ToListAsync(ct);

        return Ok(ApiResponse<IReadOnlyList<object>>.Ok(suites));
    }

    [HttpPost("api/v1/test-suites")]
    public async Task<ActionResult<ApiResponse<object>>> CreateSuite([FromBody] CreateTestSuiteRequest req, CancellationToken ct)
    {
        var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == req.ProjectId, ct)
                      ?? throw new NotFoundException("Project not found.");
        await _tenantAuth.EnsureOrganizationAccessAsync(project.OrganizationId, OrganizationRole.Tester, ct);

        var suite = new TestSuite
        {
            OrganizationId = project.OrganizationId,
            ProjectId = project.Id,
            Name = req.Name.Trim(),
            Description = req.Description?.Trim(),
            TargetFormUrl = req.TargetFormUrl.Trim(),
            FormSelector = req.FormSelector,
            SubmitSelector = req.SubmitSelector,
            CreatedByUserId = _currentUser.UserId!.Value
        };

        var cases = req.Cases is { Count: > 0 } ? req.Cases : _breaker.GetBuiltInEdgeCasePresets();
        var order = 1;
        foreach (var c in cases)
        {
            suite.TestCases.Add(new TestCase
            {
                OrganizationId = project.OrganizationId,
                TestSuite = suite,
                Name = c.Name,
                CategoryKey = c.CategoryKey,
                TargetFieldName = c.TargetFieldName,
                TargetFieldSelector = c.TargetFieldSelector,
                InputValue = c.InputValue,
                ExpectedBehavior = c.ExpectedBehavior,
                DefaultSeverity = c.DefaultSeverity,
                SortOrder = order++
            });
        }

        _db.TestSuites.Add(suite);
        await _db.SaveChangesAsync(ct);
        return Ok(ApiResponse<object>.Ok(new { suite.Id, suite.Name, CaseCount = suite.TestCases.Count }));
    }

    [HttpGet("api/v1/test-runs")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<object>>>> GetRuns(
        [FromQuery] Guid? organizationId,
        [FromQuery] Guid? projectId,
        CancellationToken ct)
    {
        var orgId = await _tenantAuth.ResolveAndAuthorizeOrganizationAsync(organizationId, null, ct);
        var allowedProjectIds = await _tenantAuth.GetAuthorizedProjectIdsAsync(orgId, ct);
        var query = _db.TestRuns.AsNoTracking().Where(r => r.OrganizationId == orgId);
        if (projectId.HasValue)
        {
            await _tenantAuth.EnsureProjectAccessAsync(projectId.Value, null, ct);
            query = query.Where(r => r.ProjectId == projectId.Value);
        }
        else if (allowedProjectIds is not null)
        {
            query = query.Where(r => allowedProjectIds.Contains(r.ProjectId));
        }

        var runs = await query.OrderByDescending(r => r.CreatedAt)
            .Take(50)
            .Select(r => (object)new
            {
                r.Id, r.ProjectId, ProjectName = r.Project.Name, r.EnvironmentId, EnvironmentName = r.Environment.Name,
                r.TargetUrl, r.Status, r.TotalCases, r.PassedCount, r.FailedCount, r.WarningCount,
                r.SecurityConcernCount, r.ValidationIssueCount, r.StartedAt, r.CompletedAt
            })
            .ToListAsync(ct);

        return Ok(ApiResponse<IReadOnlyList<object>>.Ok(runs));
    }

    [HttpGet("api/v1/test-runs/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> GetRunDetail(Guid id, CancellationToken ct)
    {
        var run = await _db.TestRuns.AsNoTracking()
            .Include(r => r.Project)
            .Include(r => r.Environment)
            .Include(r => r.Results)
            .FirstOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new NotFoundException("Test run not found.");

        await _tenantAuth.EnsureProjectAccessAsync(run.ProjectId, null, ct);

        return Ok(ApiResponse<object>.Ok(new
        {
            run.Id, run.ProjectId, ProjectName = run.Project.Name, run.EnvironmentId, EnvironmentName = run.Environment.Name,
            run.TargetUrl, run.Status, run.TotalCases, run.PassedCount, run.FailedCount, run.WarningCount,
            run.SecurityConcernCount, run.ValidationIssueCount, run.StartedAt, run.CompletedAt,
            Results = run.Results.Select(res => new
            {
                res.Id, res.TestCaseName, res.CategoryKey, res.FieldName, res.InputValuePreview,
                res.ExpectedResult, res.ActualResult, res.HttpStatusCode, res.ExecutionTimeMs,
                res.ErrorDetails, res.Category, res.Severity, res.SuggestedDiagnosis
            })
        }));
    }

    [HttpPost("api/v1/test-runs")]
    public async Task<ActionResult<ApiResponse<object>>> RunBreaker([FromBody] RunBreakerRequest req, CancellationToken ct)
    {
        var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == req.ProjectId, ct)
                      ?? throw new NotFoundException("Project not found.");
        await _tenantAuth.EnsureOrganizationAccessAsync(project.OrganizationId, OrganizationRole.Tester, ct);

        var run = await _breaker.ExecuteBreakerRunAsync(project.OrganizationId, _currentUser.UserId!.Value, req, ct);
        return Ok(ApiResponse<object>.Ok(new
        {
            run.Id, run.Status, run.TotalCases, run.PassedCount, run.FailedCount,
            run.WarningCount, run.SecurityConcernCount, run.ValidationIssueCount
        }));
    }

    [HttpGet("api/v1/test-runs/{id:guid}/export")]
    public async Task<IActionResult> ExportRunCsv(Guid id, CancellationToken ct)
    {
        var run = await _db.TestRuns.AsNoTracking().Include(r => r.Results).FirstOrDefaultAsync(r => r.Id == id, ct)
                  ?? throw new NotFoundException("Test run not found.");
        await _tenantAuth.EnsureProjectAccessAsync(run.ProjectId, null, ct);

        var sb = new StringBuilder();
        sb.AppendLine("TestCase,CategoryKey,Field,Category,Severity,HttpStatus,ExecutionMs,ActualResult,SuggestedDiagnosis");
        foreach (var r in run.Results)
        {
            sb.AppendLine($"\"{Escape(r.TestCaseName)}\",\"{Escape(r.CategoryKey)}\",\"{Escape(r.FieldName)}\",{r.Category},{r.Severity},{r.HttpStatusCode},{r.ExecutionTimeMs},\"{Escape(r.ActualResult)}\",\"{Escape(r.SuggestedDiagnosis ?? "")}\"");
        }
        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"breaker-run-{id:N}.csv");
    }

    private static string Escape(string s) => s.Replace("\"", "\"\"");
}
