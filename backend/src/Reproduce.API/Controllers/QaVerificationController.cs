using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Application.Common.Models;
using Reproduce.Application.DTOs;
using Reproduce.Domain.Enums;
using Reproduce.Infrastructure.Services;

namespace Reproduce.API.Controllers;

[ApiController]
[Route("api/v1/qa-verification")]
[Authorize]
public class QaVerificationController : ControllerBase
{
    private readonly ICurrentUserService _currentUser;
    private readonly ITenantAuthorizationService _tenantAuth;
    private readonly IQaVerificationService _qaService;

    public QaVerificationController(
        ICurrentUserService currentUser,
        ITenantAuthorizationService tenantAuth,
        IQaVerificationService qaService)
    {
        _currentUser = currentUser;
        _tenantAuth = tenantAuth;
        _qaService = qaService;
    }

    private async Task<Guid> ResolveOrgAsync(CancellationToken ct)
    {
        var orgId = _currentUser.ActiveOrganizationId
            ?? (Request.Headers.TryGetValue("X-Organization-Id", out var h) && Guid.TryParse(h.FirstOrDefault(), out var parsed) ? parsed : (Guid?)null)
            ?? throw new AppException("X-Organization-Id header is required.");
        await _tenantAuth.EnsureOrganizationAccessAsync(orgId, OrganizationRole.Viewer, ct);
        return orgId;
    }

    [HttpGet("dashboard")]
    public async Task<ActionResult<ApiResponse<object>>> GetDashboard(CancellationToken ct)
    {
        var orgId = await ResolveOrgAsync(ct);
        return Ok(ApiResponse<object>.Ok(await _qaService.GetDashboardAsync(orgId, ct)));
    }

    [HttpGet("runs")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<object>>>> GetRuns(CancellationToken ct)
    {
        var orgId = await ResolveOrgAsync(ct);
        return Ok(ApiResponse<IReadOnlyList<object>>.Ok(await _qaService.GetRunsAsync(orgId, ct)));
    }

    [HttpGet("runs/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> GetRunDetail(Guid id, CancellationToken ct)
    {
        var orgId = await ResolveOrgAsync(ct);
        return Ok(ApiResponse<object>.Ok(await _qaService.GetRunDetailAsync(orgId, id, ct)));
    }

    [HttpGet("runs/{id:guid}/export")]
    public async Task<IActionResult> ExportRun(Guid id, CancellationToken ct)
    {
        var orgId = await ResolveOrgAsync(ct);
        var csv = await _qaService.ExportRunCsvAsync(orgId, id, ct);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv", $"qa-verification-{id:N}.csv");
    }

    [HttpPost("run")]
    public async Task<ActionResult<ApiResponse<object>>> RunVerification(CancellationToken ct)
    {
        var orgId = await ResolveOrgAsync(ct);
        await _tenantAuth.EnsureOrganizationAccessAsync(orgId, OrganizationRole.Tester, ct);
        var run = await _qaService.RunVerificationAsync(orgId, _currentUser.UserId!.Value, false, ct);
        return Ok(ApiResponse<object>.Ok(await _qaService.GetRunDetailAsync(orgId, run.Id, ct)));
    }

    [HttpPost("release-gate")]
    public async Task<ActionResult<ApiResponse<object>>> RunReleaseGate(CancellationToken ct)
    {
        var orgId = await ResolveOrgAsync(ct);
        await _tenantAuth.EnsureOrganizationAccessAsync(orgId, OrganizationRole.Tester, ct);
        var run = await _qaService.RunVerificationAsync(orgId, _currentUser.UserId!.Value, true, ct);
        return Ok(ApiResponse<object>.Ok(await _qaService.GetRunDetailAsync(orgId, run.Id, ct)));
    }

    [HttpGet("bugs/{bugId:guid}/verify")]
    public async Task<ActionResult<ApiResponse<BugReportVerificationResult>>> VerifyBugReport(Guid bugId, CancellationToken ct)
    {
        var orgId = await ResolveOrgAsync(ct);
        return Ok(ApiResponse<BugReportVerificationResult>.Ok(await _qaService.VerifyBugReportAsync(orgId, bugId, ct)));
    }

    /// <summary>
    /// Isolated REPRODUCE SELF-TEST fixture endpoint returning deterministic HTTP status codes for QA verification.
    /// </summary>
    [HttpGet("self-test-fixtures/{statusCode:int}")]
    [AllowAnonymous]
    public IActionResult SelfTestFixture(int statusCode) => statusCode switch
    {
        200 => Ok(new { ok = true, fixture = "REPRODUCE SELF-TEST" }),
        400 => BadRequest(new { error = "Intentional 400 Bad Request fixture" }),
        401 => Unauthorized(new { error = "Intentional 401 Unauthorized fixture" }),
        403 => StatusCode(403, new { error = "Intentional 403 Forbidden fixture" }),
        404 => NotFound(new { error = "Intentional 404 Not Found fixture" }),
        422 => UnprocessableEntity(new { error = "Intentional 422 Validation fixture" }),
        500 => StatusCode(500, new { error = "Intentional 500 Internal Server Error fixture" }),
        _ => Ok(new { ok = true, requested = statusCode })
    };
}
