CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

START TRANSACTION;


DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE audit_logs (
        "Id" uuid NOT NULL,
        "UserId" uuid,
        "Action" text NOT NULL,
        "EntityType" text NOT NULL,
        "EntityId" uuid,
        "IpAddress" text,
        "UserAgent" text,
        "DetailsJson" text,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "OrganizationId" uuid NOT NULL,
        CONSTRAINT "PK_audit_logs" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE organizations (
        "Id" uuid NOT NULL,
        "Name" character varying(200) NOT NULL,
        "Slug" character varying(100) NOT NULL,
        "Description" text,
        "LogoUrl" text,
        "PlanTier" text NOT NULL,
        "MaxProjects" integer NOT NULL,
        "MaxMembers" integer NOT NULL,
        "IsDeleted" boolean NOT NULL,
        "DeletedAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_organizations" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE users (
        "Id" uuid NOT NULL,
        "Email" character varying(256) NOT NULL,
        "PasswordHash" text NOT NULL,
        "FullName" character varying(200) NOT NULL,
        "AvatarUrl" text,
        "JobTitle" text,
        "EmailVerified" boolean NOT NULL,
        "EmailVerificationToken" text,
        "EmailVerificationExpiresAt" timestamp with time zone,
        "PasswordResetToken" text,
        "PasswordResetExpiresAt" timestamp with time zone,
        "IsActive" boolean NOT NULL,
        "LastLoginAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_users" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE projects (
        "Id" uuid NOT NULL,
        "Name" character varying(200) NOT NULL,
        "Key" character varying(20) NOT NULL,
        "Description" text,
        "BaseUrl" text NOT NULL,
        "RepositoryUrl" text,
        "AllowedDomainsJson" text,
        "RedactionRulesJson" text,
        "NextBugSequence" integer NOT NULL,
        "IsDeleted" boolean NOT NULL,
        "DeletedAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "OrganizationId" uuid NOT NULL,
        CONSTRAINT "PK_projects" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_projects_organizations_OrganizationId" FOREIGN KEY ("OrganizationId") REFERENCES organizations ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE invitations (
        "Id" uuid NOT NULL,
        "Email" text NOT NULL,
        "Role" integer NOT NULL,
        "Token" text NOT NULL,
        "Status" integer NOT NULL,
        "InvitedByUserId" uuid NOT NULL,
        "ExpiresAt" timestamp with time zone NOT NULL,
        "AcceptedAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "OrganizationId" uuid NOT NULL,
        CONSTRAINT "PK_invitations" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_invitations_organizations_OrganizationId" FOREIGN KEY ("OrganizationId") REFERENCES organizations ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_invitations_users_InvitedByUserId" FOREIGN KEY ("InvitedByUserId") REFERENCES users ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE notifications (
        "Id" uuid NOT NULL,
        "RecipientUserId" uuid NOT NULL,
        "ActorUserId" uuid,
        "Type" integer NOT NULL,
        "Title" text NOT NULL,
        "Message" text NOT NULL,
        "EntityType" text,
        "EntityId" uuid,
        "ActionUrl" text,
        "IsRead" boolean NOT NULL,
        "ReadAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "OrganizationId" uuid NOT NULL,
        CONSTRAINT "PK_notifications" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_notifications_users_ActorUserId" FOREIGN KEY ("ActorUserId") REFERENCES users ("Id") ON DELETE SET NULL,
        CONSTRAINT "FK_notifications_users_RecipientUserId" FOREIGN KEY ("RecipientUserId") REFERENCES users ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE organization_members (
        "Id" uuid NOT NULL,
        "UserId" uuid NOT NULL,
        "Role" integer NOT NULL,
        "IsActive" boolean NOT NULL,
        "JoinedAt" timestamp with time zone NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "OrganizationId" uuid NOT NULL,
        CONSTRAINT "PK_organization_members" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_organization_members_organizations_OrganizationId" FOREIGN KEY ("OrganizationId") REFERENCES organizations ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_organization_members_users_UserId" FOREIGN KEY ("UserId") REFERENCES users ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE user_preferences (
        "Id" uuid NOT NULL,
        "UserId" uuid NOT NULL,
        "Theme" text NOT NULL,
        "DefaultOrganizationId" uuid,
        "DefaultProjectId" uuid,
        "EmailNotificationsEnabled" boolean NOT NULL,
        "InAppNotificationsEnabled" boolean NOT NULL,
        "Timezone" text NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_user_preferences" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_user_preferences_users_UserId" FOREIGN KEY ("UserId") REFERENCES users ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE user_refresh_tokens (
        "Id" uuid NOT NULL,
        "UserId" uuid NOT NULL,
        "TokenHash" text NOT NULL,
        "DeviceInfo" text,
        "IpAddress" text,
        "ExpiresAt" timestamp with time zone NOT NULL,
        "RevokedAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_user_refresh_tokens" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_user_refresh_tokens_users_UserId" FOREIGN KEY ("UserId") REFERENCES users ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE environments (
        "Id" uuid NOT NULL,
        "ProjectId" uuid NOT NULL,
        "Name" text NOT NULL,
        "Type" integer NOT NULL,
        "BaseUrl" text NOT NULL,
        "BuildVersion" text,
        "AllowReplay" boolean NOT NULL,
        "AllowBreakerTesting" boolean NOT NULL,
        "IsDefault" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "OrganizationId" uuid NOT NULL,
        CONSTRAINT "PK_environments" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_environments_projects_ProjectId" FOREIGN KEY ("ProjectId") REFERENCES projects ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE teams (
        "Id" uuid NOT NULL,
        "ProjectId" uuid,
        "Name" text NOT NULL,
        "Description" text,
        "IsDeleted" boolean NOT NULL,
        "DeletedAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "OrganizationId" uuid NOT NULL,
        CONSTRAINT "PK_teams" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_teams_organizations_OrganizationId" FOREIGN KEY ("OrganizationId") REFERENCES organizations ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_teams_projects_ProjectId" FOREIGN KEY ("ProjectId") REFERENCES projects ("Id") ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE test_suites (
        "Id" uuid NOT NULL,
        "ProjectId" uuid NOT NULL,
        "Name" text NOT NULL,
        "Description" text,
        "TargetFormUrl" text NOT NULL,
        "FormSelector" text,
        "SubmitSelector" text,
        "CreatedByUserId" uuid NOT NULL,
        "IsDeleted" boolean NOT NULL,
        "DeletedAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "OrganizationId" uuid NOT NULL,
        CONSTRAINT "PK_test_suites" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_test_suites_projects_ProjectId" FOREIGN KEY ("ProjectId") REFERENCES projects ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_test_suites_users_CreatedByUserId" FOREIGN KEY ("CreatedByUserId") REFERENCES users ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE browser_sessions (
        "Id" uuid NOT NULL,
        "ProjectId" uuid NOT NULL,
        "EnvironmentId" uuid,
        "UserId" uuid NOT NULL,
        "Title" text NOT NULL,
        "ApplicationUrl" text NOT NULL,
        "BrowserName" text NOT NULL,
        "BrowserVersion" text NOT NULL,
        "OperatingSystem" text NOT NULL,
        "ViewportWidth" integer NOT NULL,
        "ViewportHeight" integer NOT NULL,
        "BuildVersion" text,
        "TestIdentity" text,
        "Status" integer NOT NULL,
        "StartedAt" timestamp with time zone NOT NULL,
        "EndedAt" timestamp with time zone,
        "DurationMs" bigint NOT NULL,
        "StepCount" integer NOT NULL,
        "NetworkRequestCount" integer NOT NULL,
        "ErrorCount" integer NOT NULL,
        "IsDeleted" boolean NOT NULL,
        "DeletedAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "OrganizationId" uuid NOT NULL,
        CONSTRAINT "PK_browser_sessions" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_browser_sessions_environments_EnvironmentId" FOREIGN KEY ("EnvironmentId") REFERENCES environments ("Id") ON DELETE SET NULL,
        CONSTRAINT "FK_browser_sessions_projects_ProjectId" FOREIGN KEY ("ProjectId") REFERENCES projects ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_browser_sessions_users_UserId" FOREIGN KEY ("UserId") REFERENCES users ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE team_members (
        "Id" uuid NOT NULL,
        "TeamId" uuid NOT NULL,
        "UserId" uuid NOT NULL,
        "TeamRole" text NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "OrganizationId" uuid NOT NULL,
        CONSTRAINT "PK_team_members" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_team_members_teams_TeamId" FOREIGN KEY ("TeamId") REFERENCES teams ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_team_members_users_UserId" FOREIGN KEY ("UserId") REFERENCES users ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE test_cases (
        "Id" uuid NOT NULL,
        "TestSuiteId" uuid NOT NULL,
        "Name" text NOT NULL,
        "CategoryKey" text NOT NULL,
        "TargetFieldName" text NOT NULL,
        "TargetFieldSelector" text NOT NULL,
        "InputValue" text NOT NULL,
        "ExpectedBehavior" text NOT NULL,
        "DefaultSeverity" integer NOT NULL,
        "IsEnabled" boolean NOT NULL,
        "SortOrder" integer NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "OrganizationId" uuid NOT NULL,
        CONSTRAINT "PK_test_cases" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_test_cases_test_suites_TestSuiteId" FOREIGN KEY ("TestSuiteId") REFERENCES test_suites ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE test_runs (
        "Id" uuid NOT NULL,
        "ProjectId" uuid NOT NULL,
        "TestSuiteId" uuid,
        "EnvironmentId" uuid NOT NULL,
        "TriggeredByUserId" uuid NOT NULL,
        "TargetUrl" text NOT NULL,
        "Status" integer NOT NULL,
        "TotalCases" integer NOT NULL,
        "PassedCount" integer NOT NULL,
        "FailedCount" integer NOT NULL,
        "WarningCount" integer NOT NULL,
        "SecurityConcernCount" integer NOT NULL,
        "ValidationIssueCount" integer NOT NULL,
        "StartedAt" timestamp with time zone,
        "CompletedAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "OrganizationId" uuid NOT NULL,
        CONSTRAINT "PK_test_runs" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_test_runs_environments_EnvironmentId" FOREIGN KEY ("EnvironmentId") REFERENCES environments ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_test_runs_projects_ProjectId" FOREIGN KEY ("ProjectId") REFERENCES projects ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_test_runs_test_suites_TestSuiteId" FOREIGN KEY ("TestSuiteId") REFERENCES test_suites ("Id") ON DELETE SET NULL,
        CONSTRAINT "FK_test_runs_users_TriggeredByUserId" FOREIGN KEY ("TriggeredByUserId") REFERENCES users ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE bug_reports (
        "Id" uuid NOT NULL,
        "ProjectId" uuid NOT NULL,
        "EnvironmentId" uuid,
        "SessionId" uuid,
        "ReporterId" uuid NOT NULL,
        "AssigneeId" uuid,
        "DuplicateOfBugId" uuid,
        "BugKey" text NOT NULL,
        "Title" text NOT NULL,
        "Description" text NOT NULL,
        "Status" integer NOT NULL,
        "Severity" integer NOT NULL,
        "Priority" integer NOT NULL,
        "IsDraft" boolean NOT NULL,
        "ApplicationUrl" text NOT NULL,
        "BrowserName" text,
        "BrowserVersion" text,
        "OperatingSystem" text,
        "BuildVersion" text,
        "TestIdentity" text,
        "ExpectedResult" text,
        "ActualResult" text,
        "StepsToReproduceMarkdown" text,
        "DeveloperNotes" text,
        "TesterNotes" text,
        "LabelsJson" text,
        "RelatedBugIdsJson" text,
        "TechnicalSummaryJson" text,
        "SubmittedAt" timestamp with time zone,
        "ReproducedAt" timestamp with time zone,
        "FixedAt" timestamp with time zone,
        "VerifiedAt" timestamp with time zone,
        "ClosedAt" timestamp with time zone,
        "ReopenCount" integer NOT NULL,
        "IsDeleted" boolean NOT NULL,
        "DeletedAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "OrganizationId" uuid NOT NULL,
        CONSTRAINT "PK_bug_reports" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_bug_reports_browser_sessions_SessionId" FOREIGN KEY ("SessionId") REFERENCES browser_sessions ("Id") ON DELETE SET NULL,
        CONSTRAINT "FK_bug_reports_bug_reports_DuplicateOfBugId" FOREIGN KEY ("DuplicateOfBugId") REFERENCES bug_reports ("Id") ON DELETE SET NULL,
        CONSTRAINT "FK_bug_reports_environments_EnvironmentId" FOREIGN KEY ("EnvironmentId") REFERENCES environments ("Id") ON DELETE SET NULL,
        CONSTRAINT "FK_bug_reports_projects_ProjectId" FOREIGN KEY ("ProjectId") REFERENCES projects ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_bug_reports_users_AssigneeId" FOREIGN KEY ("AssigneeId") REFERENCES users ("Id") ON DELETE SET NULL,
        CONSTRAINT "FK_bug_reports_users_ReporterId" FOREIGN KEY ("ReporterId") REFERENCES users ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE session_console_logs (
        "Id" uuid NOT NULL,
        "SessionId" uuid NOT NULL,
        "Level" text NOT NULL,
        "Message" text NOT NULL,
        "StackTrace" text,
        "SourceUrl" text,
        "LineNumber" integer,
        "ColumnNumber" integer,
        "Timestamp" timestamp with time zone NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "OrganizationId" uuid NOT NULL,
        CONSTRAINT "PK_session_console_logs" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_session_console_logs_browser_sessions_SessionId" FOREIGN KEY ("SessionId") REFERENCES browser_sessions ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE session_network_logs (
        "Id" uuid NOT NULL,
        "SessionId" uuid NOT NULL,
        "Method" text NOT NULL,
        "Url" text NOT NULL,
        "StatusCode" integer,
        "IsFailure" boolean NOT NULL,
        "FailureReason" text,
        "DurationMs" bigint NOT NULL,
        "RequestHeadersJson" text,
        "ResponseHeadersJson" text,
        "RequestBodySnippet" text,
        "ResponseBodySnippet" text,
        "ResponseBodyUnavailable" boolean NOT NULL,
        "Timestamp" timestamp with time zone NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "OrganizationId" uuid NOT NULL,
        CONSTRAINT "PK_session_network_logs" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_session_network_logs_browser_sessions_SessionId" FOREIGN KEY ("SessionId") REFERENCES browser_sessions ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE session_screenshots (
        "Id" uuid NOT NULL,
        "SessionId" uuid NOT NULL,
        "StepId" uuid,
        "StoragePath" text NOT NULL,
        "ContentType" text NOT NULL,
        "FileSizeBytes" bigint NOT NULL,
        "Caption" text,
        "Width" integer NOT NULL,
        "Height" integer NOT NULL,
        "CapturedAt" timestamp with time zone NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "OrganizationId" uuid NOT NULL,
        CONSTRAINT "PK_session_screenshots" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_session_screenshots_browser_sessions_SessionId" FOREIGN KEY ("SessionId") REFERENCES browser_sessions ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE session_steps (
        "Id" uuid NOT NULL,
        "SessionId" uuid NOT NULL,
        "StepOrder" integer NOT NULL,
        "ActionType" integer NOT NULL,
        "Description" text NOT NULL,
        "PageUrl" text,
        "TargetSelector" text,
        "DataTestId" text,
        "AccessibleLabel" text,
        "FallbackSelectorsJson" text,
        "ElementTag" text,
        "InputValue" text,
        "IsRedacted" boolean NOT NULL,
        "MetadataJson" text,
        "RecordedAt" timestamp with time zone NOT NULL,
        "ElapsedMs" bigint NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "OrganizationId" uuid NOT NULL,
        CONSTRAINT "PK_session_steps" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_session_steps_browser_sessions_SessionId" FOREIGN KEY ("SessionId") REFERENCES browser_sessions ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE test_results (
        "Id" uuid NOT NULL,
        "TestRunId" uuid NOT NULL,
        "TestCaseId" uuid,
        "TestCaseName" text NOT NULL,
        "CategoryKey" text NOT NULL,
        "FieldName" text NOT NULL,
        "InputValuePreview" text NOT NULL,
        "ExpectedResult" text NOT NULL,
        "ActualResult" text NOT NULL,
        "HttpStatusCode" integer,
        "ExecutionTimeMs" bigint NOT NULL,
        "ErrorDetails" text,
        "Category" integer NOT NULL,
        "Severity" integer NOT NULL,
        "SuggestedDiagnosis" text,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "OrganizationId" uuid NOT NULL,
        CONSTRAINT "PK_test_results" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_test_results_test_runs_TestRunId" FOREIGN KEY ("TestRunId") REFERENCES test_runs ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE bug_assignments (
        "Id" uuid NOT NULL,
        "BugReportId" uuid NOT NULL,
        "AssignedToUserId" uuid NOT NULL,
        "AssignedByUserId" uuid NOT NULL,
        "AssignedAt" timestamp with time zone NOT NULL,
        "UnassignedAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "OrganizationId" uuid NOT NULL,
        CONSTRAINT "PK_bug_assignments" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_bug_assignments_bug_reports_BugReportId" FOREIGN KEY ("BugReportId") REFERENCES bug_reports ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_bug_assignments_users_AssignedByUserId" FOREIGN KEY ("AssignedByUserId") REFERENCES users ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_bug_assignments_users_AssignedToUserId" FOREIGN KEY ("AssignedToUserId") REFERENCES users ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE bug_attachments (
        "Id" uuid NOT NULL,
        "BugReportId" uuid NOT NULL,
        "UploadedByUserId" uuid NOT NULL,
        "FileName" text NOT NULL,
        "ContentType" text NOT NULL,
        "FileSizeBytes" bigint NOT NULL,
        "StoragePath" text NOT NULL,
        "IsScreenshot" boolean NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "OrganizationId" uuid NOT NULL,
        CONSTRAINT "PK_bug_attachments" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_bug_attachments_bug_reports_BugReportId" FOREIGN KEY ("BugReportId") REFERENCES bug_reports ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_bug_attachments_users_UploadedByUserId" FOREIGN KEY ("UploadedByUserId") REFERENCES users ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE bug_comments (
        "Id" uuid NOT NULL,
        "BugReportId" uuid NOT NULL,
        "AuthorId" uuid NOT NULL,
        "Content" text NOT NULL,
        "MentionedUserIdsJson" text,
        "IsDeleted" boolean NOT NULL,
        "DeletedAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "OrganizationId" uuid NOT NULL,
        CONSTRAINT "PK_bug_comments" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_bug_comments_bug_reports_BugReportId" FOREIGN KEY ("BugReportId") REFERENCES bug_reports ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_bug_comments_users_AuthorId" FOREIGN KEY ("AuthorId") REFERENCES users ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE bug_history (
        "Id" uuid NOT NULL,
        "BugReportId" uuid NOT NULL,
        "ActorUserId" uuid NOT NULL,
        "Action" text NOT NULL,
        "FieldName" text,
        "OldValue" text,
        "NewValue" text,
        "Notes" text,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "OrganizationId" uuid NOT NULL,
        CONSTRAINT "PK_bug_history" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_bug_history_bug_reports_BugReportId" FOREIGN KEY ("BugReportId") REFERENCES bug_reports ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_bug_history_users_ActorUserId" FOREIGN KEY ("ActorUserId") REFERENCES users ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE replay_runs (
        "Id" uuid NOT NULL,
        "BugReportId" uuid NOT NULL,
        "SessionId" uuid,
        "EnvironmentId" uuid NOT NULL,
        "TriggeredByUserId" uuid NOT NULL,
        "Status" integer NOT NULL,
        "TargetBaseUrl" text NOT NULL,
        "PlaybackSpeed" double precision NOT NULL,
        "ReproducedIssue" boolean NOT NULL,
        "TotalSteps" integer NOT NULL,
        "PassedSteps" integer NOT NULL,
        "FailedStepOrder" integer NOT NULL,
        "FailureDiagnosis" text,
        "ErrorMessage" text,
        "StartedAt" timestamp with time zone,
        "CompletedAt" timestamp with time zone,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "OrganizationId" uuid NOT NULL,
        CONSTRAINT "PK_replay_runs" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_replay_runs_bug_reports_BugReportId" FOREIGN KEY ("BugReportId") REFERENCES bug_reports ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_replay_runs_environments_EnvironmentId" FOREIGN KEY ("EnvironmentId") REFERENCES environments ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_replay_runs_users_TriggeredByUserId" FOREIGN KEY ("TriggeredByUserId") REFERENCES users ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE TABLE replay_steps (
        "Id" uuid NOT NULL,
        "ReplayRunId" uuid NOT NULL,
        "OriginalStepId" uuid,
        "StepOrder" integer NOT NULL,
        "ActionType" integer NOT NULL,
        "Description" text NOT NULL,
        "Status" integer NOT NULL,
        "SelectorUsed" text,
        "ScreenshotStoragePath" text,
        "ConsoleErrorsJson" text,
        "NetworkErrorsJson" text,
        "ErrorDetails" text,
        "DurationMs" bigint NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "UpdatedAt" timestamp with time zone NOT NULL,
        "OrganizationId" uuid NOT NULL,
        CONSTRAINT "PK_replay_steps" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_replay_steps_replay_runs_ReplayRunId" FOREIGN KEY ("ReplayRunId") REFERENCES replay_runs ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_audit_logs_OrganizationId_CreatedAt" ON audit_logs ("OrganizationId", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_audit_logs_OrganizationId_EntityType_EntityId" ON audit_logs ("OrganizationId", "EntityType", "EntityId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_browser_sessions_EnvironmentId" ON browser_sessions ("EnvironmentId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_browser_sessions_OrganizationId_ProjectId_StartedAt" ON browser_sessions ("OrganizationId", "ProjectId", "StartedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_browser_sessions_OrganizationId_UserId" ON browser_sessions ("OrganizationId", "UserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_browser_sessions_ProjectId" ON browser_sessions ("ProjectId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_browser_sessions_UserId" ON browser_sessions ("UserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_bug_assignments_AssignedByUserId" ON bug_assignments ("AssignedByUserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_bug_assignments_AssignedToUserId" ON bug_assignments ("AssignedToUserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_bug_assignments_BugReportId_AssignedAt" ON bug_assignments ("BugReportId", "AssignedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_bug_attachments_BugReportId" ON bug_attachments ("BugReportId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_bug_attachments_UploadedByUserId" ON bug_attachments ("UploadedByUserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_bug_comments_AuthorId" ON bug_comments ("AuthorId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_bug_comments_BugReportId_CreatedAt" ON bug_comments ("BugReportId", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_bug_history_ActorUserId" ON bug_history ("ActorUserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_bug_history_BugReportId_CreatedAt" ON bug_history ("BugReportId", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_bug_reports_AssigneeId" ON bug_reports ("AssigneeId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_bug_reports_DuplicateOfBugId" ON bug_reports ("DuplicateOfBugId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_bug_reports_EnvironmentId" ON bug_reports ("EnvironmentId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_bug_reports_OrganizationId_AssigneeId" ON bug_reports ("OrganizationId", "AssigneeId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_bug_reports_OrganizationId_BugKey" ON bug_reports ("OrganizationId", "BugKey");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_bug_reports_OrganizationId_ProjectId_Status_Severity" ON bug_reports ("OrganizationId", "ProjectId", "Status", "Severity");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_bug_reports_OrganizationId_ReporterId" ON bug_reports ("OrganizationId", "ReporterId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_bug_reports_ProjectId" ON bug_reports ("ProjectId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_bug_reports_ReporterId" ON bug_reports ("ReporterId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_bug_reports_SessionId" ON bug_reports ("SessionId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_environments_ProjectId_Name" ON environments ("ProjectId", "Name");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_invitations_InvitedByUserId" ON invitations ("InvitedByUserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_invitations_OrganizationId_Email" ON invitations ("OrganizationId", "Email");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_invitations_Token" ON invitations ("Token");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_notifications_ActorUserId" ON notifications ("ActorUserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_notifications_OrganizationId_RecipientUserId_IsRead_Created~" ON notifications ("OrganizationId", "RecipientUserId", "IsRead", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_notifications_RecipientUserId" ON notifications ("RecipientUserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_organization_members_OrganizationId_UserId" ON organization_members ("OrganizationId", "UserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_organization_members_UserId" ON organization_members ("UserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_organizations_Slug" ON organizations ("Slug");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_projects_OrganizationId_Key" ON projects ("OrganizationId", "Key");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_replay_runs_BugReportId" ON replay_runs ("BugReportId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_replay_runs_EnvironmentId" ON replay_runs ("EnvironmentId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_replay_runs_OrganizationId_BugReportId_CreatedAt" ON replay_runs ("OrganizationId", "BugReportId", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_replay_runs_TriggeredByUserId" ON replay_runs ("TriggeredByUserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_replay_steps_ReplayRunId_StepOrder" ON replay_steps ("ReplayRunId", "StepOrder");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_session_console_logs_SessionId_Timestamp" ON session_console_logs ("SessionId", "Timestamp");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_session_network_logs_SessionId_IsFailure" ON session_network_logs ("SessionId", "IsFailure");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_session_network_logs_SessionId_Timestamp" ON session_network_logs ("SessionId", "Timestamp");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_session_screenshots_SessionId_CapturedAt" ON session_screenshots ("SessionId", "CapturedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_session_steps_SessionId_StepOrder" ON session_steps ("SessionId", "StepOrder");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_team_members_TeamId_UserId" ON team_members ("TeamId", "UserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_team_members_UserId" ON team_members ("UserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_teams_OrganizationId_Name" ON teams ("OrganizationId", "Name");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_teams_ProjectId" ON teams ("ProjectId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_test_cases_TestSuiteId_SortOrder" ON test_cases ("TestSuiteId", "SortOrder");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_test_results_TestRunId_Category" ON test_results ("TestRunId", "Category");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_test_runs_EnvironmentId" ON test_runs ("EnvironmentId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_test_runs_OrganizationId_ProjectId_CreatedAt" ON test_runs ("OrganizationId", "ProjectId", "CreatedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_test_runs_ProjectId" ON test_runs ("ProjectId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_test_runs_TestSuiteId" ON test_runs ("TestSuiteId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_test_runs_TriggeredByUserId" ON test_runs ("TriggeredByUserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_test_suites_CreatedByUserId" ON test_suites ("CreatedByUserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_test_suites_OrganizationId_ProjectId" ON test_suites ("OrganizationId", "ProjectId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_test_suites_ProjectId" ON test_suites ("ProjectId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_user_preferences_UserId" ON user_preferences ("UserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_user_refresh_tokens_TokenHash" ON user_refresh_tokens ("TokenHash");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE INDEX "IX_user_refresh_tokens_UserId_ExpiresAt" ON user_refresh_tokens ("UserId", "ExpiresAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    CREATE UNIQUE INDEX "IX_users_Email" ON users ("Email");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261127043637_InitialCreate') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261127043637_InitialCreate', '8.0.11');
    END IF;
END $EF$;
COMMIT;

