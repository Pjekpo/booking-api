using BookingApi.Application.Abstractions;
using BookingApi.Application.Common;
using BookingApi.Application.Contracts;
using BookingApi.Application.Services;
using BookingApi.Domain.Entities;

namespace BookingApi.UnitTests.Application;

public sealed class AuthServiceTests
{
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<IPasswordHasher> _hasher = new();
    private readonly Mock<ITokenService> _tokens = new();
    private readonly AuthService _sut;

    public AuthServiceTests()
    {
        _hasher.Setup(h => h.Hash(It.IsAny<User>(), It.IsAny<string>())).Returns("hashed");
        _tokens
            .Setup(t => t.CreateToken(It.IsAny<User>()))
            .Returns(new AccessToken("jwt-token", TestData.UtcNow.AddHours(1)));

        _sut = new AuthService(_users.Object, _unitOfWork.Object, _hasher.Object, _tokens.Object, TestData.Clock().Object);
    }

    [Fact]
    public async Task RegisterAsync_WhenEmailIsTaken_ReturnsConflictAndAddsNothing()
    {
        _users.Setup(u => u.EmailExistsAsync("jane@example.com", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var result = await _sut.RegisterAsync(Register(), CancellationToken.None);

        Assert.Equal(Errors.Auth.EmailTaken, result.Error);
        _users.Verify(u => u.Add(It.IsAny<User>()), Times.Never);
    }

    [Fact]
    public async Task RegisterAsync_NormalisesEmailHashesPasswordAndCreatesClient()
    {
        var result = await _sut.RegisterAsync(Register(email: "  Jane@Example.COM "), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("jwt-token", result.Value.AccessToken);
        Assert.Equal("jane@example.com", result.Value.User.Email);
        Assert.Equal("Client", result.Value.User.Role);
        _hasher.Verify(h => h.Hash(It.IsAny<User>(), "Password123!"), Times.Once);
        _users.Verify(
            u => u.Add(It.Is<User>(x => x.Email == "jane@example.com" && x.PasswordHash == "hashed" && x.Role == UserRole.Client)),
            Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RegisterAsync_WhenInsertHitsUniqueEmailIndex_ReturnsConflict()
    {
        _unitOfWork
            .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DuplicateEmailException(new Exception("2601")));

        var result = await _sut.RegisterAsync(Register(), CancellationToken.None);

        Assert.Equal(Errors.Auth.EmailTaken, result.Error);
        _tokens.Verify(t => t.CreateToken(It.IsAny<User>()), Times.Never);
    }

    [Fact]
    public async Task LoginAsync_WhenEmailIsUnknown_ReturnsInvalidCredentials()
    {
        var result = await _sut.LoginAsync(Login(), CancellationToken.None);

        Assert.Equal(Errors.Auth.InvalidCredentials, result.Error);
    }

    [Fact]
    public async Task LoginAsync_WhenPasswordIsWrong_ReturnsSameErrorAsUnknownEmail()
    {
        var user = TestData.Client();
        _users.Setup(u => u.GetByEmailAsync("jane@example.com", It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _hasher.Setup(h => h.Verify(user, "stored-hash", "wrong-password")).Returns(false);

        var result = await _sut.LoginAsync(Login(password: "wrong-password"), CancellationToken.None);

        Assert.Equal(Errors.Auth.InvalidCredentials, result.Error);
        _tokens.Verify(t => t.CreateToken(It.IsAny<User>()), Times.Never);
    }

    [Fact]
    public async Task LoginAsync_WithCorrectPassword_ReturnsToken()
    {
        var user = TestData.Client();
        _users.Setup(u => u.GetByEmailAsync("jane@example.com", It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _hasher.Setup(h => h.Verify(user, "stored-hash", "Password123!")).Returns(true);

        var result = await _sut.LoginAsync(Login(email: "JANE@example.com"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("jwt-token", result.Value.AccessToken);
        Assert.Equal(user.Id, result.Value.User.Id);
    }

    private static RegisterRequest Register(string email = "jane@example.com") =>
        new() { Email = email, FullName = "Jane Doe", Password = "Password123!" };

    private static LoginRequest Login(string email = "jane@example.com", string password = "Password123!") =>
        new() { Email = email, Password = password };
}
