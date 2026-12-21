namespace Reproduce.Domain.Enums;

public enum OrganizationRole
{
    Owner = 1,
    Administrator = 2,
    QaLead = 3,
    Tester = 4,
    Developer = 5,
    Viewer = 6
}

public enum EnvironmentType
{
    Development = 1,
    Staging = 2,
    Qa = 3,
    Uat = 4,
    Production = 5
}

public enum SessionStatus
{
    Recording = 1,
    Paused = 2,
    Completed = 3,
    Abandoned = 4
}

public enum StepActionType
{
    Navigate = 1,
    Click = 2,
    Input = 3,
    Select = 4,
    Submit = 5,
    KeyPress = 6,
    Scroll = 7,
    Wait = 8,
    Screenshot = 9,
    ManualNote = 10,
    AssertUrl = 11,
    AssertVisible = 12
}

public enum BugStatus
{
    New = 1,
    Assigned = 2,
    InProgress = 3,
    Reproduced = 4,
    Fixed = 5,
    ReadyForVerification = 6,
    Verified = 7,
    Closed = 8,
    Reopened = 9
}

public enum BugSeverity
{
    Critical = 1,
    High = 2,
    Medium = 3,
    Low = 4
}

public enum BugPriority
{
    Urgent = 1,
    High = 2,
    Normal = 3,
    Low = 4
}

public enum ReplayStatus
{
    Queued = 1,
    Running = 2,
    Reproduced = 3,
    NotReproduced = 4,
    Failed = 5,
    Cancelled = 6
}

public enum ReplayStepStatus
{
    Pending = 1,
    Passed = 2,
    Failed = 3,
    Skipped = 4,
    ElementNotFound = 5
}

public enum TestRunStatus
{
    Queued = 1,
    Running = 2,
    Completed = 3,
    Stopped = 4,
    Failed = 5
}

public enum TestResultCategory
{
    Passed = 1,
    Failed = 2,
    Warning = 3,
    SecurityConcern = 4,
    ValidationIssue = 5
}

public enum NotificationType
{
    BugSubmitted = 1,
    BugAssigned = 2,
    BugStatusChanged = 3,
    CommentAdded = 4,
    UserMentioned = 5,
    ReplayCompleted = 6,
    TestSuiteCompleted = 7,
    BugVerified = 8,
    BugReopened = 9,
    OrganizationRegistration = 10
}

public enum OrganizationStatus
{
    PendingApproval = 1,
    Active = 2,
    Suspended = 3,
    Rejected = 4,
    UnderReview = 5
}

public enum TestingTaskStatus
{
    Pending = 1,
    InProgress = 2,
    UnderReview = 3,
    Completed = 4
}

public enum InvitationStatus
{
    Pending = 1,
    Accepted = 2,
    Expired = 3,
    Revoked = 4
}
