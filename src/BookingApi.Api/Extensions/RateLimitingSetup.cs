using System.Threading.RateLimiting;

namespace BookingApi.Api.Extensions;

public static class RateLimitingSetup
{
    public const string AuthPolicy = "auth";

    /// <summary>Limits sign-in and sign-up attempts per IP address to slow down password guessing.</summary>
    public static IServiceCollection AddAuthRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(AuthPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        // Read per partition so hosts and tests can override it through configuration.
                        PermitLimit = httpContext.RequestServices
                            .GetRequiredService<IConfiguration>()
                            .GetValue("RateLimiting:AuthPermitLimit", 10),
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    }));
        });

        return services;
    }
}
