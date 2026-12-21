namespace Reproduce.Domain.Enums;

public enum QaClassification
{
    FunctionalBug = 1,
    UiUxBug = 2,
    ValidationBug = 3,
    ApiBug = 4,
    DatabasePersistenceBug = 5,
    PerformanceBug = 6,
    SecurityFinding = 7,
    CompatibilityBug = 8,
    AutomationReplayFailure = 9,
    NeedsReview = 10
}

public enum ReportAccuracyStatus
{
    Verified = 1,
    PartiallyVerified = 2,
    NeedsReview = 3,
    Incorrect = 4
}

public enum IndependentReproOutcome
{
    Reproduced = 1,
    NotReproduced = 2,
    Intermittent = 3,
    ReplayFailed = 4,
    NeedsManualVerification = 5
}

public enum QaCheckStatus
{
    Passed = 1,
    Failed = 2,
    Warning = 3,
    Skipped = 4
}
