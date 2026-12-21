using Reproduce.Domain.Enums;

namespace Reproduce.Application.DTOs;

public record OrganizationSummaryDto(Guid Id, string Name, string Slug, OrganizationRole Role, string PlanTier, OrganizationStatus Status = OrganizationStatus.Active, string? RejectionReason = null);
public record OrganizationDetailDto(Guid Id, string Name, string Slug, string? Description, string PlanTier, int MaxProjects, int MaxMembers, int MemberCount, int ProjectCount, OrganizationRole CurrentUserRole, OrganizationStatus Status = OrganizationStatus.Active, string? RejectionReason = null);
public record CreateOrganizationRequest(string Name, string? Description);
public record UpdateOrganizationRequest(string Name, string? Description);

public record MemberDto(Guid Id, Guid UserId, string Email, string FullName, string? JobTitle, OrganizationRole Role, bool IsActive, DateTime JoinedAt);
public record InviteMemberRequest(string Email, OrganizationRole Role);
public record UpdateMemberRoleRequest(OrganizationRole Role, bool IsActive);
public record InvitationDto(Guid Id, string Email, OrganizationRole Role, InvitationStatus Status, DateTime ExpiresAt, DateTime CreatedAt);

public record ProjectDto(Guid Id, Guid OrganizationId, string Name, string Key, string? Description, string BaseUrl, string? RepositoryUrl, IReadOnlyList<string> AllowedDomains, IReadOnlyList<string> RedactionRules, int OpenBugCount, int SessionCount, DateTime CreatedAt);
public record CreateProjectRequest(string Name, string Key, string BaseUrl, string? Description, string? RepositoryUrl, IReadOnlyList<string>? AllowedDomains, IReadOnlyList<string>? RedactionRules);
public record UpdateProjectRequest(string Name, string BaseUrl, string? Description, string? RepositoryUrl, IReadOnlyList<string>? AllowedDomains, IReadOnlyList<string>? RedactionRules);

public record EnvironmentDto(Guid Id, Guid ProjectId, string Name, EnvironmentType Type, string BaseUrl, string? BuildVersion, bool AllowReplay, bool AllowBreakerTesting, bool IsDefault);
public record CreateEnvironmentRequest(Guid ProjectId, string Name, EnvironmentType Type, string BaseUrl, string? BuildVersion, bool AllowReplay, bool AllowBreakerTesting, bool IsDefault);

public record TeamDto(Guid Id, Guid OrganizationId, Guid? ProjectId, string Name, string? Description, int MemberCount);
public record CreateTeamRequest(string Name, string? Description, Guid? ProjectId);
public record AddTeamMemberRequest(Guid UserId, string TeamRole = "Member");
