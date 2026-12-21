using Reproduce.Domain.Common;
using Reproduce.Domain.Enums;

namespace Reproduce.Domain.Entities;

public class Role : BaseEntity
{
    public string Key { get; set; } = string.Empty; // super_admin, org_admin, team_lead, tester
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Scope { get; set; } = "organization"; // platform | organization | project
    public bool IsSystem { get; set; } = true;

    public ICollection<RolePermission> RolePermissions { get; set; } = new List<RolePermission>();
}

public class Permission : BaseEntity
{
    public string Key { get; set; } = string.Empty; // e.g., bug.create, project.assign_members
    public string Category { get; set; } = string.Empty; // organization, project, user, testing, bug, recording, analytics, settings
    public string Description { get; set; } = string.Empty;

    public ICollection<RolePermission> RolePermissions { get; set; } = new List<RolePermission>();
}

public class RolePermission : BaseEntity
{
    public Guid RoleId { get; set; }
    public Guid PermissionId { get; set; }

    public Role Role { get; set; } = null!;
    public Permission Permission { get; set; } = null!;
}

public class OrganizationRequest : BaseEntity
{
    public Guid OrganizationId { get; set; }
    public Guid RequestedByUserId { get; set; }
    public string OrganizationName { get; set; } = string.Empty;
    public string AdminEmail { get; set; } = string.Empty;
    public string AdminName { get; set; } = string.Empty;
    public OrganizationStatus Status { get; set; } = OrganizationStatus.PendingApproval;
    public string? Notes { get; set; }
    public string? ReviewerNotes { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public DateTime? ReviewedAt { get; set; }

    public Organization Organization { get; set; } = null!;
    public User RequestedByUser { get; set; } = null!;
}

public class TestingTask : TenantEntity
{
    public Guid ProjectId { get; set; }
    public Guid? SessionId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid AssignedToUserId { get; set; }
    public Guid AssignedByUserId { get; set; }
    public TestingTaskStatus Status { get; set; } = TestingTaskStatus.Pending;
    public BugPriority Priority { get; set; } = BugPriority.Normal;
    public DateTime? DueDate { get; set; }
    public DateTime? CompletedAt { get; set; }

    public Project Project { get; set; } = null!;
    public User AssignedToUser { get; set; } = null!;
    public User AssignedByUser { get; set; } = null!;
}
