using Reproduce.Domain.Common;
using Reproduce.Domain.Enums;

namespace Reproduce.Domain.Entities;

public class BugReport : TenantEntity, ISoftDeletable
{
    public Guid ProjectId { get; set; }
    public Guid? EnvironmentId { get; set; }
    public Guid? SessionId { get; set; }
    public Guid ReporterId { get; set; }
    public Guid? AssigneeId { get; set; }
    public Guid? DuplicateOfBugId { get; set; }

    public string BugKey { get; set; } = string.Empty; // e.g., ACME-104
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public BugStatus Status { get; set; } = BugStatus.New;
    public BugSeverity Severity { get; set; } = BugSeverity.Medium;
    public BugPriority Priority { get; set; } = BugPriority.Normal;
    public bool IsDraft { get; set; }

    public string ApplicationUrl { get; set; } = string.Empty;
    public string? BrowserName { get; set; }
    public string? BrowserVersion { get; set; }
    public string? OperatingSystem { get; set; }
    public string? BuildVersion { get; set; }
    public string? TestIdentity { get; set; }

    public string? ExpectedResult { get; set; }
    public string? ActualResult { get; set; }
    public string? StepsToReproduceMarkdown { get; set; }
    public string? DeveloperNotes { get; set; }
    public string? TesterNotes { get; set; }
    public string? LabelsJson { get; set; }
    public string? RelatedBugIdsJson { get; set; }
    public string? TechnicalSummaryJson { get; set; }

    public DateTime? SubmittedAt { get; set; }
    public DateTime? ReproducedAt { get; set; }
    public DateTime? FixedAt { get; set; }
    public DateTime? VerifiedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public int ReopenCount { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }

    public Project Project { get; set; } = null!;
    public ProjectEnvironment? Environment { get; set; }
    public BrowserSession? Session { get; set; }
    public User Reporter { get; set; } = null!;
    public User? Assignee { get; set; }
    public BugReport? DuplicateOfBug { get; set; }

    public ICollection<BugAttachment> Attachments { get; set; } = new List<BugAttachment>();
    public ICollection<BugComment> Comments { get; set; } = new List<BugComment>();
    public ICollection<BugHistory> History { get; set; } = new List<BugHistory>();
    public ICollection<BugAssignment> Assignments { get; set; } = new List<BugAssignment>();
    public ICollection<ReplayRun> ReplayRuns { get; set; } = new List<ReplayRun>();
}

public class BugAttachment : TenantEntity
{
    public Guid BugReportId { get; set; }
    public Guid UploadedByUserId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string StoragePath { get; set; } = string.Empty;
    public bool IsScreenshot { get; set; }

    public BugReport BugReport { get; set; } = null!;
    public User UploadedByUser { get; set; } = null!;
}

public class BugComment : TenantEntity, ISoftDeletable
{
    public Guid BugReportId { get; set; }
    public Guid AuthorId { get; set; }
    public string Content { get; set; } = string.Empty;
    public string? MentionedUserIdsJson { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }

    public BugReport BugReport { get; set; } = null!;
    public User Author { get; set; } = null!;
}

public class BugHistory : TenantEntity
{
    public Guid BugReportId { get; set; }
    public Guid ActorUserId { get; set; }
    public string Action { get; set; } = string.Empty; // StatusChanged, Assigned, CommentAdded, Replayed, etc.
    public string? FieldName { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string? Notes { get; set; }

    public BugReport BugReport { get; set; } = null!;
    public User ActorUser { get; set; } = null!;
}

public class BugAssignment : TenantEntity
{
    public Guid BugReportId { get; set; }
    public Guid AssignedToUserId { get; set; }
    public Guid AssignedByUserId { get; set; }
    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UnassignedAt { get; set; }

    public BugReport BugReport { get; set; } = null!;
    public User AssignedToUser { get; set; } = null!;
    public User AssignedByUser { get; set; } = null!;
}
