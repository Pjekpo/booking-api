using BookingApi.Application.Abstractions;
using BookingApi.Application.Common;
using BookingApi.Application.Contracts;
using BookingApi.Domain.Entities;

namespace BookingApi.Application.Services;

public interface IAuthService
{
    Task<Result<AuthResponse>> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken);

    Task<Result<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken);

    Task<Result<UserDto>> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken);
}

public sealed class AuthService(
    IUserRepository users,
    IUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    IClock clock) : IAuthService
{
    public async Task<Result<AuthResponse>> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        var email = User.NormaliseEmail(request.Email);
        if (await users.EmailExistsAsync(email, cancellationToken))
        {
            return Errors.Auth.EmailTaken;
        }

        // Self-registration always creates a client. Admins are seeded from configuration.
        var user = new User(email, request.FullName, UserRole.Client, clock.UtcNow);
        user.SetPasswordHash(passwordHasher.Hash(user, request.Password));
        users.Add(user);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (DuplicateEmailException)
        {
            // Another request registered the same email between the check and the insert.
            return Errors.Auth.EmailTaken;
        }

        return CreateAuthResponse(user);
    }

    public async Task<Result<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var user = await users.GetByEmailAsync(User.NormaliseEmail(request.Email), cancellationToken);
        if (user is null || !passwordHasher.Verify(user, user.PasswordHash, request.Password))
        {
            return Errors.Auth.InvalidCredentials;
        }

        return CreateAuthResponse(user);
    }

    public async Task<Result<UserDto>> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await users.GetByIdAsync(userId, cancellationToken);
        return user is null ? Errors.Auth.UserNotFound : user.ToDto();
    }

    private AuthResponse CreateAuthResponse(User user)
    {
        var token = tokenService.CreateToken(user);
        return new AuthResponse(token.Token, token.ExpiresAtUtc, user.ToDto());
    }
}
