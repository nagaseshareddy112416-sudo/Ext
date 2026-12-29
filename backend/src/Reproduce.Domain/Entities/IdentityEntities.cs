using Reproduce.Domain.Common;
using Reproduce.Domain.Enums;

namespace Reproduce.Domain.Entities;

public class User : BaseEntity
{
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? AvatarUrl { get; set; }
    public string? JobTitle { get; set; }
    public string? DateOfBirth { get; set; }
    public string? Location { get; set; }
    public bool EmailVerified { get; set; }
    public string? EmailVerificationToken { get; set; }
    public DateTime? EmailVerificationExpiresAt { get; set; }
    public string? PasswordResetToken { get; set; }
    public DateTime? PasswordResetExpiresAt { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsSuperAdmin { get; set; }
    public DateTime? LastLoginAt { get; set; }

    public UserPreference? Preference { get; set; }
    public ICollection<OrganizationMember> Memberships { get; set; } = new List<OrganizationMember>();
    public ICollection<UserRefreshToken> RefreshTokens { get; set; } = new List<UserRefreshToken>();
}

public class UserPreference : BaseEntity
{
    public Guid UserId { get; set; }
    public string Theme { get; set; } = "dark";
    public Guid? DefaultOrganizationId { get; set; }
    public Guid? DefaultProjectId { get; set; }
    public bool EmailNotificationsEnabled { get; set; } = true;
    public bool InAppNotificationsEnabled { get; set; } = true;
    public string Timezone { get; set; } = "UTC";

    public User User { get; set; } = null!;
}

public class UserRefreshToken : BaseEntity
{
    public Guid UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public string? DeviceInfo { get; set; }
    public string? IpAddress { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public bool IsRevoked => RevokedAt.HasValue;
    public bool IsExpired => DateTime.UtcNow >= ExpiresAt;

    public User User { get; set; } = null!;
}

public class Organization : BaseEntity, ISoftDeletable
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? LogoUrl { get; set; }
    public string PlanTier { get; set; } = "enterprise";
    public int MaxProjects { get; set; } = 50;
    public int MaxMembers { get; set; } = 200;
    public OrganizationStatus Status { get; set; } = OrganizationStatus.Active;
    public string? RejectionReason { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }

    public ICollection<OrganizationMember> Members { get; set; } = new List<OrganizationMember>();
    public ICollection<Project> Projects { get; set; } = new List<Project>();
    public ICollection<Team> Teams { get; set; } = new List<Team>();
    public ICollection<Invitation> Invitations { get; set; } = new List<Invitation>();
}

public class OrganizationMember : TenantEntity
{
    public Guid UserId { get; set; }
    public OrganizationRole Role { get; set; } = OrganizationRole.Tester;
    public bool IsActive { get; set; } = true;
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;

    public Organization Organization { get; set; } = null!;
    public User User { get; set; } = null!;
}

public class Invitation : TenantEntity
{
    public string Email { get; set; } = string.Empty;
    public OrganizationRole Role { get; set; } = OrganizationRole.Tester;
    public string Token { get; set; } = string.Empty;
    public InvitationStatus Status { get; set; } = InvitationStatus.Pending;
    public Guid InvitedByUserId { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? AcceptedAt { get; set; }

    public Organization Organization { get; set; } = null!;
    public User InvitedByUser { get; set; } = null!;
}
