namespace BookingApi.Application.Abstractions;

/// <summary>
/// Wraps the system clock so services can be tested with a fixed time.
/// Slots are stored in the business's local time (UK), so services need both.
/// </summary>
public interface IClock
{
    DateTime UtcNow { get; }

    /// <summary>Current wall-clock time where the business operates (Europe/London by default).</summary>
    DateTime LocalNow { get; }
}

public static class ClockExtensions
{
    public static DateOnly Today(this IClock clock) => DateOnly.FromDateTime(clock.LocalNow);
}
