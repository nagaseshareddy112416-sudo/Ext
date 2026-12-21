using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Reproduce.Domain.Entities;

namespace Reproduce.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    DbSet<User> Users { get; }
    DbSet<UserPreference> UserPreferences { get; }
    DbSet<UserRefreshToken> UserRefreshTokens { get; }
    DbSet<Organization> Organizations { get; }
    DbSet<OrganizationMember> OrganizationMembers { get; }
    DbSet<Invitation> Invitations { get; }
    DbSet<Project> Projects { get; }
    DbSet<ProjectEnvironment> Environments { get; }
    DbSet<Team> Teams { get; }
    DbSet<TeamMember> TeamMembers { get; }
    DbSet<ProjectMember> ProjectMembers { get; }
    DbSet<BrowserSession> BrowserSessions { get; }
    DbSet<SessionStep> SessionSteps { get; }
    DbSet<SessionScreenshot> SessionScreenshots { get; }
    DbSet<SessionNetworkLog> SessionNetworkLogs { get; }
    DbSet<SessionConsoleLog> SessionConsoleLogs { get; }
    DbSet<BugReport> BugReports { get; }
    DbSet<BugAttachment> BugAttachments { get; }
    DbSet<BugComment> BugComments { get; }
    DbSet<BugHistory> BugHistory { get; }
    DbSet<BugAssignment> BugAssignments { get; }
    DbSet<ReplayRun> ReplayRuns { get; }
    DbSet<ReplayStep> ReplaySteps { get; }
    DbSet<TestSuite> TestSuites { get; }
    DbSet<TestCase> TestCases { get; }
    DbSet<TestRun> TestRuns { get; }
    DbSet<TestResult> TestResults { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<QaVerificationRun> QaVerificationRuns { get; }
    DbSet<QaVerificationResult> QaVerificationResults { get; }
    DbSet<Role> Roles { get; }
    DbSet<Permission> Permissions { get; }
    DbSet<RolePermission> RolePermissions { get; }
    DbSet<OrganizationRequest> OrganizationRequests { get; }
    DbSet<TestingTask> TestingTasks { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);
}
