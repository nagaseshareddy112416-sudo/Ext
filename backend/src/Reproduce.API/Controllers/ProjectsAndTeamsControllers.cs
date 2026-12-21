using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Application.Common.Models;
using Reproduce.Application.DTOs;
using Reproduce.Domain.Entities;
using Reproduce.Domain.Enums;

namespace Reproduce.API.Controllers;

[ApiController]
[Route("api/v1/projects")]
[Authorize]
public class ProjectsController : ControllerBase
{
    private readonly IApplicationDbContext _db;
    private readonly ITenantAuthorizationService _tenantAuth;
    private readonly ICurrentUserService _currentUser;

    public ProjectsController(IApplicationDbContext db, ITenantAuthorizationService tenantAuth, ICurrentUserService currentUser)
    {
        _db = db;
        _tenantAuth = tenantAuth;
        _currentUser = currentUser;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ProjectDto>>>> GetAll([FromQuery] Guid? organizationId, [FromQuery] bool includeArchived = false, CancellationToken ct = default)
    {
        var orgId = await _tenantAuth.ResolveAndAuthorizeOrganizationAsync(organizationId, null, ct);
        var allowedProjectIds = await _tenantAuth.GetAuthorizedProjectIdsAsync(orgId, ct);

        var query = _db.Projects
            .AsNoTracking()
            .Where(p => p.OrganizationId == orgId && (includeArchived || !p.IsArchived));

        if (allowedProjectIds is not null)
        {
            query = query.Where(p => allowedProjectIds.Contains(p.Id));
        }

        var projects = await query
            .OrderBy(p => p.Name)
            .Select(p => new
            {
                p.Id,
                p.OrganizationId,
                p.Name,
                p.Key,
                p.Description,
                p.BaseUrl,
                p.RepositoryUrl,
                p.AllowedDomainsJson,
                p.RedactionRulesJson,
                OpenBugs = p.BugReports.Count(b => b.Status != BugStatus.Closed && b.Status != BugStatus.Verified),
                Sessions = p.Sessions.Count(),
                p.CreatedAt
            })
            .ToListAsync(ct);

        var dtos = projects.Select(p => new ProjectDto(
            p.Id, p.OrganizationId, p.Name, p.Key, p.Description, p.BaseUrl, p.RepositoryUrl,
            DeserializeList(p.AllowedDomainsJson), DeserializeList(p.RedactionRulesJson),
            p.OpenBugs, p.Sessions, p.CreatedAt)).ToList();

        return Ok(ApiResponse<IReadOnlyList<ProjectDto>>.Ok(dtos));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ProjectDto>>> GetById(Guid id, CancellationToken ct)
    {
        await _tenantAuth.EnsureProjectAccessAsync(id, null, ct);
        var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct)
                      ?? throw new NotFoundException("Project not found.");

        var openBugs = await _db.BugReports.CountAsync(b => b.ProjectId == id && b.Status != BugStatus.Closed && b.Status != BugStatus.Verified, ct);
        var sessions = await _db.BrowserSessions.CountAsync(s => s.ProjectId == id, ct);

        return Ok(ApiResponse<ProjectDto>.Ok(new ProjectDto(
            project.Id, project.OrganizationId, project.Name, project.Key, project.Description,
            project.BaseUrl, project.RepositoryUrl, DeserializeList(project.AllowedDomainsJson),
            DeserializeList(project.RedactionRulesJson), openBugs, sessions, project.CreatedAt)));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<ProjectDto>>> Create([FromBody] CreateProjectRequest req, [FromQuery] Guid? organizationId, CancellationToken ct)
    {
        var orgId = await _tenantAuth.ResolveAndAuthorizeOrganizationAsync(organizationId, OrganizationRole.Administrator, ct);
        var key = (req.Key ?? "").Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(req.Name) || string.IsNullOrWhiteSpace(key) || key.Length > 20)
            return BadRequest(ApiResponse<ProjectDto>.Fail("Project Name and Key (1-20 characters) are required."));

        if (await _db.Projects.AnyAsync(p => p.OrganizationId == orgId && p.Key == key, ct))
            return Conflict(ApiResponse<ProjectDto>.Fail($"Project key '{key}' already exists in this organization."));

        var project = new Project
        {
            OrganizationId = orgId,
            Name = req.Name.Trim(),
            Key = key,
            BaseUrl = req.BaseUrl.Trim(),
            Description = req.Description?.Trim(),
            RepositoryUrl = req.RepositoryUrl?.Trim(),
            AllowedDomainsJson = JsonSerializer.Serialize(req.AllowedDomains ?? Array.Empty<string>()),
            RedactionRulesJson = JsonSerializer.Serialize(req.RedactionRules ?? Array.Empty<string>())
        };

        // Create default Staging environment
        var stagingEnv = new ProjectEnvironment
        {
            OrganizationId = orgId,
            Project = project,
            Name = "Staging",
            Type = EnvironmentType.Staging,
            BaseUrl = req.BaseUrl.Trim(),
            AllowReplay = true,
            AllowBreakerTesting = true,
            IsDefault = true
        };

        _db.Projects.Add(project);
        _db.Environments.Add(stagingEnv);
        await _db.SaveChangesAsync(ct);

        return Ok(ApiResponse<ProjectDto>.Ok(new ProjectDto(
            project.Id, project.OrganizationId, project.Name, project.Key, project.Description,
            project.BaseUrl, project.RepositoryUrl, req.AllowedDomains ?? Array.Empty<string>(),
            req.RedactionRules ?? Array.Empty<string>(), 0, 0, project.CreatedAt)));
    }

    [HttpGet("{id:guid}/members")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<object>>>> GetProjectMembers(Guid id, CancellationToken ct)
    {
        await _tenantAuth.EnsureProjectAccessAsync(id, OrganizationRole.Administrator, ct);
        var members = await _db.ProjectMembers
            .AsNoTracking()
            .Where(pm => pm.ProjectId == id)
            .Select(pm => new
            {
                pm.Id,
                pm.ProjectId,
                pm.UserId,
                pm.User.Email,
                pm.User.FullName,
                pm.AssignedRole,
                pm.CreatedAt
            })
            .ToListAsync(ct);

        return Ok(ApiResponse<IReadOnlyList<object>>.Ok(members));
    }

    public record AssignProjectMemberRequest(Guid UserId, OrganizationRole AssignedRole = OrganizationRole.Tester);

    [HttpPost("{id:guid}/members")]
    public async Task<ActionResult<ApiResponse<object>>> AssignProjectMember(Guid id, [FromBody] AssignProjectMemberRequest req, CancellationToken ct)
    {
        var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct)
                      ?? throw new NotFoundException("Project not found.");
        await _tenantAuth.EnsureOrganizationAccessAsync(project.OrganizationId, OrganizationRole.Administrator, ct);

        var isOrgMember = await _db.OrganizationMembers.AnyAsync(
            m => m.OrganizationId == project.OrganizationId && m.UserId == req.UserId && m.IsActive, ct);
        if (!isOrgMember)
            return BadRequest(ApiResponse<object>.Fail("User must be an active member of this organization."));

        var existing = await _db.ProjectMembers.FirstOrDefaultAsync(pm => pm.ProjectId == id && pm.UserId == req.UserId, ct);
        if (existing is not null)
        {
            existing.AssignedRole = req.AssignedRole;
        }
        else
        {
            _db.ProjectMembers.Add(new ProjectMember
            {
                OrganizationId = project.OrganizationId,
                ProjectId = id,
                UserId = req.UserId,
                AssignedRole = req.AssignedRole,
                AssignedByUserId = _currentUser.UserId
            });
        }

        await _db.SaveChangesAsync(ct);
        return Ok(ApiResponse<object>.Ok(new { assigned = true, projectId = id, userId = req.UserId }));
    }

    [HttpDelete("{id:guid}/members/{userId:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> RemoveProjectMember(Guid id, Guid userId, CancellationToken ct)
    {
        var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct)
                      ?? throw new NotFoundException("Project not found.");
        await _tenantAuth.EnsureOrganizationAccessAsync(project.OrganizationId, OrganizationRole.Administrator, ct);

        var existing = await _db.ProjectMembers.FirstOrDefaultAsync(pm => pm.ProjectId == id && pm.UserId == userId, ct);
        if (existing is not null)
        {
            _db.ProjectMembers.Remove(existing);
            await _db.SaveChangesAsync(ct);
        }
        return Ok(ApiResponse<object>.Ok(new { removed = true }));
    }

    [HttpPost("{id:guid}/archive")]
    public async Task<ActionResult<ApiResponse<object>>> ArchiveProject(Guid id, [FromQuery] bool archived = true, CancellationToken ct = default)
    {
        var project = await _db.Projects.FirstOrDefaultAsync(p => p.Id == id, ct)
                      ?? throw new NotFoundException("Project not found.");
        await _tenantAuth.EnsureOrganizationAccessAsync(project.OrganizationId, OrganizationRole.Administrator, ct);
        project.IsArchived = archived;
        await _db.SaveChangesAsync(ct);
        return Ok(ApiResponse<object>.Ok(new { project.Id, project.IsArchived }));
    }

    private static IReadOnlyList<string> DeserializeList(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Array.Empty<string>();
        try { return JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>(); }
        catch { return Array.Empty<string>(); }
    }
}

[ApiController]
[Route("api/v1/environments")]
[Authorize]
public class EnvironmentsController : ControllerBase
{
    private readonly IApplicationDbContext _db;
    private readonly ITenantAuthorizationService _tenantAuth;

    public EnvironmentsController(IApplicationDbContext db, ITenantAuthorizationService tenantAuth)
    {
        _db = db;
        _tenantAuth = tenantAuth;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<EnvironmentDto>>>> GetByProject([FromQuery] Guid projectId, CancellationToken ct)
    {
        var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectId, ct)
                      ?? throw new NotFoundException("Project not found.");
        await _tenantAuth.EnsureOrganizationAccessAsync(project.OrganizationId, null, ct);

        var envs = await _db.Environments.AsNoTracking()
            .Where(e => e.ProjectId == projectId)
            .OrderByDescending(e => e.IsDefault).ThenBy(e => e.Name)
            .Select(e => new EnvironmentDto(e.Id, e.ProjectId, e.Name, e.Type, e.BaseUrl, e.BuildVersion, e.AllowReplay, e.AllowBreakerTesting, e.IsDefault))
            .ToListAsync(ct);
        return Ok(ApiResponse<IReadOnlyList<EnvironmentDto>>.Ok(envs));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<EnvironmentDto>>> Create([FromBody] CreateEnvironmentRequest req, CancellationToken ct)
    {
        var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == req.ProjectId, ct)
                      ?? throw new NotFoundException("Project not found.");
        await _tenantAuth.EnsureOrganizationAccessAsync(project.OrganizationId, OrganizationRole.QaLead, ct);

        var env = new ProjectEnvironment
        {
            OrganizationId = project.OrganizationId,
            ProjectId = req.ProjectId,
            Name = req.Name.Trim(),
            Type = req.Type,
            BaseUrl = req.BaseUrl.Trim(),
            BuildVersion = req.BuildVersion?.Trim(),
            AllowReplay = req.Type != EnvironmentType.Production && req.AllowReplay,
            AllowBreakerTesting = req.Type != EnvironmentType.Production && req.AllowBreakerTesting,
            IsDefault = req.IsDefault
        };
        _db.Environments.Add(env);
        await _db.SaveChangesAsync(ct);

        return Ok(ApiResponse<EnvironmentDto>.Ok(new EnvironmentDto(
            env.Id, env.ProjectId, env.Name, env.Type, env.BaseUrl, env.BuildVersion, env.AllowReplay, env.AllowBreakerTesting, env.IsDefault)));
    }
}

[ApiController]
[Route("api/v1/teams")]
[Authorize]
public class TeamsController : ControllerBase
{
    private readonly IApplicationDbContext _db;
    private readonly ITenantAuthorizationService _tenantAuth;

    public TeamsController(IApplicationDbContext db, ITenantAuthorizationService tenantAuth)
    {
        _db = db;
        _tenantAuth = tenantAuth;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<TeamDto>>>> GetAll([FromQuery] Guid? organizationId, CancellationToken ct)
    {
        var orgId = await _tenantAuth.ResolveAndAuthorizeOrganizationAsync(organizationId, null, ct);
        var teams = await _db.Teams.AsNoTracking()
            .Where(t => t.OrganizationId == orgId)
            .Select(t => new TeamDto(t.Id, t.OrganizationId, t.ProjectId, t.Name, t.Description, t.Members.Count))
            .ToListAsync(ct);
        return Ok(ApiResponse<IReadOnlyList<TeamDto>>.Ok(teams));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<TeamDto>>> Create([FromBody] CreateTeamRequest req, [FromQuery] Guid? organizationId, CancellationToken ct)
    {
        var orgId = await _tenantAuth.ResolveAndAuthorizeOrganizationAsync(organizationId, OrganizationRole.Administrator, ct);
        var team = new Team
        {
            OrganizationId = orgId,
            ProjectId = req.ProjectId,
            Name = req.Name.Trim(),
            Description = req.Description?.Trim()
        };
        _db.Teams.Add(team);
        await _db.SaveChangesAsync(ct);
        return Ok(ApiResponse<TeamDto>.Ok(new TeamDto(team.Id, team.OrganizationId, team.ProjectId, team.Name, team.Description, 0)));
    }

    [HttpPost("{teamId:guid}/members")]
    public async Task<ActionResult<ApiResponse<object>>> AddMember(Guid teamId, [FromBody] AddTeamMemberRequest req, CancellationToken ct)
    {
        var team = await _db.Teams.AsNoTracking().FirstOrDefaultAsync(t => t.Id == teamId, ct)
                   ?? throw new NotFoundException("Team not found.");
        await _tenantAuth.EnsureOrganizationAccessAsync(team.OrganizationId, OrganizationRole.Administrator, ct);

        if (!await _db.TeamMembers.AnyAsync(m => m.TeamId == teamId && m.UserId == req.UserId, ct))
        {
            _db.TeamMembers.Add(new TeamMember { OrganizationId = team.OrganizationId, TeamId = teamId, UserId = req.UserId, TeamRole = req.TeamRole });
            await _db.SaveChangesAsync(ct);
        }
        return Ok(ApiResponse<object>.Ok(new { added = true }));
    }
}
