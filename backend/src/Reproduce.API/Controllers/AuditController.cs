using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Application.Common.Models;
using Reproduce.Domain.Enums;

namespace Reproduce.API.Controllers;

[ApiController]
[Route("api/v1/audit")]
[Authorize]
public class AuditController : ControllerBase
{
    private readonly IApplicationDbContext _db;
    private readonly ITenantAuthorizationService _tenantAuth;

    public AuditController(IApplicationDbContext db, ITenantAuthorizationService tenantAuth)
    {
        _db = db;
        _tenantAuth = tenantAuth;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<object>>>> GetLogs(
        [FromQuery] Guid? organizationId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        var orgId = await _tenantAuth.ResolveAndAuthorizeOrganizationAsync(organizationId, OrganizationRole.Administrator, ct);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.AuditLogs.AsNoTracking().Where(a => a.OrganizationId == orgId);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(a => a.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(a => (object)new { a.Id, a.UserId, a.Action, a.EntityType, a.EntityId, a.IpAddress, a.DetailsJson, a.CreatedAt })
            .ToListAsync(ct);

        return Ok(ApiResponse<PagedResult<object>>.Ok(new PagedResult<object>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = total
        }));
    }
}
