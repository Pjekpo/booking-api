using System.Security.Claims;
using BookingApi.Domain.Entities;
using BookingApi.Infrastructure.Security;

namespace BookingApi.Api.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(AppClaims.UserId);
        return Guid.TryParse(value, out var id)
            ? id
            : throw new InvalidOperationException("The access token has no valid 'sub' claim.");
    }

    public static bool IsAdmin(this ClaimsPrincipal principal) => principal.IsInRole(nameof(UserRole.Admin));
}
