namespace BookingApi.Domain.Entities;

public enum UserRole
{
    Client = 0,
    Admin = 1,
}

/// <summary>An account that can sign in: a client who books, or the coach (admin).</summary>
public sealed class User
{
    // Used by EF Core when it materialises rows.
    private User()
    {
    }

    public User(string email, string fullName, UserRole role, DateTime createdAtUtc)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new DomainException("Email is required.");
        }

        if (string.IsNullOrWhiteSpace(fullName))
        {
            throw new DomainException("Full name is required.");
        }

        Id = Guid.NewGuid();
        Email = NormaliseEmail(email);
        FullName = fullName.Trim();
        Role = role;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid Id { get; private set; }

    public string Email { get; private set; } = string.Empty;

    public string FullName { get; private set; } = string.Empty;

    public string PasswordHash { get; private set; } = string.Empty;

    public UserRole Role { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public void SetPasswordHash(string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
        {
            throw new DomainException("Password hash cannot be empty.");
        }

        PasswordHash = passwordHash;
    }

    public static string NormaliseEmail(string email) => email.Trim().ToLowerInvariant();
}
