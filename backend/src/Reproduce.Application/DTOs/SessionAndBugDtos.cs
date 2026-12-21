using Reproduce.Domain.Enums;

namespace Reproduce.Application.DTOs;

public record StartSessionRequest(
    Guid ProjectId,
    Guid? EnvironmentId,
    string Title,
    string ApplicationUrl,
    string BrowserName,
    string BrowserVersion,
    string OperatingSystem,
    int ViewportWidth,
    int ViewportHeight,
    string? BuildVersion,
    string? TestIdentity);

public record SessionStepInput(
    int StepOrder,
    StepActionType ActionType,
    string Description,
    string? PageUrl,
    string? TargetSelector,
    string? DataTestId,
    string? AccessibleLabel,
    IReadOnlyList<string>? FallbackSelectors,
    string? ElementTag,
    string? InputValue,
    bool IsRedacted,
    string? MetadataJson,
    DateTime RecordedAt,
    long ElapsedMs);

public record NetworkLogInput(
    string Method,
    string Url,
    int? StatusCode,
    bool IsFailure,
    string? FailureReason,
    long DurationMs,
    string? RequestHeadersJson,
    string? ResponseHeadersJson,
    string? RequestBodySnippet,
    string? ResponseBodySnippet,
    bool ResponseBodyUnavailable,
    DateTime Timestamp);

public record ConsoleLogInput(
    string Level,
    string Message,
    string? StackTrace,
    string? SourceUrl,
    int? LineNumber,
    int? ColumnNumber,
    DateTime Timestamp);

public record IngestSessionEventsRequest(
    IReadOnlyList<SessionStepInput>? Steps,
    IReadOnlyList<NetworkLogInput>? NetworkLogs,
    IReadOnlyList<ConsoleLogInput>? ConsoleLogs);

public record BrowserSessionDto(
    Guid Id,
    Guid ProjectId,
    string ProjectName,
    Guid? EnvironmentId,
    string? EnvironmentName,
    Guid UserId,
    string UserName,
    string Title,
    string ApplicationUrl,
    string BrowserName,
    string BrowserVersion,
    string OperatingSystem,
    int ViewportWidth,
    int ViewportHeight,
    string? BuildVersion,
    SessionStatus Status,
    DateTime StartedAt,
    DateTime? EndedAt,
    long DurationMs,
    int StepCount,
    int NetworkRequestCount,
    int ErrorCount);

public record GenerateBugFromSessionRequest(
    string? Title,
    string? Description,
    BugSeverity? Severity,
    BugPriority? Priority,
    string? ExpectedResult,
    string? TesterNotes,
    bool IsDraft = false,
    Guid? AssigneeId = null);

public record CreateBugRequest(
    Guid ProjectId,
    Guid? EnvironmentId,
    Guid? SessionId,
    string Title,
    string Description,
    BugSeverity Severity,
    BugPriority Priority,
    string ApplicationUrl,
    string? ExpectedResult,
    string? ActualResult,
    string? StepsToReproduceMarkdown,
    string? TesterNotes,
    IReadOnlyList<string>? Labels,
    bool IsDraft = false);

public record UpdateBugRequest(
    string? Title,
    string? Description,
    BugSeverity? Severity,
    BugPriority? Priority,
    string? ExpectedResult,
    string? ActualResult,
    string? StepsToReproduceMarkdown,
    string? DeveloperNotes,
    string? TesterNotes,
    IReadOnlyList<string>? Labels,
    Guid? DuplicateOfBugId);

public record ChangeBugStatusRequest(BugStatus Status, string? Notes);
public record AssignBugRequest(Guid? AssigneeId, string? Notes);
public record BulkAssignBugsRequest(IReadOnlyList<Guid> BugIds, Guid AssigneeId);
public record AddBugCommentRequest(string Content, IReadOnlyList<Guid>? MentionedUserIds);

public record TriggerReplayRequest(Guid EnvironmentId, double PlaybackSpeed = 1.0, bool ConfirmNonProduction = false);

public record CreateTestSuiteRequest(Guid ProjectId, string Name, string? Description, string TargetFormUrl, string? FormSelector, string? SubmitSelector, IReadOnlyList<CreateTestCaseInput>? Cases);
public record CreateTestCaseInput(string Name, string CategoryKey, string TargetFieldName, string TargetFieldSelector, string InputValue, string ExpectedBehavior, BugSeverity DefaultSeverity);
public record RunBreakerRequest(Guid ProjectId, Guid EnvironmentId, string TargetUrl, string? FormSelector, string? SubmitSelector, Guid? TestSuiteId, IReadOnlyList<CreateTestCaseInput>? AdHocCases, bool ConfirmAuthorized = false);
