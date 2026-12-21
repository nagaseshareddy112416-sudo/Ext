using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Reproduce.Application.DTOs;
using Reproduce.Domain.Enums;

namespace Reproduce.Infrastructure.Services;

/// <summary>
/// Deterministic, rule-based Severity & Priority calculator with explicit factor breakdown.
/// </summary>
public static class SeverityPriorityCalculator
{
    public static SeverityCalculationResult Calculate(SeverityCalculationInput input)
    {
        var userImpact = Math.Clamp(input.UserImpact, 1, 5);
        var funcImpact = Math.Clamp(input.FunctionalImpact, 1, 5);
        var freq = Math.Clamp(input.FrequencyReproducibility, 1, 5);
        var scope = Math.Clamp(input.AffectedScope, 1, 5);
        var urgency = Math.Clamp(input.BusinessUrgency, 1, 5);
        var releaseImpact = Math.Clamp(input.ReleaseImpact, 1, 5);

        var score = (userImpact * 3) + (funcImpact * 3) + (freq * 2) + (scope * 2);
        if (!input.WorkaroundAvailable) score += 4;
        if (input.DataIntegrityImpact) score += 6;
        if (input.SecurityImpact) score += 7;

        BugSeverity severity;
        string ruleUsed;
        if (input.SecurityImpact && input.DataIntegrityImpact || score >= 44)
        {
            severity = BugSeverity.Critical;
            ruleUsed = "SEV-CRIT-01: Security+DataIntegrity override or weighted score >= 44";
        }
        else if (score >= 33)
        {
            severity = BugSeverity.High;
            ruleUsed = "SEV-HIGH-02: Weighted impact score 33..43";
        }
        else if (score >= 22)
        {
            severity = BugSeverity.Medium;
            ruleUsed = "SEV-MED-03: Weighted impact score 22..32";
        }
        else
        {
            severity = BugSeverity.Low;
            ruleUsed = "SEV-LOW-04: Weighted impact score < 22";
        }

        // Priority is kept separate from Severity by factoring in business urgency & release impact
        var priorityScore = ((5 - (int)severity) * 3) + (urgency * 2) + (releaseImpact * 2) + (input.WorkaroundAvailable ? 0 : 2);
        var priority = priorityScore >= 24 ? BugPriority.Urgent
            : priorityScore >= 18 ? BugPriority.High
            : priorityScore >= 12 ? BugPriority.Normal
            : BugPriority.Low;

        var confidence = (input.SecurityImpact || input.DataIntegrityImpact || !input.WorkaroundAvailable) ? 0.95m : 0.88m;
        var explanation = $"Severity={severity} (score={score}) via {ruleUsed}; Priority={priority} (businessUrgency={urgency}, releaseImpact={releaseImpact}, workaround={input.WorkaroundAvailable}).";

        var factors = new Dictionary<string, object>
        {
            ["userImpact"] = userImpact,
            ["functionalImpact"] = funcImpact,
            ["frequencyReproducibility"] = freq,
            ["affectedScope"] = scope,
            ["workaroundAvailable"] = input.WorkaroundAvailable,
            ["dataIntegrityImpact"] = input.DataIntegrityImpact,
            ["securityImpact"] = input.SecurityImpact,
            ["businessUrgency"] = urgency,
            ["releaseImpact"] = releaseImpact,
            ["weightedSeverityScore"] = score,
            ["priorityScore"] = priorityScore
        };

        return new SeverityCalculationResult(severity, priority, confidence, ruleUsed, explanation, factors);
    }
}

/// <summary>
/// Deterministic evidence-based bug classification verifier.
/// </summary>
public static class BugClassificationVerifier
{
    public static ClassificationResult Classify(ClassificationEvidenceInput ev)
    {
        if (ev.SignalStrength < 0.65m)
        {
            return new ClassificationResult(QaClassification.NeedsReview, ev.SignalStrength,
                "CLS-REV-00: Insufficient confidence (< 0.65)", "Evidence signal too weak for definite classification.");
        }

        if (ev.IsAutomationTimeoutOrSelectorError)
            return new ClassificationResult(QaClassification.AutomationReplayFailure, 0.94m, "CLS-AUTO-09", "Playwright selector/timeout automation error detected.");

        if (ev.IsSecuritySensitive)
            return new ClassificationResult(QaClassification.SecurityFinding, 0.96m, "CLS-SEC-07", "Security-sensitive exposure or auth bypass evidence.");

        if (ev.IsDatabasePersistenceFailure)
            return new ClassificationResult(QaClassification.DatabasePersistenceBug, 0.93m, "CLS-DB-05", "Database persistence mismatch or constraint failure.");

        if (ev.IsValidationRuleViolation)
            return new ClassificationResult(QaClassification.ValidationBug, 0.92m, "CLS-VAL-03", "Field or input validation rule mismatch.");

        if (ev.HttpStatusCode is >= 500 or 400 or 401 or 403 or 404 or 422)
            return new ClassificationResult(QaClassification.ApiBug, 0.91m, "CLS-API-04", $"HTTP {ev.HttpStatusCode} API failure evidence.");

        if (ev.DurationMs is > 3000)
            return new ClassificationResult(QaClassification.PerformanceBug, 0.87m, "CLS-PERF-06", $"Response latency {ev.DurationMs}ms exceeded 3000ms threshold.");

        if (ev.IsBrowserCompatibilityIssue)
            return new ClassificationResult(QaClassification.CompatibilityBug, 0.86m, "CLS-COMP-08", "Browser-specific compatibility failure.");

        if (ev.HasLayoutOverlapOrUiDefect)
            return new ClassificationResult(QaClassification.UiUxBug, 0.88m, "CLS-UI-02", "Visual layout or UI interaction defect.");

        if (ev.HasJsError)
            return new ClassificationResult(QaClassification.FunctionalBug, 0.90m, "CLS-FUNC-01", "Unhandled runtime JavaScript functional error.");

        return new ClassificationResult(QaClassification.NeedsReview, 0.55m, "CLS-REV-00", "No primary failure signature matched.");
    }
}

/// <summary>
/// Verifies all 13 accuracy requirements on a bug report before finalization.
/// </summary>
public static class BugReportAccuracyVerifier
{
    public static BugReportVerificationResult Verify(BugReportVerificationInput r)
    {
        var passed = new List<string>();
        var failed = new List<string>();

        void Check(bool ok, string name) { if (ok) passed.Add(name); else failed.Add(name); }

        Check(!string.IsNullOrWhiteSpace(r.PageUrl) && Uri.TryCreate(r.PageUrl, UriKind.Absolute, out _), "Valid Page URL");
        Check(r.ProjectId != Guid.Empty && r.EnvironmentId is not null && r.EnvironmentId != Guid.Empty, "Project & Environment");
        Check(!string.IsNullOrWhiteSpace(r.FieldOrComponent), "Field / Component");
        var ordered = r.StepOrders.Count > 0 && r.StepOrders.SequenceEqual(r.StepOrders.OrderBy(x => x));
        Check(ordered, "Ordered Reproduction Steps");
        Check(!string.IsNullOrWhiteSpace(r.ExpectedResult), "Expected Result");
        Check(!string.IsNullOrWhiteSpace(r.ActualResult), "Actual Result");
        Check(r.ScreenshotExecutionId is null || r.ScreenshotExecutionId == r.ExecutionId, "Screenshot Execution Match");
        Check(r.ConsoleExecutionId is null || r.ConsoleExecutionId == r.ExecutionId, "Console Logs Execution Match");
        Check(r.NetworkExecutionId is null || r.NetworkExecutionId == r.ExecutionId, "Network Logs Execution Match");
        Check(!string.IsNullOrWhiteSpace(r.BrowserName) && !string.IsNullOrWhiteSpace(r.OperatingSystem), "Browser & OS Metadata");
        Check(r.StartedAt is not null && r.DurationMs >= 0, "Timestamp & Duration");
        Check(!r.ContainsUnredactedSecret, "Sensitive Data Redacted");
        Check(!r.HasUnrelatedArtifacts, "No Unrelated Artifacts");

        var canClaimReproduced = r.ReproductionExecuted && r.ReproductionPassed;
        var status = failed.Count == 0 ? ReportAccuracyStatus.Verified
            : failed.Count <= 2 && !r.ContainsUnredactedSecret && !r.HasUnrelatedArtifacts ? ReportAccuracyStatus.PartiallyVerified
            : r.ContainsUnredactedSecret || r.HasUnrelatedArtifacts || failed.Count >= 5 ? ReportAccuracyStatus.Incorrect
            : ReportAccuracyStatus.NeedsReview;

        return new BugReportVerificationResult(status, passed, failed, canClaimReproduced);
    }
}

/// <summary>
/// Verifies field-testing rule calculations, distinguishing char count, UTF-8 byte count, and numeric precision.
/// </summary>
public static class FieldCalculationVerifier
{
    public static FieldRuleVerificationOutcome Verify(FieldRuleExpectationInput f)
    {
        var val = f.InputValue ?? string.Empty;
        var charLen = new StringInfo(val).LengthInTextElements;
        var utf8Bytes = Encoding.UTF8.GetByteCount(val);

        bool expectedValid = true;
        if (f.IsRequired && string.IsNullOrWhiteSpace(val)) expectedValid = false;
        if (f.MinLength.HasValue && val.Length > 0 && val.Length < f.MinLength.Value) expectedValid = false;
        if (f.MaxLength.HasValue && val.Length > f.MaxLength.Value) expectedValid = false;

        if (f.FieldType.Equals("Email", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(val))
        {
            if (!val.Contains('@') || !val.Contains('.') || val.Contains("..")) expectedValid = false;
        }
        else if (f.FieldType.Equals("Number", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(val))
        {
            if (!decimal.TryParse(val, NumberStyles.Number, CultureInfo.InvariantCulture, out var num))
                expectedValid = false;
            else
            {
                if (f.MinValue.HasValue && num < f.MinValue.Value) expectedValid = false;
                if (f.MaxValue.HasValue && num > f.MaxValue.Value) expectedValid = false;
                if (f.MaxDecimalPlaces.HasValue)
                {
                    var parts = val.Split('.');
                    if (parts.Length == 2 && parts[1].Length > f.MaxDecimalPlaces.Value) expectedValid = false;
                }
            }
        }

        var backendAccepted = f.HttpStatusCode is null || (f.HttpStatusCode >= 200 && f.HttpStatusCode < 300);
        var actualValid = f.FrontendAccepted && backendAccepted && (f.PersistedOk ?? true);
        var passed = expectedValid == actualValid;
        var reason = passed
            ? $"ExpectedValid={expectedValid} matched ActualValid={actualValid} (chars={charLen}, utf8Bytes={utf8Bytes})."
            : $"Mismatch: ExpectedValid={expectedValid}, ActualValid={actualValid} (frontend={f.FrontendAccepted}, http={f.HttpStatusCode}).";

        return new FieldRuleVerificationOutcome(passed, expectedValid, actualValid, charLen, utf8Bytes, reason);
    }
}

/// <summary>
/// Decimal-safe statistics & KPI verifier excluding skipped/cancelled/blocked/incomplete tests from denominators.
/// </summary>
public static class StatisticsAccuracyVerifier
{
    public static StatisticsVerificationResult Verify(
        StatisticsSourceInput src,
        int reportedTotalBugs,
        int reportedOpenBugs,
        int reportedResolvedBugs,
        int reportedCriticalBugs)
    {
        var mismatches = new List<string>();
        if (src.TotalBugRecords != reportedTotalBugs) mismatches.Add($"TotalBugs: expected {src.TotalBugRecords}, got {reportedTotalBugs}");
        if (src.OpenBugRecords != reportedOpenBugs) mismatches.Add($"OpenBugs: expected {src.OpenBugRecords}, got {reportedOpenBugs}");
        if (src.ResolvedBugRecords != reportedResolvedBugs) mismatches.Add($"ResolvedBugs: expected {src.ResolvedBugRecords}, got {reportedResolvedBugs}");
        if (src.CriticalBugRecords != reportedCriticalBugs) mismatches.Add($"CriticalBugs: expected {src.CriticalBugRecords}, got {reportedCriticalBugs}");

        var eligible = src.PassedTests + src.FailedTests;
        decimal? passRate = eligible > 0 ? Math.Round((decimal)src.PassedTests / eligible * 100m, 2) : null;
        decimal? failRate = eligible > 0 ? Math.Round((decimal)src.FailedTests / eligible * 100m, 2) : null;
        decimal? reproRate = src.EligibleReproAttempts > 0
            ? Math.Round((decimal)src.ReproducedEligibleBugs / src.EligibleReproAttempts * 100m, 2)
            : null;
        decimal? avgExec = src.ValidExecutionCount > 0
            ? Math.Round((decimal)src.TotalValidDurationMs / src.ValidExecutionCount, 2)
            : null;

        return new StatisticsVerificationResult(mismatches.Count == 0, passRate, failRate, reproRate, avgExec, mismatches);
    }
}

/// <summary>
/// Normalized duplicate signature generator combining project, component, error type, environment, and evidence.
/// </summary>
public static class DuplicateSignatureEngine
{
    public static string ComputeSignature(DuplicateSignatureInput input)
    {
        var normalized = string.Join("|",
            input.ProjectId.ToString("N"),
            input.Component.Trim().ToLowerInvariant(),
            input.ErrorType.Trim().ToLowerInvariant(),
            input.EnvironmentName.Trim().ToLowerInvariant(),
            input.EvidenceSummary.Trim().ToLowerInvariant());
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexString(bytes)[..16];
    }
}
