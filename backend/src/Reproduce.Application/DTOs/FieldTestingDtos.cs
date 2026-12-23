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

public record RunAppFlowAuditRequest(
    Guid ProjectId,
    Guid EnvironmentId,
    string TargetUrl,
    bool ConfirmAuthorized = false,
    bool TestClicks = true,
    bool TestNavigation = true,
    bool TestResponsiveAndUi = true,
    bool TestDataSync = true,
    int MaxPages = 8,
    int MaxClicksPerPage = 15,
    PreLoginCredentials? PreLogin = null);

public record AppFlowClickCheckDto(
    string PageUrl,
    string ElementType,
    string ElementText,
    string Selector,
    string ActionPerformed,
    string Outcome,
    string Status,
    bool UrlChanged,
    bool DomChanged,
    int NetworkRequestsTriggered,
    int HttpErrorCount,
    long DurationMs);

public record AppFlowNavCheckDto(
    string SourceUrl,
    string TargetUrl,
    string LinkText,
    int HttpStatus,
    int RenderedTextLength,
    bool BackForwardWorks,
    string Status,
    string Details);

public record AppFlowResponsiveCheckDto(
    string PageUrl,
    string Viewport,
    int ScrollWidth,
    int InnerWidth,
    bool HasHorizontalOverflow,
    string Status);

public record AppFlowFormCheckDto(
    string PageUrl,
    string FormTrigger,
    int FieldsDetected,
    string EmptySubmitReaction,
    string ValidSubmitReaction,
    int HttpErrorCount,
    string Status,
    long DurationMs);

public record AppFlowSyncCheckDto(
    string ActionPerformed,
    string BeforeSnapshot,
    string AfterSnapshot,
    bool Synced,
    string Status,
    string Details);

public record AppFlowIssueDto(
    string Category,
    string Severity,
    string PageUrl,
    string Element,
    string ActionPerformed,
    string ExpectedResult,
    string ActualResult,
    IReadOnlyList<string> ReproductionSteps);

public record AppFlowAuditReportDto(
    string TargetUrl,
    DateTime AuditedAt,
    int PagesAudited,
    int ClicksTested,
    int WorkingActions,
    int DeadControls,
    int NavChecksPassed,
    int NavChecksFailed,
    int ResponsiveOverflowCount,
    int ApiErrorsCount,
    int ConsoleErrorsCount,
    int FormsTested,
    bool LogoutTested,
    IReadOnlyList<AppFlowIssueDto> Issues,
    IReadOnlyList<AppFlowClickCheckDto> ClickChecks,
    IReadOnlyList<AppFlowNavCheckDto> NavChecks,
    IReadOnlyList<AppFlowResponsiveCheckDto> ResponsiveChecks,
    IReadOnlyList<AppFlowFormCheckDto> FormChecks,
    IReadOnlyList<AppFlowSyncCheckDto> SyncChecks);

public record AppFlowAuditJobDto(
    Guid JobId,
    string Status,
    string? ProgressMessage,
    string? ErrorMessage,
    AppFlowAuditReportDto? Report);
