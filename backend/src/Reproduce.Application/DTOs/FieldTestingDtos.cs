using Reproduce.Domain.Enums;

namespace Reproduce.Application.DTOs;

public enum FieldTestMode
{
    QuickScan = 1,
    FullFieldScan = 2,
    BoundaryTesting = 3,
    InputTypeCompatibility = 4,
    LengthTesting = 5,
    ValidationTesting = 6,
    StressTesting = 7
}

public record PreLoginCredentials(string? LoginUrl, string? Username, string? Password);

public record DiscoverFieldsRequest(
    Guid ProjectId,
    Guid EnvironmentId,
    string TargetUrl,
    PreLoginCredentials? PreLogin = null);

public record DiscoveredFieldDto(
    string FieldId,
    string Name,
    string Label,
    string Selector,
    string HtmlType,
    string SemanticType,
    string? Placeholder,
    bool IsRequired,
    int? MinLength,
    int? MaxLength,
    string? Min,
    string? Max,
    string? Step,
    string? Pattern,
    IReadOnlyList<string> Options,
    string? ValidationMessage,
    bool CurrentlyValid);

public record RunUniversalFieldTestRequest(
    Guid ProjectId,
    Guid EnvironmentId,
    string TargetUrl,
    FieldTestMode Mode,
    IReadOnlyList<string>? SelectedFieldSelectors,
    IReadOnlyList<int>? CustomLengths,
    bool RunCombinations = true,
    bool ConfirmAuthorized = false,
    bool ConfirmStressTest = false,
    PreLoginCredentials? PreLogin = null);

public record FieldTestCaseOutcomeDto(
    string FieldName,
    string DetectedType,
    string TestCaseName,
    string CategoryKey,
    string InputValuePreview,
    string ExpectedResult,
    string ActualResult,
    bool FrontendValid,
    string? FrontendValidationMessage,
    int? HttpStatusCode,
    string PersistenceStatus,
    string Classification,
    TestResultCategory Category,
    long ExecutionTimeMs,
    string? SuggestedDiagnosis);

public record FieldSummaryDto(
    string FieldName,
    string DetectedType,
    int TotalCases,
    int PassedCount,
    int FailedCount,
    int WarningCount,
    int? MinAcceptedLength,
    int? MaxAcceptedLength,
    IReadOnlyList<string> AcceptedValues,
    IReadOnlyList<string> RejectedValues,
    IReadOnlyList<string> DetectedValidationRules,
    long DurationMs,
    IReadOnlyList<FieldTestCaseOutcomeDto> Cases);
