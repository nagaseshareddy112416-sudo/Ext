using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Application.Common.Models;
using Reproduce.Application.DTOs;
using Reproduce.Domain.Entities;
using Reproduce.Domain.Enums;
using Reproduce.Infrastructure.Services;

namespace Reproduce.API.Controllers;

[ApiController]
[Route("api/v1/organizations")]
[Authorize]
public class OrganizationsController : ControllerBase
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly ITenantAuthorizationService _tenantAuth;
    private readonly IAuditService _audit;

    public OrganizationsController(IApplicationDbContext db, ICurrentUserService currentUser, ITenantAuthorizationService tenantAuth, IAuditService audit)
    {
        _db = db;
        _currentUser = currentUser;
        _tenantAuth = tenantAuth;
        _audit = audit;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<OrganizationSummaryDto>>>> GetMyOrganizations(CancellationToken ct)
    {
        var userId = _currentUser.UserId!.Value;
        if (await _tenantAuth.IsSuperAdminAsync(ct))
        {
            var allOrgs = await _db.Organizations
                .AsNoTracking()
                .OrderBy(o => o.Name)
                .Select(o => new OrganizationSummaryDto(o.Id, o.Name, o.Slug, OrganizationRole.Owner, o.PlanTier, o.Status, o.RejectionReason))
                .ToListAsync(ct);
            return Ok(ApiResponse<IReadOnlyList<OrganizationSummaryDto>>.Ok(allOrgs));
        }

        var orgs = await _db.OrganizationMembers
            .AsNoTracking()
            .Where(m => m.UserId == userId && m.IsActive)
            .Select(m => new OrganizationSummaryDto(m.OrganizationId, m.Organization.Name, m.Organization.Slug, m.Role, m.Organization.PlanTier, m.Organization.Status, m.Organization.RejectionReason))
            .ToListAsync(ct);

        return Ok(ApiResponse<IReadOnlyList<OrganizationSummaryDto>>.Ok(orgs));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<OrganizationDetailDto>>> GetById(Guid id, CancellationToken ct)
    {
        var role = await _tenantAuth.EnsureOrganizationAccessAsync(id, null, ct);
        var org = await _db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.Id == id, ct)
                  ?? throw new NotFoundException("Organization not found.");

        var memberCount = await _db.OrganizationMembers.CountAsync(m => m.OrganizationId == id && m.IsActive, ct);
        var projectCount = await _db.Projects.CountAsync(p => p.OrganizationId == id, ct);

        return Ok(ApiResponse<OrganizationDetailDto>.Ok(new OrganizationDetailDto(
            org.Id, org.Name, org.Slug, org.Description, org.PlanTier, org.MaxProjects, org.MaxMembers, memberCount, projectCount, role, org.Status, org.RejectionReason)));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<OrganizationSummaryDto>>> Create([FromBody] CreateOrganizationRequest req, CancellationToken ct)
    {
        var userId = _currentUser.UserId!.Value;
        var slugBase = new string(req.Name.ToLowerInvariant().Where(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-').ToArray())
            .Trim().Replace(' ', '-');
        if (string.IsNullOrWhiteSpace(slugBase)) slugBase = "org";

        var org = new Organization
        {
            Name = req.Name.Trim(),
            Slug = $"{slugBase}-{RandomNumberGenerator.GetHexString(4).ToLowerInvariant()}",
            Description = req.Description?.Trim()
        };
        var member = new OrganizationMember
        {
            Organization = org,
            UserId = userId,
            Role = OrganizationRole.Owner,
            IsActive = true
        };

        _db.Organizations.Add(org);
        _db.OrganizationMembers.Add(member);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(org.Id, userId, "OrganizationCreated", "Organization", org.Id, null, ct);

        return Ok(ApiResponse<OrganizationSummaryDto>.Ok(new OrganizationSummaryDto(org.Id, org.Name, org.Slug, OrganizationRole.Owner, org.PlanTier)));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<OrganizationSummaryDto>>> Update(Guid id, [FromBody] UpdateOrganizationRequest req, CancellationToken ct)
    {
        var role = await _tenantAuth.EnsureOrganizationAccessAsync(id, OrganizationRole.Administrator, ct);
        var org = await _db.Organizations.FirstOrDefaultAsync(o => o.Id == id, ct) ?? throw new NotFoundException("Organization not found.");
        org.Name = req.Name.Trim();
        org.Description = req.Description?.Trim();
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(id, _currentUser.UserId, "OrganizationUpdated", "Organization", id, null, ct);
        return Ok(ApiResponse<OrganizationSummaryDto>.Ok(new OrganizationSummaryDto(org.Id, org.Name, org.Slug, role, org.PlanTier, org.Status, org.RejectionReason)));
    }

    [HttpGet("{id:guid}/members")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MemberDto>>>> GetMembers(Guid id, CancellationToken ct)
    {
        await _tenantAuth.EnsureOrganizationAccessAsync(id, null, ct);
        var members = await _db.OrganizationMembers
            .AsNoTracking()
            .Where(m => m.OrganizationId == id)
            .OrderBy(m => m.Role)
            .Select(m => new MemberDto(m.Id, m.UserId, m.User.Email, m.User.FullName, m.User.JobTitle, m.Role, m.IsActive, m.JoinedAt))
            .ToListAsync(ct);
        return Ok(ApiResponse<IReadOnlyList<MemberDto>>.Ok(members));
    }

    [HttpPost("{id:guid}/invitations")]
    public async Task<ActionResult<ApiResponse<InvitationDto>>> InviteMember(Guid id, [FromBody] InviteMemberRequest req, CancellationToken ct)
    {
        await _tenantAuth.EnsureOrganizationAccessAsync(id, OrganizationRole.Administrator, ct);
        var email = req.Email.Trim().ToLowerInvariant();
        var inv = new Invitation
        {
            OrganizationId = id,
            Email = email,
            Role = req.Role,
            Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)),
            Status = InvitationStatus.Pending,
            InvitedByUserId = _currentUser.UserId!.Value,
            ExpiresAt = DateTime.UtcNow.AddDays(7)
        };
        _db.Invitations.Add(inv);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(id, _currentUser.UserId, "MemberInvited", "Invitation", inv.Id, $"{{\"email\":\"{email}\"}}", ct);
        return Ok(ApiResponse<InvitationDto>.Ok(new InvitationDto(inv.Id, inv.Email, inv.Role, inv.Status, inv.ExpiresAt, inv.CreatedAt)));
    }

    [HttpGet("{id:guid}/invitations")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<InvitationDto>>>> GetInvitations(Guid id, CancellationToken ct)
    {
        await _tenantAuth.EnsureOrganizationAccessAsync(id, OrganizationRole.Administrator, ct);
        var list = await _db.Invitations.AsNoTracking()
            .Where(i => i.OrganizationId == id)
            .OrderByDescending(i => i.CreatedAt)
            .Select(i => new InvitationDto(i.Id, i.Email, i.Role, i.Status, i.ExpiresAt, i.CreatedAt))
            .ToListAsync(ct);
        return Ok(ApiResponse<IReadOnlyList<InvitationDto>>.Ok(list));
    }

    [HttpPut("{id:guid}/members/{memberId:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateMemberRole(Guid id, Guid memberId, [FromBody] UpdateMemberRoleRequest req, CancellationToken ct)
    {
        await _tenantAuth.EnsureOrganizationAccessAsync(id, OrganizationRole.Administrator, ct);
        var member = await _db.OrganizationMembers.FirstOrDefaultAsync(m => m.Id == memberId && m.OrganizationId == id, ct)
                     ?? throw new NotFoundException("Member not found.");
        member.Role = req.Role;
        member.IsActive = req.IsActive;
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(id, _currentUser.UserId, "MemberRoleUpdated", "OrganizationMember", memberId, null, ct);
        return Ok(ApiResponse<object>.Ok(new { updated = true }));
    }

    public record DirectAddMemberRequest(string Email, string FullName, OrganizationRole Role, string? Password, string? JobTitle = null, Guid? ProjectId = null);

    [HttpPost("{id:guid}/members/direct")]
    public async Task<ActionResult<ApiResponse<MemberDto>>> DirectAddMember(Guid id, [FromBody] DirectAddMemberRequest req, CancellationToken ct)
    {
        await _tenantAuth.EnsureOrganizationAccessAsync(id, OrganizationRole.Administrator, ct);
        var email = req.Email.Trim().ToLowerInvariant();
        if (!System.Net.Mail.MailAddress.TryCreate(email, out _))
            return BadRequest(ApiResponse<MemberDto>.Fail("Please enter a valid email address (e.g. user@company.com)."));

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);
        if (user is null)
        {
            var pwd = string.IsNullOrWhiteSpace(req.Password) ? "Reproduce123!" : req.Password;
            user = new User
            {
                Email = email,
                FullName = string.IsNullOrWhiteSpace(req.FullName) ? email.Split('@')[0] : req.FullName.Trim(),
                JobTitle = string.IsNullOrWhiteSpace(req.JobTitle) ? null : req.JobTitle.Trim(),
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(pwd),
                EmailVerified = true,
                IsActive = true
            };
            _db.Users.Add(user);
            _db.UserPreferences.Add(new UserPreference { User = user, Theme = "dark", DefaultOrganizationId = id });
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(req.JobTitle)) user.JobTitle = req.JobTitle.Trim();
            if (!string.IsNullOrWhiteSpace(req.Password) && !user.IsSuperAdmin)
                user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password);
        }

        if (req.ProjectId.HasValue && req.ProjectId.Value != Guid.Empty)
        {
            var validProj = await _db.Projects.AnyAsync(p => p.Id == req.ProjectId.Value && p.OrganizationId == id, ct);
            if (validProj && !await _db.ProjectMembers.AnyAsync(pm => pm.ProjectId == req.ProjectId.Value && pm.UserId == user.Id, ct))
            {
                _db.ProjectMembers.Add(new ProjectMember
                {
                    OrganizationId = id,
                    ProjectId = req.ProjectId.Value,
                    UserId = user.Id,
                    AssignedRole = req.Role,
                    AssignedByUserId = _currentUser.UserId
                });
            }
        }

        var existing = await _db.OrganizationMembers.FirstOrDefaultAsync(m => m.OrganizationId == id && m.UserId == user.Id, ct);
        if (existing is not null)
        {
            existing.Role = req.Role;
            existing.IsActive = true;
            await _db.SaveChangesAsync(ct);
            return Ok(ApiResponse<MemberDto>.Ok(new MemberDto(existing.Id, user.Id, user.Email, user.FullName, user.JobTitle, existing.Role, existing.IsActive, existing.JoinedAt)));
        }

        var member = new OrganizationMember
        {
            OrganizationId = id,
            User = user,
            Role = req.Role,
            IsActive = true
        };
        _db.OrganizationMembers.Add(member);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync(id, _currentUser.UserId, "MemberAddedDirect", "OrganizationMember", member.Id, $"{{\"email\":\"{email}\"}}", ct);

        return Ok(ApiResponse<MemberDto>.Ok(new MemberDto(member.Id, user.Id, user.Email, user.FullName, user.JobTitle, member.Role, member.IsActive, member.JoinedAt)));
    }
}
