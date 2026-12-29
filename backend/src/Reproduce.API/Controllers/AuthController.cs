using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Reproduce.Application.Common.Interfaces;
using Reproduce.Application.Common.Models;
using Reproduce.Application.DTOs;
using Reproduce.Domain.Common;
using Reproduce.Domain.Entities;
using Reproduce.Domain.Enums;
using Reproduce.Infrastructure.Security;

namespace Reproduce.API.Controllers;

[ApiController]
[Route("api/v1/auth")]
[EnableRateLimiting("auth")]
public class AuthController : ControllerBase
{
    private readonly IApplicationDbContext _db;
    private readonly IJwtTokenService _jwt;
    private readonly ICurrentUserService _currentUser;

    public AuthController(IApplicationDbContext db, IJwtTokenService jwt, ICurrentUserService currentUser)
    {
        _db = db;
        _jwt = jwt;
        _currentUser = currentUser;
    }

    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Register([FromBody] RegisterRequest req, CancellationToken ct)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email == email, ct))
            return Conflict(ApiResponse<AuthResponse>.Fail("An account with this email already exists."));

        var user = new User
        {
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password),
            FullName = req.FullName.Trim(),
            DateOfBirth = string.IsNullOrWhiteSpace(req.DateOfBirth) ? null : req.DateOfBirth.Trim(),
            Location = string.IsNullOrWhiteSpace(req.Location) ? null : req.Location.Trim(),
            EmailVerified = false,
            EmailVerificationToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)),
            EmailVerificationExpiresAt = DateTime.UtcNow.AddDays(2),
            LastLoginAt = DateTime.UtcNow
        };

        var pref = new UserPreference { User = user, Theme = "dark" };
        _db.Users.Add(user);
        _db.UserPreferences.Add(pref);

        var orgSummaries = new List<OrganizationSummaryDto>();
        Organization? createdOrg = null;
        if (!string.IsNullOrWhiteSpace(req.OrganizationName))
        {
            var orgName = req.OrganizationName.Trim();
            var slug = GenerateSlug(orgName);
            var org = new Organization { Name = orgName, Slug = slug, Status = OrganizationStatus.PendingApproval };
            createdOrg = org;
            var member = new OrganizationMember
            {
                Organization = org,
                User = user,
                Role = OrganizationRole.Owner,
                IsActive = true
            };
            pref.DefaultOrganizationId = org.Id;

            var defaultProject = new Project
            {
                Organization = org,
                Name = "Default Web App",
                Key = "APP",
                BaseUrl = "https://staging.example.com",
                Description = "Initial project workspace"
            };
            var stagingEnv = new ProjectEnvironment
            {
                OrganizationId = org.Id,
                Project = defaultProject,
                Name = "Staging",
                Type = EnvironmentType.Staging,
                BaseUrl = "https://staging.example.com",
                BuildVersion = "1.0.0",
                AllowReplay = true,
                AllowBreakerTesting = true,
                IsDefault = true
            };

            _db.Organizations.Add(org);
            _db.OrganizationMembers.Add(member);
            _db.Projects.Add(defaultProject);
            _db.Environments.Add(stagingEnv);
            _db.OrganizationRequests.Add(new OrganizationRequest
            {
                Organization = org,
                RequestedByUser = user,
                OrganizationName = org.Name,
                AdminEmail = user.Email,
                AdminName = user.FullName,
                Status = OrganizationStatus.PendingApproval
            });
            orgSummaries.Add(new OrganizationSummaryDto(org.Id, org.Name, org.Slug, OrganizationRole.Owner, org.PlanTier, org.Status, org.RejectionReason));
        }

        var refreshToken = _jwt.GenerateRefreshToken();
        _db.UserRefreshTokens.Add(new UserRefreshToken
        {
            User = user,
            TokenHash = _jwt.HashToken(refreshToken),
            DeviceInfo = _currentUser.UserAgent,
            IpAddress = _currentUser.IpAddress,
            ExpiresAt = DateTime.UtcNow.AddDays(14)
        });

        await _db.SaveChangesAsync(ct);

        if (createdOrg is not null)
        {
            var superAdminIds = await _db.Users.AsNoTracking()
                .Where(u => u.IsSuperAdmin && u.IsActive)
                .Select(u => u.Id)
                .ToListAsync(ct);
            foreach (var adminId in superAdminIds)
            {
                _db.Notifications.Add(new Notification
                {
                    OrganizationId = createdOrg.Id,
                    RecipientUserId = adminId,
                    ActorUserId = user.Id,
                    Type = NotificationType.OrganizationRegistration,
                    Title = "New Organization Pending Approval",
                    Message = $"{createdOrg.Name} registered by {user.FullName} ({user.Email}) is awaiting approval.",
                    EntityType = "Organization",
                    EntityId = createdOrg.Id,
                    ActionUrl = "/super-admin"
                });
            }
            if (superAdminIds.Count > 0) await _db.SaveChangesAsync(ct);
        }

        var (accessToken, expiresAt) = _jwt.GenerateAccessToken(user, orgSummaries.FirstOrDefault()?.Id);

        return Ok(ApiResponse<AuthResponse>.Ok(new AuthResponse(
            accessToken,
            refreshToken,
            expiresAt,
            MapProfile(user, pref),
            orgSummaries,
            GetPermissions(user, orgSummaries)), createdOrg is not null
                ? "Registration submitted. Your organization is pending Super Admin approval."
                : "Registration successful."));
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Login([FromBody] LoginRequest req, CancellationToken ct)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var user = await _db.Users
            .Include(u => u.Preference)
            .Include(u => u.Memberships.Where(m => m.IsActive))
            .ThenInclude(m => m.Organization)
            .FirstOrDefaultAsync(u => u.Email == email, ct);

        if (user is null || !user.IsActive || !BCrypt.Net.BCrypt.Verify(req.Password, user.PasswordHash))
            return Unauthorized(ApiResponse<AuthResponse>.Fail("Invalid email or password."));

        user.LastLoginAt = DateTime.UtcNow;
        var orgs = await GetUserOrganizationsAsync(user, ct);

        var activeOrgId = user.Preference?.DefaultOrganizationId ?? orgs.FirstOrDefault()?.Id;
        var refreshToken = _jwt.GenerateRefreshToken();

        _db.UserRefreshTokens.Add(new UserRefreshToken
        {
            UserId = user.Id,
            TokenHash = _jwt.HashToken(refreshToken),
            DeviceInfo = req.DeviceInfo ?? _currentUser.UserAgent,
            IpAddress = _currentUser.IpAddress,
            ExpiresAt = DateTime.UtcNow.AddDays(14)
        });

        await _db.SaveChangesAsync(ct);
        var (accessToken, expiresAt) = _jwt.GenerateAccessToken(user, activeOrgId);

        return Ok(ApiResponse<AuthResponse>.Ok(new AuthResponse(
            accessToken,
            refreshToken,
            expiresAt,
            MapProfile(user, user.Preference),
            orgs)));
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Refresh([FromBody] RefreshTokenRequest req, CancellationToken ct)
    {
        var hash = _jwt.HashToken(req.RefreshToken);
        var tokenEntity = await _db.UserRefreshTokens
            .Include(t => t.User).ThenInclude(u => u.Preference)
            .Include(t => t.User).ThenInclude(u => u.Memberships.Where(m => m.IsActive)).ThenInclude(m => m.Organization)
            .FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (tokenEntity is null || tokenEntity.IsRevoked || tokenEntity.IsExpired || !tokenEntity.User.IsActive)
            return Unauthorized(ApiResponse<AuthResponse>.Fail("Invalid or expired refresh token."));

        tokenEntity.RevokedAt = DateTime.UtcNow;
        var newRefresh = _jwt.GenerateRefreshToken();
        _db.UserRefreshTokens.Add(new UserRefreshToken
        {
            UserId = tokenEntity.UserId,
            TokenHash = _jwt.HashToken(newRefresh),
            DeviceInfo = _currentUser.UserAgent,
            IpAddress = _currentUser.IpAddress,
            ExpiresAt = DateTime.UtcNow.AddDays(14)
        });

        await _db.SaveChangesAsync(ct);

        var orgs = await GetUserOrganizationsAsync(tokenEntity.User, ct);
        var (accessToken, expiresAt) = _jwt.GenerateAccessToken(tokenEntity.User, tokenEntity.User.Preference?.DefaultOrganizationId ?? orgs.FirstOrDefault()?.Id);

        return Ok(ApiResponse<AuthResponse>.Ok(new AuthResponse(
            accessToken,
            newRefresh,
            expiresAt,
            MapProfile(tokenEntity.User, tokenEntity.User.Preference),
            orgs,
            GetPermissions(tokenEntity.User, orgs))));
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<object>>> Logout([FromBody] RefreshTokenRequest? req, CancellationToken ct)
    {
        var userId = _currentUser.UserId;
        if (req is not null && !string.IsNullOrWhiteSpace(req.RefreshToken))
        {
            var hash = _jwt.HashToken(req.RefreshToken);
            var token = await _db.UserRefreshTokens.FirstOrDefaultAsync(t => t.UserId == userId && t.TokenHash == hash, ct);
            if (token is not null) token.RevokedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }
        return Ok(ApiResponse<object>.Ok(new { loggedOut = true }, "Logged out successfully."));
    }

    [HttpPost("verify-email")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<object>>> VerifyEmail([FromBody] VerifyEmailRequest req, CancellationToken ct)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.EmailVerificationToken == req.Token, ct);
        if (user is null || user.EmailVerificationExpiresAt < DateTime.UtcNow)
            return BadRequest(ApiResponse<object>.Fail("Invalid or expired verification token."));

        user.EmailVerified = true;
        user.EmailVerificationToken = null;
        user.EmailVerificationExpiresAt = null;
        await _db.SaveChangesAsync(ct);

        return Ok(ApiResponse<object>.Ok(new { verified = true }, "Email verified."));
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<object>>> ForgotPassword([FromBody] ForgotPasswordRequest req, CancellationToken ct)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);
        if (user is not null)
        {
            user.PasswordResetToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
            user.PasswordResetExpiresAt = DateTime.UtcNow.AddHours(2);
            await _db.SaveChangesAsync(ct);
        }
        return Ok(ApiResponse<object>.Ok(new { sent = true }, "If an account exists, a password reset link has been generated."));
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<object>>> ResetPassword([FromBody] ResetPasswordRequest req, CancellationToken ct)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.PasswordResetToken == req.Token, ct);
        if (user is null || user.PasswordResetExpiresAt < DateTime.UtcNow)
            return BadRequest(ApiResponse<object>.Fail("Invalid or expired password reset token."));

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.NewPassword);
        user.PasswordResetToken = null;
        user.PasswordResetExpiresAt = null;
        await _db.SaveChangesAsync(ct);
        return Ok(ApiResponse<object>.Ok(new { reset = true }, "Password updated successfully."));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<object>>> Me(CancellationToken ct)
    {
        var userId = _currentUser.UserId!.Value;
        var user = await _db.Users
            .AsNoTracking()
            .Include(u => u.Preference)
            .Include(u => u.Memberships.Where(m => m.IsActive)).ThenInclude(m => m.Organization)
            .FirstOrDefaultAsync(u => u.Id == userId, ct);

        if (user is null) return NotFound(ApiResponse<object>.Fail("User not found."));

        var orgs = await GetUserOrganizationsAsync(user, ct);

        return Ok(ApiResponse<object>.Ok(new { user = MapProfile(user, user.Preference), organizations = orgs, permissions = GetPermissions(user, orgs) }));
    }

    [HttpPut("profile")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<UserProfileDto>>> UpdateProfile([FromBody] UpdateProfileRequest req, CancellationToken ct)
    {
        var userId = _currentUser.UserId!.Value;
        var user = await _db.Users.Include(u => u.Preference).FirstOrDefaultAsync(u => u.Id == userId, ct)
                   ?? throw new NotFoundException("User not found.");

        user.FullName = req.FullName.Trim();
        user.JobTitle = req.JobTitle?.Trim();
        user.AvatarUrl = req.AvatarUrl?.Trim();

        if (user.Preference is null)
        {
            user.Preference = new UserPreference { UserId = user.Id };
            _db.UserPreferences.Add(user.Preference);
        }
        if (!string.IsNullOrWhiteSpace(req.Theme)) user.Preference.Theme = req.Theme;
        if (!string.IsNullOrWhiteSpace(req.Timezone)) user.Preference.Timezone = req.Timezone;

        await _db.SaveChangesAsync(ct);
        return Ok(ApiResponse<UserProfileDto>.Ok(MapProfile(user, user.Preference), "Profile updated."));
    }

    [HttpGet("sessions")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ActiveSessionDto>>>> GetActiveSessions(CancellationToken ct)
    {
        var userId = _currentUser.UserId!.Value;
        var sessions = await _db.UserRefreshTokens
            .AsNoTracking()
            .Where(t => t.UserId == userId && t.RevokedAt == null && t.ExpiresAt > DateTime.UtcNow)
            .OrderByDescending(t => t.CreatedAt)
            .Select(t => new ActiveSessionDto(t.Id, t.DeviceInfo, t.IpAddress, t.CreatedAt, t.ExpiresAt, false))
            .ToListAsync(ct);

        return Ok(ApiResponse<IReadOnlyList<ActiveSessionDto>>.Ok(sessions));
    }

    [HttpDelete("sessions/{id:guid}")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<object>>> RevokeSession(Guid id, CancellationToken ct)
    {
        var userId = _currentUser.UserId!.Value;
        var token = await _db.UserRefreshTokens.FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId, ct)
                    ?? throw new NotFoundException("Session not found.");
        token.RevokedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return Ok(ApiResponse<object>.Ok(new { revoked = true }));
    }

    private async Task<List<OrganizationSummaryDto>> GetUserOrganizationsAsync(User user, CancellationToken ct)
    {
        if (user.IsSuperAdmin)
        {
            return await _db.Organizations.AsNoTracking()
                .OrderBy(o => o.Name)
                .Select(o => new OrganizationSummaryDto(o.Id, o.Name, o.Slug, OrganizationRole.Owner, o.PlanTier, o.Status, o.RejectionReason))
                .ToListAsync(ct);
        }

        return user.Memberships
            .Select(m => new OrganizationSummaryDto(m.OrganizationId, m.Organization.Name, m.Organization.Slug, m.Role, m.Organization.PlanTier, m.Organization.Status, m.Organization.RejectionReason))
            .ToList();
    }

    private static IReadOnlyList<string> GetPermissions(User user, List<OrganizationSummaryDto> orgs)
    {
        var role = orgs.FirstOrDefault()?.Role ?? OrganizationRole.Tester;
        var key = PermissionCatalog.MapRoleKey(role, user.IsSuperAdmin);
        return PermissionCatalog.GetPermissionsForRoleKey(key);
    }

    private static UserProfileDto MapProfile(User u, UserPreference? p) => new(
        u.Id, u.Email, u.FullName, u.JobTitle, u.AvatarUrl, u.EmailVerified,
        p?.Theme ?? "dark", p?.DefaultOrganizationId, p?.DefaultProjectId, u.IsSuperAdmin);

    private static string GenerateSlug(string name)
    {
        var clean = new string(name.ToLowerInvariant().Where(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-').ToArray())
            .Trim().Replace(' ', '-');
        if (string.IsNullOrWhiteSpace(clean)) clean = "org";
        return $"{clean}-{RandomNumberGenerator.GetHexString(4).ToLowerInvariant()}";
    }
}
