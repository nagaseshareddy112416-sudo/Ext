using Reproduce.Domain.Common;
using Reproduce.Domain.Enums;

namespace Reproduce.Domain.Entities;

public class ReplayRun : TenantEntity
{
    public Guid BugReportId { get; set; }
    public Guid? SessionId { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid TriggeredByUserId { get; set; }
    public ReplayStatus Status { get; set; } = ReplayStatus.Queued;
    public string TargetBaseUrl { get; set; } = string.Empty;
    public double PlaybackSpeed { get; set; } = 1.0;
    public bool ReproducedIssue { get; set; }
    public int TotalSteps { get; set; }
    public int PassedSteps { get; set; }
    public int FailedStepOrder { get; set; }
    public string? FailureDiagnosis { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    public BugReport BugReport { get; set; } = null!;
    public ProjectEnvironment Environment { get; set; } = null!;
    public User TriggeredByUser { get; set; } = null!;
    public ICollection<ReplayStep> Steps { get; set; } = new List<ReplayStep>();
}

public class ReplayStep : TenantEntity
{
    public Guid ReplayRunId { get; set; }
    public Guid? OriginalStepId { get; set; }
    public int StepOrder { get; set; }
    public StepActionType ActionType { get; set; }
    public string Description { get; set; } = string.Empty;
    public ReplayStepStatus Status { get; set; } = ReplayStepStatus.Pending;
    public string? SelectorUsed { get; set; }
    public string? ScreenshotStoragePath { get; set; }
    public string? ConsoleErrorsJson { get; set; }
    public string? NetworkErrorsJson { get; set; }
    public string? ErrorDetails { get; set; }
    public long DurationMs { get; set; }

    public ReplayRun ReplayRun { get; set; } = null!;
}

public class TestSuite : TenantEntity, ISoftDeletable
{
    public Guid ProjectId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string TargetFormUrl { get; set; } = string.Empty;
    public string? FormSelector { get; set; }
    public string? SubmitSelector { get; set; }
    public Guid CreatedByUserId { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }

    public Project Project { get; set; } = null!;
    public User CreatedByUser { get; set; } = null!;
    public ICollection<TestCase> TestCases { get; set; } = new List<TestCase>();
    public ICollection<TestRun> TestRuns { get; set; } = new List<TestRun>();
}

public class TestCase : TenantEntity
{
    public Guid TestSuiteId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string CategoryKey { get; set; } = string.Empty; // Empty, Apostrophe, LongText, ScriptText, InvalidEmail, etc.
    public string TargetFieldName { get; set; } = string.Empty;
    public string TargetFieldSelector { get; set; } = string.Empty;
    public string InputValue { get; set; } = string.Empty;
    public string ExpectedBehavior { get; set; } = string.Empty;
    public BugSeverity DefaultSeverity { get; set; } = BugSeverity.Medium;
    public bool IsEnabled { get; set; } = true;
    public int SortOrder { get; set; }

    public TestSuite TestSuite { get; set; } = null!;
}

public class TestRun : TenantEntity
{
    public Guid ProjectId { get; set; }
    public Guid? TestSuiteId { get; set; }
    public Guid EnvironmentId { get; set; }
    public Guid TriggeredByUserId { get; set; }
    public string TargetUrl { get; set; } = string.Empty;
    public TestRunStatus Status { get; set; } = TestRunStatus.Queued;
    public int TotalCases { get; set; }
    public int PassedCount { get; set; }
    public int FailedCount { get; set; }
    public int WarningCount { get; set; }
    public int SecurityConcernCount { get; set; }
    public int ValidationIssueCount { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    public Project Project { get; set; } = null!;
    public TestSuite? TestSuite { get; set; }
    public ProjectEnvironment Environment { get; set; } = null!;
    public User TriggeredByUser { get; set; } = null!;
    public ICollection<TestResult> Results { get; set; } = new List<TestResult>();
}

public class TestResult : TenantEntity
{
    public Guid TestRunId { get; set; }
    public Guid? TestCaseId { get; set; }
    public string TestCaseName { get; set; } = string.Empty;
    public string CategoryKey { get; set; } = string.Empty;
    public string FieldName { get; set; } = string.Empty;
    public string InputValuePreview { get; set; } = string.Empty;
    public string ExpectedResult { get; set; } = string.Empty;
    public string ActualResult { get; set; } = string.Empty;
    public int? HttpStatusCode { get; set; }
    public long ExecutionTimeMs { get; set; }
    public string? ErrorDetails { get; set; }
    public TestResultCategory Category { get; set; } = TestResultCategory.Passed;
    public BugSeverity Severity { get; set; } = BugSeverity.Low;
    public string? SuggestedDiagnosis { get; set; }

    public TestRun TestRun { get; set; } = null!;
}

public class Notification : TenantEntity
{
    public Guid RecipientUserId { get; set; }
    public Guid? ActorUserId { get; set; }
    public NotificationType Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? EntityType { get; set; } // BugReport, ReplayRun, TestRun
    public Guid? EntityId { get; set; }
    public string? ActionUrl { get; set; }
    public bool IsRead { get; set; }
    public DateTime? ReadAt { get; set; }

    public User RecipientUser { get; set; } = null!;
    public User? ActorUser { get; set; }
}

public class AuditLog : TenantEntity
{
    public Guid? UserId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public Guid? EntityId { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public string? DetailsJson { get; set; }
}
