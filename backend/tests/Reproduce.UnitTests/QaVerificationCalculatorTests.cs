using FluentAssertions;
using Reproduce.Application.DTOs;
using Reproduce.Domain.Enums;
using Reproduce.Infrastructure.Services;

namespace Reproduce.UnitTests;

public class QaVerificationCalculatorTests
{
    [Fact]
    public void SeverityCalculator_SecurityAndDataIntegrity_ReturnsCriticalAndP0()
    {
        var result = SeverityPriorityCalculator.Calculate(
            new SeverityCalculationInput(5, 5, 5, 5, false, true, true, 5, 5));

        result.Severity.Should().Be(BugSeverity.Critical);
        result.Priority.Should().Be(BugPriority.Urgent);
        result.RuleUsed.Should().Contain("SEV-CRIT-01");
        result.Factors.Should().ContainKey("weightedSeverityScore");
    }

    [Fact]
    public void SeverityCalculator_KeepsPrioritySeparateFromSeverity()
    {
        // Medium severity but high business urgency & release impact -> P1_Urgent
        var urgentMedium = SeverityPriorityCalculator.Calculate(
            new SeverityCalculationInput(2, 2, 3, 2, true, false, false, 5, 5));
        // Medium severity with low business urgency & release impact -> P2_Normal or P3_Low
        var lowUrgencyMedium = SeverityPriorityCalculator.Calculate(
            new SeverityCalculationInput(2, 2, 3, 2, true, false, false, 1, 1));

        urgentMedium.Severity.Should().Be(BugSeverity.Medium);
        lowUrgencyMedium.Severity.Should().Be(BugSeverity.Medium);
        urgentMedium.Priority.Should().NotBe(lowUrgencyMedium.Priority);
    }

    [Fact]
    public void ClassificationVerifier_LowConfidence_ReturnsNeedsReview()
    {
        var res = BugClassificationVerifier.Classify(
            new ClassificationEvidenceInput(500, false, false, false, false, 100, false, false, false, 0.40m));

        res.Classification.Should().Be(QaClassification.NeedsReview);
    }

    [Fact]
    public void ClassificationVerifier_AutomationTimeout_DistinguishedFromAppBug()
    {
        var res = BugClassificationVerifier.Classify(
            new ClassificationEvidenceInput(null, false, false, false, false, 10000, false, false, true, 0.95m));

        res.Classification.Should().Be(QaClassification.AutomationReplayFailure);
    }

    [Fact]
    public void ReportAccuracyVerifier_BlocksUnredactedSecretAndUnexecutedRepro()
    {
        var execId = Guid.NewGuid();
        var res = BugReportAccuracyVerifier.Verify(new BugReportVerificationInput(
            "https://staging.example.com/form", Guid.NewGuid(), Guid.NewGuid(), "password",
            new[] { 1, 2 }, "Secret masked", "Token exposed",
            execId, execId, execId, execId, "Chrome", "Windows", DateTime.UtcNow, 150,
            ContainsUnredactedSecret: true, HasUnrelatedArtifacts: false,
            ReproductionExecuted: false, ReproductionPassed: true));

        res.Status.Should().Be(ReportAccuracyStatus.Incorrect);
        res.CanClaimReproduced.Should().BeFalse();
        res.FailedChecks.Should().Contain("Sensitive Data Redacted");
    }

    [Theory]
    [InlineData("", false, 400, true)]     // 0 chars on required min=3..20 -> Fail expected & actual -> check passes
    [InlineData("ab", false, 400, true)]   // 2 chars -> Fail expected & actual -> check passes
    [InlineData("abc", true, 200, true)]   // 3 chars -> Pass expected & actual -> check passes
    [InlineData("12345678901234567890", true, 200, true)]   // 20 chars -> Pass
    [InlineData("123456789012345678901", false, 400, true)] // 21 chars -> Fail
    public void FieldCalculationVerifier_EnforcesExactMinMaxBoundaries(
        string value, bool frontendAccepted, int httpCode, bool expectedOutcome)
    {
        var res = FieldCalculationVerifier.Verify(new FieldRuleExpectationInput(
            "username", "Text", true, 3, 20, null, null, null, value, frontendAccepted, httpCode, frontendAccepted));

        res.Passed.Should().Be(expectedOutcome);
    }

    [Fact]
    public void FieldCalculationVerifier_DistinguishesUnicodeCharLengthFromUtf8Bytes()
    {
        var res = FieldCalculationVerifier.Verify(new FieldRuleExpectationInput(
            "bio", "Text", false, 1, 5, null, null, null, "🚀", true, 200, true));

        res.CharLength.Should().Be(1);
        res.Utf8ByteLength.Should().Be(4);
        res.Passed.Should().BeTrue();
    }

    [Fact]
    public void StatisticsVerifier_ExcludesSkippedCancelledBlockedAndHandlesZeroDenominator()
    {
        var emptyStats = StatisticsAccuracyVerifier.Verify(
            new StatisticsSourceInput(0, 0, 0, 0, 0, 0, 5, 2, 1, 1, 0, 0, 0, 0),
            0, 0, 0, 0);

        emptyStats.AllMatch.Should().BeTrue();
        emptyStats.PassRatePct.Should().BeNull();
        emptyStats.ReproductionRatePct.Should().BeNull();

        var withTests = StatisticsAccuracyVerifier.Verify(
            new StatisticsSourceInput(10, 6, 4, 2, 8, 2, 10, 5, 3, 2, 3, 4, 1000, 10),
            10, 6, 4, 2);

        withTests.PassRatePct.Should().Be(80.00m); // 8 / (8 + 2) * 100, excluding skipped/cancelled/blocked/incomplete
        withTests.FailRatePct.Should().Be(20.00m);
        withTests.ReproductionRatePct.Should().Be(75.00m);
        withTests.AvgExecutionTimeMs.Should().Be(100.00m);
    }

    [Fact]
    public void DuplicateSignatureEngine_DoesNotMergeDistinctComponentsWithSameMessage()
    {
        var projectId = Guid.NewGuid();
        var sigEmail = DuplicateSignatureEngine.ComputeSignature(new DuplicateSignatureInput(projectId, "email", "ValidationBug", "Staging", "Invalid format"));
        var sigPhone = DuplicateSignatureEngine.ComputeSignature(new DuplicateSignatureInput(projectId, "phone", "ValidationBug", "Staging", "Invalid format"));
        var sigEmailAgain = DuplicateSignatureEngine.ComputeSignature(new DuplicateSignatureInput(projectId, "email", "ValidationBug", "Staging", "Invalid format"));

        sigEmail.Should().Be(sigEmailAgain);
        sigEmail.Should().NotBe(sigPhone);
    }
}
