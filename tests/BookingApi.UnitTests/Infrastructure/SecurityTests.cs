using BookingApi.Infrastructure.Security;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BookingApi.UnitTests.Infrastructure;

public sealed class JwtTokenServiceTests
{
    private static readonly JwtOptions Options = new()
    {
        Issuer = "booking-api",
        Audience = "booking-api-clients",
        SigningKey = "unit-test-signing-key-that-is-long-enough",
        ExpiryMinutes = 30,
    };

    [Fact]
    public async Task CreateToken_IssuesASignedTokenWithUserClaims()
    {
        var user = TestData.Client();
        var sut = new JwtTokenService(Microsoft.Extensions.Options.Options.Create(Options), TestData.Clock().Object);

        var token = sut.CreateToken(user);

        var validation = await new JsonWebTokenHandler().ValidateTokenAsync(token.Token, new TokenValidationParameters
        {
            ValidIssuer = Options.Issuer,
            ValidAudience = Options.Audience,
            IssuerSigningKey = Options.CreateSigningKey(),
            ValidateLifetime = false, // the test clock is fixed in the past
        });

        Assert.True(validation.IsValid, validation.Exception?.Message);
        Assert.Equal(user.Id.ToString(), validation.Claims[AppClaims.UserId]);
        Assert.Equal("jane@example.com", validation.Claims[AppClaims.Email]);
        Assert.Equal("Client", validation.Claims[AppClaims.Role]);
        Assert.Equal(TestData.UtcNow.AddMinutes(30), token.ExpiresAtUtc);
    }

    [Fact]
    public async Task CreateToken_IsRejectedWhenCheckedWithADifferentKey()
    {
        var sut = new JwtTokenService(Microsoft.Extensions.Options.Options.Create(Options), TestData.Clock().Object);
        var token = sut.CreateToken(TestData.Client());

        var validation = await new JsonWebTokenHandler().ValidateTokenAsync(token.Token, new TokenValidationParameters
        {
            ValidIssuer = Options.Issuer,
            ValidAudience = Options.Audience,
            IssuerSigningKey = new SymmetricSecurityKey("a-completely-different-signing-key-123"u8.ToArray()),
            ValidateLifetime = false,
        });

        Assert.False(validation.IsValid);
    }
}

public sealed class IdentityPasswordHasherTests
{
    [Fact]
    public void Hash_IsSaltedAndVerifiesOnlyTheRightPassword()
    {
        var sut = new IdentityPasswordHasher();
        var user = TestData.Client();

        var first = sut.Hash(user, "Password123!");
        var second = sut.Hash(user, "Password123!");

        Assert.NotEqual("Password123!", first);
        Assert.NotEqual(first, second);
        Assert.True(sut.Verify(user, first, "Password123!"));
        Assert.False(sut.Verify(user, first, "password123!"));
    }
}
