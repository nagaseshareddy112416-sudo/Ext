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
    private readonly IAppFlowAuditService _appAuditor;

    public FieldTestingController(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        ITenantAuthorizationService tenantAuth,
        IUniversalFieldTestingService fieldTester,
        IAppFlowAuditService appAuditor)
    {
        _db = db;
        _currentUser = currentUser;
        _tenantAuth = tenantAuth;
        _fieldTester = fieldTester;
        _appAuditor = appAuditor;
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
    public async Task<ActionResult<ApiResponse<AppFlowAuditReportDto>>> RunAppAudit(
        [FromBody] RunAppFlowAuditRequest req, CancellationToken ct)
    {
        var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == req.ProjectId, ct)
                      ?? throw new NotFoundException("Project not found.");
        await _tenantAuth.EnsureProjectAccessAsync(project.Id, OrganizationRole.Tester, ct);

        var result = await _appAuditor.RunAppFlowAuditAsync(project.OrganizationId, req, ct);
        return Ok(ApiResponse<AppFlowAuditReportDto>.Ok(result));
    }
}
