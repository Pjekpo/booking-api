using BookingApi.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace BookingApi.Infrastructure.Time;

public sealed class BusinessOptions
{
    public const string SectionName = "Business";

    /// <summary>IANA time zone the slots are offered in. Works on Linux and Windows.</summary>
    public string TimeZoneId { get; init; } = "Europe/London";
}

internal sealed class BusinessClock(TimeProvider timeProvider, IOptions<BusinessOptions> options) : IClock
{
    private readonly TimeZoneInfo _timeZone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZoneId);

    public DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;

    public DateTime LocalNow => TimeZoneInfo.ConvertTimeFromUtc(UtcNow, _timeZone);
}
