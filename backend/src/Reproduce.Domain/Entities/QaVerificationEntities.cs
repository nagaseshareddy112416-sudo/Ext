using Reproduce.Domain.Common;
using Reproduce.Domain.Enums;

namespace Reproduce.Domain.Entities;

public class QaVerificationRun : BaseEntity
{
    public Guid OrganizationId { get; set; }
    public Guid TriggeredByUserId { get; set; }
    public bool IsReleaseGate { get; set; }
    public string Status { get; set; } = "Completed";

    public int TotalChecks { get; set; }
    public int PassedChecks { get; set; }
    public int FailedChecks { get; set; }
    public int WarningChecks { get; set; }
    public int SkippedChecks { get; set; }

    public decimal? DetectionAccuracyPct { get; set; }
    public decimal? FalsePositiveRatePct { get; set; }
    public decimal? FalseNegativeRatePct { get; set; }
    public decimal? ReportAccuracyPct { get; set; }
    public decimal? SeverityAccuracyPct { get; set; }
    public decimal? CalculationAccuracyPct { get; set; }
    public decimal? ReplayReproRatePct { get; set; }
    public decimal? DuplicateAccuracyPct { get; set; }

    public bool ReleaseGatePassed { get; set; }
    public string SummaryJson { get; set; } = "{}";
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }

    public ICollection<QaVerificationResult> Results { get; set; } = new List<QaVerificationResult>();
}

public class QaVerificationResult : BaseEntity
{
    public Guid QaVerificationRunId { get; set; }
    public QaVerificationRun QaVerificationRun { get; set; } = null!;

    public string ScenarioKey { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public QaCheckStatus Status { get; set; } = QaCheckStatus.Passed;

    public string ExpectedOutcome { get; set; } = string.Empty;
    public string ActualOutcome { get; set; } = string.Empty;
    public string? ExpectedClassification { get; set; }
    public string? ActualClassification { get; set; }
    public string? ExpectedSeverity { get; set; }
    public string? ActualSeverity { get; set; }
    public string? CalculatedPriority { get; set; }
    public decimal Confidence { get; set; } = 1.0m;
    public string CalculationFactorsJson { get; set; } = "{}";
    public string RuleUsed { get; set; } = string.Empty;
    public string? Signature { get; set; }
    public string? Notes { get; set; }
    public long DurationMs { get; set; }
}
