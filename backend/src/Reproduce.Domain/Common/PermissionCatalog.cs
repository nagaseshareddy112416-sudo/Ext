using Reproduce.Domain.Enums;

namespace Reproduce.Domain.Common;

public static class PermissionCatalog
{
    public const string OrganizationView = "organization.view";
    public const string OrganizationCreate = "organization.create";
    public const string OrganizationUpdate = "organization.update";
    public const string OrganizationApprove = "organization.approve";
    public const string OrganizationReject = "organization.reject";
    public const string OrganizationSuspend = "organization.suspend";
    public const string OrganizationManage = "organization.manage";

    public const string ProjectView = "project.view";
    public const string ProjectCreate = "project.create";
    public const string ProjectUpdate = "project.update";
    public const string ProjectArchive = "project.archive";
    public const string ProjectDelete = "project.delete";
    public const string ProjectAssignMembers = "project.assign_members";

    public const string UserView = "user.view";
    public const string UserCreate = "user.create";
    public const string UserUpdate = "user.update";
    public const string UserDeactivate = "user.deactivate";
    public const string UserAssignRole = "user.assign_role";
    public const string UserAssignProject = "user.assign_project";

    public const string TestingExecute = "testing.execute";
    public const string TestingView = "testing.view";
    public const string TestingManage = "testing.manage";

    public const string BugCreate = "bug.create";
    public const string BugView = "bug.view";
    public const string BugUpdate = "bug.update";
    public const string BugReview = "bug.review";
    public const string BugAssign = "bug.assign";
    public const string BugResolve = "bug.resolve";
    public const string BugDelete = "bug.delete";

    public const string RecordingCreate = "recording.create";
    public const string RecordingView = "recording.view";
    public const string RecordingUpdate = "recording.update";
    public const string RecordingDelete = "recording.delete";

    public const string AnalyticsPlatform = "analytics.platform";
    public const string AnalyticsOrganization = "analytics.organization";
    public const string AnalyticsProject = "analytics.project";
    public const string AnalyticsPersonal = "analytics.personal";

    public const string SettingsPlatform = "settings.platform";
    public const string SettingsOrganization = "settings.organization";
    public const string SettingsProfile = "settings.profile";

    public const string TaskView = "task.view";
    public const string TaskAssign = "task.assign";
    public const string TaskUpdate = "task.update";

    public static readonly (string Key, string Category, string Description)[] All =
    [
        (OrganizationView, "organization", "View organization details"),
        (OrganizationCreate, "organization", "Create new organizations"),
        (OrganizationUpdate, "organization", "Update organization profile"),
        (OrganizationApprove, "organization", "Approve pending organization registrations"),
        (OrganizationReject, "organization", "Reject organization registrations"),
        (OrganizationSuspend, "organization", "Suspend or restore organizations"),
        (OrganizationManage, "organization", "Full platform-level organization management"),

        (ProjectView, "project", "View authorized projects"),
        (ProjectCreate, "project", "Create new projects within organization"),
        (ProjectUpdate, "project", "Edit project settings"),
        (ProjectArchive, "project", "Archive or unarchive projects"),
        (ProjectDelete, "project", "Delete projects"),
        (ProjectAssignMembers, "project", "Assign users to projects"),

        (UserView, "user", "View team and organization users"),
        (UserCreate, "user", "Add users to organization"),
        (UserUpdate, "user", "Update user profiles"),
        (UserDeactivate, "user", "Deactivate organization members"),
        (UserAssignRole, "user", "Change organization member roles"),
        (UserAssignProject, "user", "Assign users to projects"),

        (TestingExecute, "testing", "Run input/field tests"),
        (TestingView, "testing", "View test runs and results"),
        (TestingManage, "testing", "Manage test suites and configurations"),

        (BugCreate, "bug", "Submit bug reports"),
        (BugView, "bug", "View bug reports"),
        (BugUpdate, "bug", "Update bug report details"),
        (BugReview, "bug", "Review and verify submitted bug reports"),
        (BugAssign, "bug", "Assign bugs to testers or developers"),
        (BugResolve, "bug", "Change bug resolution/approval status"),
        (BugDelete, "bug", "Delete bug reports"),

        (RecordingCreate, "recording", "Create browser recordings"),
        (RecordingView, "recording", "View browser recordings"),
        (RecordingUpdate, "recording", "Update recordings"),
        (RecordingDelete, "recording", "Delete recordings"),

        (AnalyticsPlatform, "analytics", "View platform-wide analytics"),
        (AnalyticsOrganization, "analytics", "View organization-level analytics"),
        (AnalyticsProject, "analytics", "View project-level analytics"),
        (AnalyticsPersonal, "analytics", "View personal testing metrics"),

        (SettingsPlatform, "settings", "Manage platform-level settings"),
        (SettingsOrganization, "settings", "Manage organization settings"),
        (SettingsProfile, "settings", "Manage personal profile settings"),

        (TaskView, "task", "View testing tasks"),
        (TaskAssign, "task", "Assign testing tasks to team members"),
        (TaskUpdate, "task", "Update permitted task statuses")
    ];

    public static string MapRoleKey(OrganizationRole role, bool isSuperAdmin)
    {
        if (isSuperAdmin) return "super_admin";
        return role switch
        {
            OrganizationRole.Owner or OrganizationRole.Administrator => "org_admin",
            OrganizationRole.QaLead => "team_lead",
            _ => "tester"
        };
    }

    public static IReadOnlyList<string> GetPermissionsForRoleKey(string roleKey) => roleKey switch
    {
        "super_admin" => All.Select(x => x.Key).ToArray(),
        "org_admin" =>
        [
            OrganizationView, OrganizationUpdate,
            ProjectView, ProjectCreate, ProjectUpdate, ProjectArchive, ProjectDelete, ProjectAssignMembers,
            UserView, UserCreate, UserUpdate, UserDeactivate, UserAssignRole, UserAssignProject,
            TestingExecute, TestingView, TestingManage,
            BugCreate, BugView, BugUpdate, BugReview, BugAssign, BugResolve, BugDelete,
            RecordingCreate, RecordingView, RecordingUpdate, RecordingDelete,
            AnalyticsOrganization, AnalyticsProject, AnalyticsPersonal,
            SettingsOrganization, SettingsProfile,
            TaskView, TaskAssign, TaskUpdate
        ],
        "team_lead" =>
        [
            ProjectView, UserView,
            TestingExecute, TestingView, TestingManage,
            BugCreate, BugView, BugUpdate, BugReview, BugAssign, BugResolve,
            RecordingCreate, RecordingView,
            AnalyticsProject, AnalyticsPersonal,
            SettingsProfile,
            TaskView, TaskAssign, TaskUpdate
        ],
        _ =>
        [
            ProjectView,
            TestingExecute, TestingView,
            BugCreate, BugView, BugUpdate,
            RecordingCreate, RecordingView,
            AnalyticsPersonal,
            SettingsProfile,
            TaskView, TaskUpdate
        ]
    };
}
