using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Application.Common.Models;
using Reproduce.Application.DTOs;
using Reproduce.Domain.Enums;
using Reproduce.Infrastructure.Automation;

namespace Reproduce.API.Controllers;

[ApiController]
[Route("api/v1/field-testing")]
[Authorize]
public class FieldTestingController : ControllerBase
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly ITenantAuthorizationService _tenantAuth;
    private readonly IUniversalFieldTestingService _fieldTester;
    private readonly IAppFlowAuditJobStore _auditJobs;
    private readonly IServiceScopeFactory _scopeFactory;

    public FieldTestingController(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        ITenantAuthorizationService tenantAuth,
        IUniversalFieldTestingService fieldTester,
        IAppFlowAuditJobStore auditJobs,
        IServiceScopeFactory scopeFactory)
    {
        _db = db;
        _currentUser = currentUser;
        _tenantAuth = tenantAuth;
        _fieldTester = fieldTester;
        _auditJobs = auditJobs;
        _scopeFactory = scopeFactory;
    }

    [HttpPost("discover")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<DiscoveredFieldDto>>>> Discover(
        [FromBody] DiscoverFieldsRequest req, CancellationToken ct)
    {
        var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == req.ProjectId, ct)
                      ?? throw new NotFoundException("Project not found.");
        await _tenantAuth.EnsureOrganizationAccessAsync(project.OrganizationId, OrganizationRole.Tester, ct);

        var fields = await _fieldTester.DiscoverFieldsAsync(project.OrganizationId, req, ct);
        return Ok(ApiResponse<IReadOnlyList<DiscoveredFieldDto>>.Ok(fields));
    }

    [HttpPost("run")]
    public async Task<ActionResult<ApiResponse<object>>> Run(
        [FromBody] RunUniversalFieldTestRequest req, CancellationToken ct)
    {
        var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == req.ProjectId, ct)
                      ?? throw new NotFoundException("Project not found.");
        await _tenantAuth.EnsureOrganizationAccessAsync(project.OrganizationId, OrganizationRole.Tester, ct);

        var result = await _fieldTester.RunUniversalFieldTestsAsync(project.OrganizationId, _currentUser.UserId!.Value, req, ct);
        return Ok(ApiResponse<object>.Ok(result));
    }

    [HttpPost("app-audit")]
    public async Task<ActionResult<ApiResponse<AppFlowAuditJobDto>>> RunAppAudit(
        [FromBody] RunAppFlowAuditRequest req, CancellationToken ct)
    {
        var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == req.ProjectId, ct)
                      ?? throw new NotFoundException("Project not found.");
        await _tenantAuth.EnsureProjectAccessAsync(project.Id, OrganizationRole.Tester, ct);

        if (!req.ConfirmAuthorized)
            throw new AppException("Explicit authorization confirmation is required before running an application flow audit.");
        if (!Uri.TryCreate(req.TargetUrl, UriKind.Absolute, out _))
            throw new AppException("A valid absolute TargetUrl is required.");

        var env = await _db.Environments.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == req.EnvironmentId && e.ProjectId == req.ProjectId && e.OrganizationId == project.OrganizationId, ct)
            ?? throw new NotFoundException("Target environment not found.");
        if (env.Type == EnvironmentType.Production || !env.AllowBreakerTesting)
            throw new ForbiddenException("Automated testing is disabled on Production environments.");

        var jobId = _auditJobs.CreateJob(project.OrganizationId, "Starting headless browser audit...");
        var orgId = project.OrganizationId;

        _ = Task.Run(async () =>
        {
            using var scope = _scopeFactory.CreateScope();
            var auditor = scope.ServiceProvider.GetRequiredService<IAppFlowAuditService>();
            try
            {
                var report = await auditor.RunAppFlowAuditAsync(orgId, req, CancellationToken.None, msg => _auditJobs.UpdateProgress(jobId, msg));
                _auditJobs.CompleteJob(jobId, report);
            }
            catch (Exception ex)
            {
                _auditJobs.FailJob(jobId, ex.Message);
            }
        });

        return Accepted(ApiResponse<AppFlowAuditJobDto>.Ok(_auditJobs.GetJob(jobId, orgId)!));
    }

    [HttpGet("app-audit/{jobId:guid}")]
    public async Task<ActionResult<ApiResponse<AppFlowAuditJobDto>>> GetAppAuditStatus(
        Guid jobId, [FromQuery] Guid? organizationId, CancellationToken ct)
    {
        var orgId = await _tenantAuth.ResolveAndAuthorizeOrganizationAsync(organizationId, OrganizationRole.Tester, ct);
        var job = _auditJobs.GetJob(jobId, orgId)
                  ?? throw new NotFoundException("Audit job not found.");
        return Ok(ApiResponse<AppFlowAuditJobDto>.Ok(job));
    }
}
