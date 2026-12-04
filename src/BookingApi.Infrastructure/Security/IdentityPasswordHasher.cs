using BookingApi.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using IAppPasswordHasher = BookingApi.Application.Abstractions.IPasswordHasher;

namespace BookingApi.Infrastructure.Security;

/// <summary>
/// Adapter over ASP.NET Core Identity's PasswordHasher (PBKDF2 with a per-password salt),
/// so the application layer does not depend on ASP.NET Core Identity.
/// </summary>
internal sealed class IdentityPasswordHasher : IAppPasswordHasher
{
    private readonly PasswordHasher<User> _hasher = new();

    public string Hash(User user, string password) => _hasher.HashPassword(user, password);

    public bool Verify(User user, string passwordHash, string providedPassword) =>
        _hasher.VerifyHashedPassword(user, passwordHash, providedPassword) != PasswordVerificationResult.Failed;
}
