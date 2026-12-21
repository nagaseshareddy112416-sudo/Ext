using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Domain.Common;
using Reproduce.Domain.Entities;

namespace Reproduce.Infrastructure.Persistence;

public class ReproduceDbContext : DbContext, IApplicationDbContext
{
    public ReproduceDbContext(DbContextOptions<ReproduceDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<UserPreference> UserPreferences => Set<UserPreference>();
    public DbSet<UserRefreshToken> UserRefreshTokens => Set<UserRefreshToken>();
    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<OrganizationMember> OrganizationMembers => Set<OrganizationMember>();
    public DbSet<Invitation> Invitations => Set<Invitation>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectEnvironment> Environments => Set<ProjectEnvironment>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
    public DbSet<ProjectMember> ProjectMembers => Set<ProjectMember>();
    public DbSet<BrowserSession> BrowserSessions => Set<BrowserSession>();
    public DbSet<SessionStep> SessionSteps => Set<SessionStep>();
    public DbSet<SessionScreenshot> SessionScreenshots => Set<SessionScreenshot>();
    public DbSet<SessionNetworkLog> SessionNetworkLogs => Set<SessionNetworkLog>();
    public DbSet<SessionConsoleLog> SessionConsoleLogs => Set<SessionConsoleLog>();
    public DbSet<BugReport> BugReports => Set<BugReport>();
    public DbSet<BugAttachment> BugAttachments => Set<BugAttachment>();
    public DbSet<BugComment> BugComments => Set<BugComment>();
    public DbSet<BugHistory> BugHistory => Set<BugHistory>();
    public DbSet<BugAssignment> BugAssignments => Set<BugAssignment>();
    public DbSet<ReplayRun> ReplayRuns => Set<ReplayRun>();
    public DbSet<ReplayStep> ReplaySteps => Set<ReplayStep>();
    public DbSet<TestSuite> TestSuites => Set<TestSuite>();
    public DbSet<TestCase> TestCases => Set<TestCase>();
    public DbSet<TestRun> TestRuns => Set<TestRun>();
    public DbSet<TestResult> TestResults => Set<TestResult>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<QaVerificationRun> QaVerificationRuns => Set<QaVerificationRun>();
    public DbSet<QaVerificationResult> QaVerificationResults => Set<QaVerificationResult>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<OrganizationRequest> OrganizationRequests => Set<OrganizationRequest>();
    public DbSet<TestingTask> TestingTasks => Set<TestingTask>();

    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
        => Database.BeginTransactionAsync(cancellationToken);

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                if (entry.Entity.Id == Guid.Empty) entry.Entity.Id = Guid.NewGuid();
                entry.Entity.CreatedAt = now;
                entry.Entity.UpdatedAt = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
            }
        }
        return base.SaveChangesAsync(cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Table names (snake_case for PostgreSQL/Supabase)
        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("users");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.Email).HasMaxLength(256).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(200).IsRequired();
            e.HasOne(x => x.Preference).WithOne(p => p.User).HasForeignKey<UserPreference>(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserPreference>(e =>
        {
            e.ToTable("user_preferences");
            e.HasIndex(x => x.UserId).IsUnique();
        });

        modelBuilder.Entity<UserRefreshToken>(e =>
        {
            e.ToTable("user_refresh_tokens");
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => new { x.UserId, x.ExpiresAt });
            e.HasOne(x => x.User).WithMany(u => u.RefreshTokens).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Organization>(e =>
        {
            e.ToTable("organizations");
            e.HasIndex(x => x.Slug).IsUnique();
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Slug).HasMaxLength(100).IsRequired();
            e.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<OrganizationMember>(e =>
        {
            e.ToTable("organization_members");
            e.HasIndex(x => new { x.OrganizationId, x.UserId }).IsUnique();
            e.HasOne(x => x.Organization).WithMany(o => o.Members).HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.User).WithMany(u => u.Memberships).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Invitation>(e =>
        {
            e.ToTable("invitations");
            e.HasIndex(x => x.Token).IsUnique();
            e.HasIndex(x => new { x.OrganizationId, x.Email });
            e.HasOne(x => x.Organization).WithMany(o => o.Invitations).HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.InvitedByUser).WithMany().HasForeignKey(x => x.InvitedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Project>(e =>
        {
            e.ToTable("projects");
            e.HasIndex(x => new { x.OrganizationId, x.Key }).IsUnique();
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Key).HasMaxLength(20).IsRequired();
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasOne(x => x.Organization).WithMany(o => o.Projects).HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ProjectEnvironment>(e =>
        {
            e.ToTable("environments");
            e.HasIndex(x => new { x.ProjectId, x.Name }).IsUnique();
            e.HasOne(x => x.Project).WithMany(p => p.Environments).HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Team>(e =>
        {
            e.ToTable("teams");
            e.HasIndex(x => new { x.OrganizationId, x.Name });
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasOne(x => x.Organization).WithMany(o => o.Teams).HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Project).WithMany(p => p.Teams).HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<TeamMember>(e =>
        {
            e.ToTable("team_members");
            e.HasIndex(x => new { x.TeamId, x.UserId }).IsUnique();
            e.HasOne(x => x.Team).WithMany(t => t.Members).HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ProjectMember>(e =>
        {
            e.ToTable("project_members");
            e.HasIndex(x => new { x.ProjectId, x.UserId }).IsUnique();
            e.HasOne(x => x.Project).WithMany(p => p.ProjectMembers).HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<BrowserSession>(e =>
        {
            e.ToTable("browser_sessions");
            e.HasIndex(x => new { x.OrganizationId, x.ProjectId, x.StartedAt });
            e.HasIndex(x => new { x.OrganizationId, x.UserId });
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasOne(x => x.Project).WithMany(p => p.Sessions).HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Environment).WithMany().HasForeignKey(x => x.EnvironmentId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SessionStep>(e =>
        {
            e.ToTable("session_steps");
            e.HasIndex(x => new { x.SessionId, x.StepOrder });
            e.HasOne(x => x.Session).WithMany(s => s.Steps).HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SessionScreenshot>(e =>
        {
            e.ToTable("session_screenshots");
            e.HasIndex(x => new { x.SessionId, x.CapturedAt });
            e.HasOne(x => x.Session).WithMany(s => s.Screenshots).HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SessionNetworkLog>(e =>
        {
            e.ToTable("session_network_logs");
            e.HasIndex(x => new { x.SessionId, x.Timestamp });
            e.HasIndex(x => new { x.SessionId, x.IsFailure });
            e.HasOne(x => x.Session).WithMany(s => s.NetworkLogs).HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SessionConsoleLog>(e =>
        {
            e.ToTable("session_console_logs");
            e.HasIndex(x => new { x.SessionId, x.Timestamp });
            e.HasOne(x => x.Session).WithMany(s => s.ConsoleLogs).HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<BugReport>(e =>
        {
            e.ToTable("bug_reports");
            e.HasIndex(x => new { x.OrganizationId, x.BugKey }).IsUnique();
            e.HasIndex(x => new { x.OrganizationId, x.ProjectId, x.Status, x.Severity });
            e.HasIndex(x => new { x.OrganizationId, x.AssigneeId });
            e.HasIndex(x => new { x.OrganizationId, x.ReporterId });
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasOne(x => x.Project).WithMany(p => p.BugReports).HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Environment).WithMany().HasForeignKey(x => x.EnvironmentId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.Session).WithMany(s => s.BugReports).HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.Reporter).WithMany().HasForeignKey(x => x.ReporterId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Assignee).WithMany().HasForeignKey(x => x.AssigneeId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.DuplicateOfBug).WithMany().HasForeignKey(x => x.DuplicateOfBugId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<BugAttachment>(e =>
        {
            e.ToTable("bug_attachments");
            e.HasIndex(x => x.BugReportId);
            e.HasOne(x => x.BugReport).WithMany(b => b.Attachments).HasForeignKey(x => x.BugReportId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.UploadedByUser).WithMany().HasForeignKey(x => x.UploadedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BugComment>(e =>
        {
            e.ToTable("bug_comments");
            e.HasIndex(x => new { x.BugReportId, x.CreatedAt });
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasOne(x => x.BugReport).WithMany(b => b.Comments).HasForeignKey(x => x.BugReportId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Author).WithMany().HasForeignKey(x => x.AuthorId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BugHistory>(e =>
        {
            e.ToTable("bug_history");
            e.HasIndex(x => new { x.BugReportId, x.CreatedAt });
            e.HasOne(x => x.BugReport).WithMany(b => b.History).HasForeignKey(x => x.BugReportId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.ActorUser).WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BugAssignment>(e =>
        {
            e.ToTable("bug_assignments");
            e.HasIndex(x => new { x.BugReportId, x.AssignedAt });
            e.HasOne(x => x.BugReport).WithMany(b => b.Assignments).HasForeignKey(x => x.BugReportId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.AssignedToUser).WithMany().HasForeignKey(x => x.AssignedToUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.AssignedByUser).WithMany().HasForeignKey(x => x.AssignedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ReplayRun>(e =>
        {
            e.ToTable("replay_runs");
            e.HasIndex(x => new { x.OrganizationId, x.BugReportId, x.CreatedAt });
            e.HasOne(x => x.BugReport).WithMany(b => b.ReplayRuns).HasForeignKey(x => x.BugReportId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Environment).WithMany().HasForeignKey(x => x.EnvironmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.TriggeredByUser).WithMany().HasForeignKey(x => x.TriggeredByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ReplayStep>(e =>
        {
            e.ToTable("replay_steps");
            e.HasIndex(x => new { x.ReplayRunId, x.StepOrder });
            e.HasOne(x => x.ReplayRun).WithMany(r => r.Steps).HasForeignKey(x => x.ReplayRunId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TestSuite>(e =>
        {
            e.ToTable("test_suites");
            e.HasIndex(x => new { x.OrganizationId, x.ProjectId });
            e.HasQueryFilter(x => !x.IsDeleted);
            e.HasOne(x => x.Project).WithMany(p => p.TestSuites).HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.CreatedByUser).WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TestCase>(e =>
        {
            e.ToTable("test_cases");
            e.HasIndex(x => new { x.TestSuiteId, x.SortOrder });
            e.HasOne(x => x.TestSuite).WithMany(s => s.TestCases).HasForeignKey(x => x.TestSuiteId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TestRun>(e =>
        {
            e.ToTable("test_runs");
            e.HasIndex(x => new { x.OrganizationId, x.ProjectId, x.CreatedAt });
            e.HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.TestSuite).WithMany(s => s.TestRuns).HasForeignKey(x => x.TestSuiteId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.Environment).WithMany().HasForeignKey(x => x.EnvironmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.TriggeredByUser).WithMany().HasForeignKey(x => x.TriggeredByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TestResult>(e =>
        {
            e.ToTable("test_results");
            e.HasIndex(x => new { x.TestRunId, x.Category });
            e.HasOne(x => x.TestRun).WithMany(r => r.Results).HasForeignKey(x => x.TestRunId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Notification>(e =>
        {
            e.ToTable("notifications");
            e.HasIndex(x => new { x.OrganizationId, x.RecipientUserId, x.IsRead, x.CreatedAt });
            e.HasOne(x => x.RecipientUser).WithMany().HasForeignKey(x => x.RecipientUserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.ActorUser).WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<AuditLog>(e =>
        {
            e.ToTable("audit_logs");
            e.HasIndex(x => new { x.OrganizationId, x.CreatedAt });
            e.HasIndex(x => new { x.OrganizationId, x.EntityType, x.EntityId });
        });

        modelBuilder.Entity<QaVerificationRun>(e =>
        {
            e.ToTable("qa_verification_runs");
            e.HasIndex(x => new { x.OrganizationId, x.CreatedAt });
        });

        modelBuilder.Entity<QaVerificationResult>(e =>
        {
            e.ToTable("qa_verification_results");
            e.HasIndex(x => new { x.QaVerificationRunId, x.Category });
            e.HasOne(x => x.QaVerificationRun).WithMany(r => r.Results).HasForeignKey(x => x.QaVerificationRunId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Role>(e =>
        {
            e.ToTable("roles");
            e.HasIndex(x => x.Key).IsUnique();
        });

        modelBuilder.Entity<Permission>(e =>
        {
            e.ToTable("permissions");
            e.HasIndex(x => x.Key).IsUnique();
        });

        modelBuilder.Entity<RolePermission>(e =>
        {
            e.ToTable("role_permissions");
            e.HasIndex(x => new { x.RoleId, x.PermissionId }).IsUnique();
            e.HasOne(x => x.Role).WithMany(r => r.RolePermissions).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Permission).WithMany(p => p.RolePermissions).HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<OrganizationRequest>(e =>
        {
            e.ToTable("organization_requests");
            e.HasIndex(x => x.OrganizationId);
            e.HasIndex(x => x.Status);
            e.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.RequestedByUser).WithMany().HasForeignKey(x => x.RequestedByUserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TestingTask>(e =>
        {
            e.ToTable("testing_tasks");
            e.HasIndex(x => new { x.OrganizationId, x.ProjectId, x.AssignedToUserId });
            e.HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.AssignedToUser).WithMany().HasForeignKey(x => x.AssignedToUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.AssignedByUser).WithMany().HasForeignKey(x => x.AssignedByUserId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
