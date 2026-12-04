using System.ComponentModel.DataAnnotations;

namespace BookingApi.Application.Contracts;

public sealed class RegisterRequest
{
    [Required]
    [EmailAddress]
    [MaxLength(256)]
    public string Email { get; init; } = string.Empty;

    [Required]
    [MaxLength(120)]
    public string FullName { get; init; } = string.Empty;

    [Required]
    [MinLength(8)]
    [MaxLength(128)]
    public string Password { get; init; } = string.Empty;
}

public sealed class LoginRequest
{
    [Required]
    [EmailAddress]
    public string Email { get; init; } = string.Empty;

    [Required]
    public string Password { get; init; } = string.Empty;
}

public sealed record UserDto(Guid Id, string Email, string FullName, string Role);

public sealed record AuthResponse(string AccessToken, DateTime ExpiresAtUtc, UserDto User);
