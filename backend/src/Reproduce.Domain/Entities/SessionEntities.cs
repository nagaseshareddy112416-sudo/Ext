using Reproduce.Domain.Common;
using Reproduce.Domain.Enums;

namespace Reproduce.Domain.Entities;

public class BrowserSession : TenantEntity, ISoftDeletable
{
    public Guid ProjectId { get; set; }
    public Guid? EnvironmentId { get; set; }
    public Guid UserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string ApplicationUrl { get; set; } = string.Empty;
    public string BrowserName { get; set; } = string.Empty;
    public string BrowserVersion { get; set; } = string.Empty;
    public string OperatingSystem { get; set; } = string.Empty;
    public int ViewportWidth { get; set; }
    public int ViewportHeight { get; set; }
    public string? BuildVersion { get; set; }
    public string? TestIdentity { get; set; } // Privacy-controlled test account label
    public SessionStatus Status { get; set; } = SessionStatus.Recording;
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? EndedAt { get; set; }
    public long DurationMs { get; set; }
    public int StepCount { get; set; }
    public int NetworkRequestCount { get; set; }
    public int ErrorCount { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }

    public Project Project { get; set; } = null!;
    public ProjectEnvironment? Environment { get; set; }
    public User User { get; set; } = null!;
    public ICollection<SessionStep> Steps { get; set; } = new List<SessionStep>();
    public ICollection<SessionScreenshot> Screenshots { get; set; } = new List<SessionScreenshot>();
    public ICollection<SessionNetworkLog> NetworkLogs { get; set; } = new List<SessionNetworkLog>();
    public ICollection<SessionConsoleLog> ConsoleLogs { get; set; } = new List<SessionConsoleLog>();
    public ICollection<BugReport> BugReports { get; set; } = new List<BugReport>();
}

public class SessionStep : TenantEntity
{
    public Guid SessionId { get; set; }
    public int StepOrder { get; set; }
    public StepActionType ActionType { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? PageUrl { get; set; }
    public string? TargetSelector { get; set; }
    public string? DataTestId { get; set; }
    public string? AccessibleLabel { get; set; }
    public string? FallbackSelectorsJson { get; set; }
    public string? ElementTag { get; set; }
    public string? InputValue { get; set; } // Automatically redacted if sensitive
    public bool IsRedacted { get; set; }
    public string? MetadataJson { get; set; }
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;
    public long ElapsedMs { get; set; }

    public BrowserSession Session { get; set; } = null!;
}

public class SessionScreenshot : TenantEntity
{
    public Guid SessionId { get; set; }
    public Guid? StepId { get; set; }
    public string StoragePath { get; set; } = string.Empty;
    public string ContentType { get; set; } = "image/png";
    public long FileSizeBytes { get; set; }
    public string? Caption { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public DateTime CapturedAt { get; set; } = DateTime.UtcNow;

    public BrowserSession Session { get; set; } = null!;
}

public class SessionNetworkLog : TenantEntity
{
    public Guid SessionId { get; set; }
    public string Method { get; set; } = "GET";
    public string Url { get; set; } = string.Empty;
    public int? StatusCode { get; set; }
    public bool IsFailure { get; set; }
    public string? FailureReason { get; set; }
    public long DurationMs { get; set; }
    public string? RequestHeadersJson { get; set; } // Auth/cookie headers redacted
    public string? ResponseHeadersJson { get; set; }
    public string? RequestBodySnippet { get; set; }
    public string? ResponseBodySnippet { get; set; }
    public bool ResponseBodyUnavailable { get; set; } // Respects MV3/CORS limitations explicitly
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    public BrowserSession Session { get; set; } = null!;
}

public class SessionConsoleLog : TenantEntity
{
    public Guid SessionId { get; set; }
    public string Level { get; set; } = "error"; // error, warn, info, unhandledrejection
    public string Message { get; set; } = string.Empty;
    public string? StackTrace { get; set; }
    public string? SourceUrl { get; set; }
    public int? LineNumber { get; set; }
    public int? ColumnNumber { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    public BrowserSession Session { get; set; } = null!;
}
