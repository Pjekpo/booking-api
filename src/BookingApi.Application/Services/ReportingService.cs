using BookingApi.Application.Abstractions;
using BookingApi.Application.Common;
using BookingApi.Application.Contracts;

namespace BookingApi.Application.Services;

public interface IReportingService
{
    Task<IReadOnlyList<UpcomingBookingDto>> GetUpcomingBookingsAsync(CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<DailyBookingSummaryDto>>> GetDailySummaryAsync(
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken);
}

public sealed class ReportingService(IReportingQueries queries) : IReportingService
{
    public const int MaxRangeDays = 366;

    public Task<IReadOnlyList<UpcomingBookingDto>> GetUpcomingBookingsAsync(CancellationToken cancellationToken) =>
        queries.GetUpcomingBookingsAsync(cancellationToken);

    public async Task<Result<IReadOnlyList<DailyBookingSummaryDto>>> GetDailySummaryAsync(
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken)
    {
        if (to < from)
        {
            return Errors.Availability.InvalidRange("'to' must be on or after 'from'.");
        }

        if (to.DayNumber - from.DayNumber + 1 > MaxRangeDays)
        {
            return Errors.Availability.InvalidRange($"The range cannot be longer than {MaxRangeDays} days.");
        }

        var rows = await queries.GetDailySummaryAsync(from, to, cancellationToken);
        return Result<IReadOnlyList<DailyBookingSummaryDto>>.Success(rows);
    }
}
