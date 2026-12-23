using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Application.Services;
using Reproduce.Infrastructure.Automation;
using Reproduce.Infrastructure.Services;
using Reproduce.Infrastructure.Persistence;
using Reproduce.Infrastructure.Security;
using Reproduce.Infrastructure.Storage;

namespace Reproduce.Infrastructure;

public static class InfrastructureServiceExtensions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var connStr = config.GetConnectionString("DefaultConnection");
        var useInMemory = config.GetValue<bool>("UseInMemoryDatabase");

        if (useInMemory || string.IsNullOrWhiteSpace(connStr))
        {
            services.AddDbContext<ReproduceDbContext>(opt =>
                opt.UseInMemoryDatabase(config["InMemoryDatabaseName"] ?? "ReproduceInMemoryDb"));
        }
        else
        {
            services.AddDbContext<ReproduceDbContext>(opt =>
                opt.UseNpgsql(connStr, npgsql =>
                {
                    npgsql.EnableRetryOnFailure(3);
                    npgsql.CommandTimeout(30);
                }));
        }

        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ReproduceDbContext>());
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<ITenantAuthorizationService, TenantAuthorizationService>();
        services.AddScoped<IPermissionService, PermissionService>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddHttpClient<IStorageService, SupabaseStorageService>();
        services.AddScoped<IBugReportGeneratorService, BugReportGeneratorService>();
        services.AddScoped<IPlaywrightReplayService, PlaywrightReplayService>();
        services.AddScoped<IBreakerEngineService, BreakerEngineService>();
        services.AddScoped<IUniversalFieldTestingService, UniversalFieldTestingService>();
        services.AddScoped<IAppFlowAuditService, AppFlowAuditService>();
        services.AddSingleton<IAppFlowAuditJobStore, AppFlowAuditJobStore>();
        services.AddScoped<IQaVerificationService, QaVerificationService>();

        var signingKey = config["Jwt:SigningKey"] ?? "ReproduceDevFallbackSigningKey_ChangeInProduction_32Chars!";
        var issuer = config["Jwt:Issuer"] ?? "https://api.reproduce.dev";
        var audience = config["Jwt:Audience"] ?? "https://app.reproduce.dev";

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = issuer,
                    ValidAudience = audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
                    ClockSkew = TimeSpan.FromSeconds(30)
                };

                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];
                        var path = context.HttpContext.Request.Path;
                        if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
                        {
                            context.Token = accessToken;
                        }
                        return Task.CompletedTask;
                    }
                };
            });

        services.AddAuthorization();
        return services;
    }
}
