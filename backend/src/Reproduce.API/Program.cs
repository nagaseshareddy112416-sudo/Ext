using System.Threading.RateLimiting;
using FluentValidation;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using Reproduce.API.Hubs;
using Reproduce.API.Middleware;
using Reproduce.API.Services;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Infrastructure;
using Reproduce.Infrastructure.Persistence;
using Reproduce.Infrastructure.Services;
using Serilog;

// Walk up directory tree to locate .env at repo root
var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
while (dir is not null)
{
    var candidate = Path.Combine(dir.FullName, ".env");
    if (File.Exists(candidate))
    {
        foreach (var rawLine in File.ReadAllLines(candidate))
        {
            var line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith('#')) continue;
            var idx = line.IndexOf('=');
            if (idx <= 0) continue;
            var key = line[..idx].Trim();
            var val = line[(idx + 1)..].Trim();
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(key)))
                Environment.SetEnvironmentVariable(key, val);
        }
        break;
    }
    dir = dir.Parent;
}

var builder = WebApplication.CreateBuilder(args);

var portEnv = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(portEnv))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{portEnv}");
}

Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .CreateLogger();

builder.Host.UseSerilog();

// Request size limits (20 MB for screenshot/artifact uploads)
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 20 * 1024 * 1024;
});

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Reproduce API",
        Version = "v1",
        Description = "Bug Recording, Reproduction & QA Automation Platform API"
    });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter JWT Bearer token"
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddValidatorsFromAssemblyContaining<IApplicationDbContext>();
builder.Services.AddScoped<INotificationDispatcher, SignalRNotificationDispatcher>();
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddSignalR();

// CORS
var allowedOrigins = (builder.Configuration["Cors:AllowedOrigins"] ?? "http://localhost:4200")
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

builder.Services.AddCors(options =>
{
    options.AddPolicy("ReproduceCors", policy =>
    {
        policy.SetIsOriginAllowed(origin =>
                allowedOrigins.Any(o =>
                    o == "*" ||
                    origin.Equals(o, StringComparison.OrdinalIgnoreCase) ||
                    (o.StartsWith("https://*.", StringComparison.OrdinalIgnoreCase) &&
                     Uri.TryCreate(origin, UriKind.Absolute, out var uri) &&
                     uri.Scheme == Uri.UriSchemeHttps &&
                     uri.Host.EndsWith(o["https://*".Length..], StringComparison.OrdinalIgnoreCase))) ||
                (Uri.TryCreate(origin, UriKind.Absolute, out var vercelUri) &&
                 vercelUri.Scheme == Uri.UriSchemeHttps &&
                 vercelUri.Host.EndsWith(".vercel.app", StringComparison.OrdinalIgnoreCase)) ||
                origin.StartsWith("chrome-extension://", StringComparison.OrdinalIgnoreCase) ||
                origin.StartsWith("extension://", StringComparison.OrdinalIgnoreCase))
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

// Rate Limiting
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("api", opt =>
    {
        opt.Window = TimeSpan.FromMinutes(1);
        opt.PermitLimit = 240;
        opt.QueueLimit = 10;
        opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
    });
    options.AddFixedWindowLimiter("auth", opt =>
    {
        opt.Window = TimeSpan.FromMinutes(1);
        opt.PermitLimit = 30;
        opt.QueueLimit = 0;
    });
});

// Health Checks
var hcBuilder = builder.Services.AddHealthChecks();
var connStr = builder.Configuration.GetConnectionString("DefaultConnection");
if (!string.IsNullOrWhiteSpace(connStr) && !builder.Configuration.GetValue<bool>("UseInMemoryDatabase"))
{
    hcBuilder.AddNpgSql(connStr, name: "supabase_postgres");
}

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ReproduceDbContext>();
    if (db.Database.IsRelational())
    {
        await db.Database.ExecuteSqlRawAsync(@"
            CREATE TABLE IF NOT EXISTS qa_verification_runs (
                ""Id"" uuid PRIMARY KEY,
                ""OrganizationId"" uuid NOT NULL,
                ""TriggeredByUserId"" uuid NOT NULL,
                ""IsReleaseGate"" boolean NOT NULL,
                ""Status"" text NOT NULL,
                ""TotalChecks"" integer NOT NULL,
                ""PassedChecks"" integer NOT NULL,
                ""FailedChecks"" integer NOT NULL,
                ""WarningChecks"" integer NOT NULL,
                ""SkippedChecks"" integer NOT NULL,
                ""DetectionAccuracyPct"" numeric NULL,
                ""FalsePositiveRatePct"" numeric NULL,
                ""FalseNegativeRatePct"" numeric NULL,
                ""ReportAccuracyPct"" numeric NULL,
                ""SeverityAccuracyPct"" numeric NULL,
                ""CalculationAccuracyPct"" numeric NULL,
                ""ReplayReproRatePct"" numeric NULL,
                ""DuplicateAccuracyPct"" numeric NULL,
                ""ReleaseGatePassed"" boolean NOT NULL,
                ""SummaryJson"" text NOT NULL,
                ""StartedAt"" timestamp with time zone NOT NULL,
                ""CompletedAt"" timestamp with time zone NULL,
                ""CreatedAt"" timestamp with time zone NOT NULL,
                ""UpdatedAt"" timestamp with time zone NOT NULL
            );
            CREATE TABLE IF NOT EXISTS qa_verification_results (
                ""Id"" uuid PRIMARY KEY,
                ""QaVerificationRunId"" uuid NOT NULL REFERENCES qa_verification_runs(""Id"") ON DELETE CASCADE,
                ""ScenarioKey"" text NOT NULL,
                ""Category"" text NOT NULL,
                ""Title"" text NOT NULL,
                ""Status"" integer NOT NULL,
                ""ExpectedOutcome"" text NOT NULL,
                ""ActualOutcome"" text NOT NULL,
                ""ExpectedClassification"" text NULL,
                ""ActualClassification"" text NULL,
                ""ExpectedSeverity"" text NULL,
                ""ActualSeverity"" text NULL,
                ""CalculatedPriority"" text NULL,
                ""Confidence"" numeric NOT NULL,
                ""CalculationFactorsJson"" text NOT NULL,
                ""RuleUsed"" text NOT NULL,
                ""Signature"" text NULL,
                ""Notes"" text NULL,
                ""DurationMs"" bigint NOT NULL,
                ""CreatedAt"" timestamp with time zone NOT NULL,
                ""UpdatedAt"" timestamp with time zone NOT NULL
            );

            ALTER TABLE users ADD COLUMN IF NOT EXISTS ""IsSuperAdmin"" boolean NOT NULL DEFAULT false;
            ALTER TABLE users ADD COLUMN IF NOT EXISTS ""DateOfBirth"" text NULL;
            ALTER TABLE users ADD COLUMN IF NOT EXISTS ""Location"" text NULL;
            ALTER TABLE organizations ADD COLUMN IF NOT EXISTS ""Status"" integer NOT NULL DEFAULT 2;
            ALTER TABLE organizations ADD COLUMN IF NOT EXISTS ""RejectionReason"" text NULL;
            ALTER TABLE organizations ADD COLUMN IF NOT EXISTS ""ApprovedAt"" timestamp with time zone NULL;
            ALTER TABLE organizations ADD COLUMN IF NOT EXISTS ""ApprovedByUserId"" uuid NULL;

            CREATE TABLE IF NOT EXISTS project_members (
                ""Id"" uuid PRIMARY KEY,
                ""OrganizationId"" uuid NOT NULL,
                ""ProjectId"" uuid NOT NULL REFERENCES projects(""Id"") ON DELETE CASCADE,
                ""UserId"" uuid NOT NULL REFERENCES users(""Id"") ON DELETE CASCADE,
                ""AssignedRole"" integer NOT NULL DEFAULT 4,
                ""AssignedByUserId"" uuid NULL,
                ""CreatedAt"" timestamp with time zone NOT NULL,
                ""UpdatedAt"" timestamp with time zone NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS ix_project_members_project_user ON project_members(""ProjectId"", ""UserId"");

            ALTER TABLE projects ADD COLUMN IF NOT EXISTS ""IsArchived"" boolean NOT NULL DEFAULT false;

            CREATE TABLE IF NOT EXISTS roles (
                ""Id"" uuid PRIMARY KEY,
                ""Key"" text NOT NULL UNIQUE,
                ""Name"" text NOT NULL,
                ""Description"" text NOT NULL,
                ""Scope"" text NOT NULL,
                ""IsSystem"" boolean NOT NULL DEFAULT true,
                ""CreatedAt"" timestamp with time zone NOT NULL,
                ""UpdatedAt"" timestamp with time zone NOT NULL
            );
            CREATE TABLE IF NOT EXISTS permissions (
                ""Id"" uuid PRIMARY KEY,
                ""Key"" text NOT NULL UNIQUE,
                ""Category"" text NOT NULL,
                ""Description"" text NOT NULL,
                ""CreatedAt"" timestamp with time zone NOT NULL,
                ""UpdatedAt"" timestamp with time zone NOT NULL
            );
            CREATE TABLE IF NOT EXISTS role_permissions (
                ""Id"" uuid PRIMARY KEY,
                ""RoleId"" uuid NOT NULL REFERENCES roles(""Id"") ON DELETE CASCADE,
                ""PermissionId"" uuid NOT NULL REFERENCES permissions(""Id"") ON DELETE CASCADE,
                ""CreatedAt"" timestamp with time zone NOT NULL,
                ""UpdatedAt"" timestamp with time zone NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS ix_role_permissions_role_perm ON role_permissions(""RoleId"", ""PermissionId"");
            CREATE TABLE IF NOT EXISTS organization_requests (
                ""Id"" uuid PRIMARY KEY,
                ""OrganizationId"" uuid NOT NULL REFERENCES organizations(""Id"") ON DELETE CASCADE,
                ""RequestedByUserId"" uuid NOT NULL REFERENCES users(""Id"") ON DELETE CASCADE,
                ""OrganizationName"" text NOT NULL,
                ""AdminEmail"" text NOT NULL,
                ""AdminName"" text NOT NULL,
                ""Status"" integer NOT NULL,
                ""Notes"" text NULL,
                ""ReviewerNotes"" text NULL,
                ""ReviewedByUserId"" uuid NULL,
                ""ReviewedAt"" timestamp with time zone NULL,
                ""CreatedAt"" timestamp with time zone NOT NULL,
                ""UpdatedAt"" timestamp with time zone NOT NULL
            );
            CREATE TABLE IF NOT EXISTS testing_tasks (
                ""Id"" uuid PRIMARY KEY,
                ""OrganizationId"" uuid NOT NULL,
                ""ProjectId"" uuid NOT NULL REFERENCES projects(""Id"") ON DELETE CASCADE,
                ""Title"" text NOT NULL,
                ""Description"" text NULL,
                ""AssignedToUserId"" uuid NOT NULL REFERENCES users(""Id"") ON DELETE RESTRICT,
                ""AssignedByUserId"" uuid NOT NULL REFERENCES users(""Id"") ON DELETE RESTRICT,
                ""Status"" integer NOT NULL DEFAULT 1,
                ""Priority"" integer NOT NULL DEFAULT 3,
                ""DueDate"" timestamp with time zone NULL,
                ""CompletedAt"" timestamp with time zone NULL,
                ""CreatedAt"" timestamp with time zone NOT NULL,
                ""UpdatedAt"" timestamp with time zone NOT NULL
            );
            ALTER TABLE testing_tasks ADD COLUMN IF NOT EXISTS ""SessionId"" uuid NULL;

            UPDATE users SET ""IsSuperAdmin"" = true WHERE lower(""Email"") = 'superadmin@gmail.com' AND ""IsSuperAdmin"" = false;
            UPDATE users SET ""IsSuperAdmin"" = false WHERE lower(""Email"") = 'admin@gmail.com' AND ""IsSuperAdmin"" = true;
        ");
    }

    var permService = scope.ServiceProvider.GetRequiredService<IPermissionService>();
    await permService.SeedRolesAndPermissionsAsync();
}

// Security headers
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "DENY";
    ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    ctx.Response.Headers["X-XSS-Protection"] = "0";
    await next();
});

app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("ReproduceCors");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers().RequireRateLimiting("api");
app.MapHub<NotificationsHub>("/hubs/notifications");
app.MapHealthChecks("/health");

app.Run();

public partial class Program { }
