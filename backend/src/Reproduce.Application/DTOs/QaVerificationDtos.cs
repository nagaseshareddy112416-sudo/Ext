using Reproduce.Domain.Enums;

namespace Reproduce.Application.DTOs;

public record SeverityCalculationInput(
    int UserImpact,
    int FunctionalImpact,
    int FrequencyReproducibility,
    int AffectedScope,
    bool WorkaroundAvailable,
    bool DataIntegrityImpact,
    bool SecurityImpact,
    int BusinessUrgency = 3,
    int ReleaseImpact = 3);

public record SeverityCalculationResult(
    BugSeverity Severity,
    BugPriority Priority,
    decimal Confidence,
    string RuleUsed,
    string Explanation,
    IReadOnlyDictionary<string, object> Factors);

public record ClassificationEvidenceInput(
    int? HttpStatusCode,
    bool HasJsError,
    bool HasLayoutOverlapOrUiDefect,
    bool IsValidationRuleViolation,
    bool IsDatabasePersistenceFailure,
    long? DurationMs,
    bool IsSecuritySensitive,
    bool IsBrowserCompatibilityIssue,
    bool IsAutomationTimeoutOrSelectorError,
    decimal SignalStrength = 0.9m);

public record ClassificationResult(
    QaClassification Classification,
    decimal Confidence,
    string RuleUsed,
    string Reason);

public record BugReportVerificationInput(
    string? PageUrl,
    Guid ProjectId,
    Guid? EnvironmentId,
    string? FieldOrComponent,
    IReadOnlyList<int> StepOrders,
    string? ExpectedResult,
    string? ActualResult,
    Guid? ScreenshotExecutionId,
    Guid? ConsoleExecutionId,
    Guid? NetworkExecutionId,
    Guid ExecutionId,
    string? BrowserName,
    string? OperatingSystem,
    DateTime? StartedAt,
    long DurationMs,
    bool ContainsUnredactedSecret,
    bool HasUnrelatedArtifacts,
    bool ReproductionExecuted,
    bool ReproductionPassed);

public record BugReportVerificationResult(
    ReportAccuracyStatus Status,
    IReadOnlyList<string> PassedChecks,
    IReadOnlyList<string> FailedChecks,
    bool CanClaimReproduced);

public record FieldRuleExpectationInput(
    string FieldName,
    string FieldType,
    bool IsRequired,
    int? MinLength,
    int? MaxLength,
    decimal? MinValue,
    decimal? MaxValue,
    int? MaxDecimalPlaces,
    string InputValue,
    bool FrontendAccepted,
    int? HttpStatusCode,
    bool? PersistedOk);

public record FieldRuleVerificationOutcome(
    bool Passed,
    bool ExpectedValid,
    bool ActualValid,
    int CharLength,
    int Utf8ByteLength,
    string Reason);

public record StatisticsSourceInput(
    int TotalBugRecords,
    int OpenBugRecords,
    int ResolvedBugRecords,
    int CriticalBugRecords,
    int PassedTests,
    int FailedTests,
    int SkippedTests,
    int CancelledTests,
    int BlockedTests,
    int IncompleteTests,
    int ReproducedEligibleBugs,
    int EligibleReproAttempts,
    long TotalValidDurationMs,
    int ValidExecutionCount);

public record StatisticsVerificationResult(
    bool AllMatch,
    decimal? PassRatePct,
    decimal? FailRatePct,
    decimal? ReproductionRatePct,
    decimal? AvgExecutionTimeMs,
    IReadOnlyList<string> Mismatches);

public record DuplicateSignatureInput(
    Guid ProjectId,
    string Component,
    string ErrorType,
    string EnvironmentName,
    string EvidenceSummary);
