using BookingApi.Application.Abstractions;
using BookingApi.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BookingApi.Infrastructure.Persistence;

public sealed class AdminOptions
{
    public const string SectionName = "Admin";

    public string? Email { get; init; }

    public string FullName { get; init; } = "Coach Admin";

    public string? Password { get; init; }
}

/// <summary>Applies migrations (local and test runs) and makes sure the admin account exists.</summary>
public sealed class DatabaseInitialiser(
    BookingDbContext db,
    IPasswordHasher passwordHasher,
    IClock clock,
    IOptions<AdminOptions> adminOptions,
    ILogger<DatabaseInitialiser> logger)
{
    public Task MigrateAsync(CancellationToken cancellationToken = default) =>
        db.Database.MigrateAsync(cancellationToken);

    public async Task SeedAdminAsync(CancellationToken cancellationToken = default)
    {
        var options = adminOptions.Value;
        if (string.IsNullOrWhiteSpace(options.Email) || string.IsNullOrWhiteSpace(options.Password))
        {
            logger.LogInformation("Admin:Email or Admin:Password is not set, so no admin account was seeded.");
            return;
        }

        var email = User.NormaliseEmail(options.Email);
        if (await db.Users.AnyAsync(u => u.Email == email, cancellationToken))
        {
            return;
        }

        var admin = new User(email, options.FullName, UserRole.Admin, clock.UtcNow);
        admin.SetPasswordHash(passwordHasher.Hash(admin, options.Password));
        db.Users.Add(admin);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded admin account {Email}.", email);
    }
}
