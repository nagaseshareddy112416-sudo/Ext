using FluentValidation;
using Reproduce.Domain.Enums;

namespace Reproduce.Application.DTOs;

public record RegisterRequest(string Email, string Password, string FullName, string? OrganizationName, string? DateOfBirth = null, string? Location = null);
public record LoginRequest(string Email, string Password, string? DeviceInfo = null);
public record RefreshTokenRequest(string RefreshToken);
public record ForgotPasswordRequest(string Email);
public record ResetPasswordRequest(string Token, string NewPassword);
public record VerifyEmailRequest(string Token);
public record UpdateProfileRequest(string FullName, string? JobTitle, string? AvatarUrl, string? Theme, string? Timezone);

public record AuthResponse(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAt,
    UserProfileDto User,
    IReadOnlyList<OrganizationSummaryDto> Organizations,
    IReadOnlyList<string>? Permissions = null);

public record UserProfileDto(
    Guid Id,
    string Email,
    string FullName,
    string? JobTitle,
    string? AvatarUrl,
    bool EmailVerified,
    string Theme,
    Guid? DefaultOrganizationId,
    Guid? DefaultProjectId,
    bool IsSuperAdmin = false);

public record ActiveSessionDto(
    Guid Id,
    string? DeviceInfo,
    string? IpAddress,
    DateTime CreatedAt,
    DateTime ExpiresAt,
    bool IsCurrent);

public class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8).MaximumLength(128);
        RuleFor(x => x.FullName).NotEmpty().MinimumLength(2).MaximumLength(200);
    }
}

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}
