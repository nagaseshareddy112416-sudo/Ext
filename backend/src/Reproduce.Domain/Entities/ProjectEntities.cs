using Reproduce.Domain.Common;
using Reproduce.Domain.Enums;

namespace Reproduce.Domain.Entities;

public class Project : TenantEntity, ISoftDeletable
{
    public string Name { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty; // e.g., ACME
    public string? Description { get; set; }
    public string BaseUrl { get; set; } = string.Empty;
    public string? RepositoryUrl { get; set; }
    public string? AllowedDomainsJson { get; set; } // JSON array of authorized domains for recording/breaker
    public string? RedactionRulesJson { get; set; } // Custom field selectors/keys to redact
    public int NextBugSequence { get; set; } = 1;
    public bool IsArchived { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }

    public Organization Organization { get; set; } = null!;
    public ICollection<ProjectEnvironment> Environments { get; set; } = new List<ProjectEnvironment>();
    public ICollection<Team> Teams { get; set; } = new List<Team>();
    public ICollection<ProjectMember> ProjectMembers { get; set; } = new List<ProjectMember>();
    public ICollection<BrowserSession> Sessions { get; set; } = new List<BrowserSession>();
    public ICollection<BugReport> BugReports { get; set; } = new List<BugReport>();
    public ICollection<TestSuite> TestSuites { get; set; } = new List<TestSuite>();
}

public class ProjectEnvironment : TenantEntity
{
    public Guid ProjectId { get; set; }
    public string Name { get; set; } = string.Empty; // Development, Staging, Production
    public EnvironmentType Type { get; set; } = EnvironmentType.Staging;
    public string BaseUrl { get; set; } = string.Empty;
    public string? BuildVersion { get; set; }
    public bool AllowReplay { get; set; } = true;
    public bool AllowBreakerTesting { get; set; } = true;
    public bool IsDefault { get; set; }

    public Project Project { get; set; } = null!;
}

public class Team : TenantEntity, ISoftDeletable
{
    public Guid? ProjectId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }

    public Organization Organization { get; set; } = null!;
    public Project? Project { get; set; }
    public ICollection<TeamMember> Members { get; set; } = new List<TeamMember>();
}

public class TeamMember : TenantEntity
{
    public Guid TeamId { get; set; }
    public Guid UserId { get; set; }
    public string TeamRole { get; set; } = "Member";

    public Team Team { get; set; } = null!;
    public User User { get; set; } = null!;
}

public class ProjectMember : TenantEntity
{
    public Guid ProjectId { get; set; }
    public Guid UserId { get; set; }
    public OrganizationRole AssignedRole { get; set; } = OrganizationRole.Tester;
    public Guid? AssignedByUserId { get; set; }

    public Project Project { get; set; } = null!;
    public User User { get; set; } = null!;
}
