using BookingApi.Application.Abstractions;
using BookingApi.Application.Contracts;
using BookingApi.Infrastructure.Persistence.ReadModels;
using Microsoft.EntityFrameworkCore;

namespace BookingApi.Infrastructure.Persistence.Queries;

/// <summary>Calls the dbo.usp_GetAvailableSlots stored procedure.</summary>
internal sealed class SlotAvailabilityQuery(BookingDbContext db) : ISlotAvailabilityQuery
{
    public async Task<IReadOnlyList<AvailableSlot>> GetAvailableSlotsAsync(
        DateOnly from,
        DateOnly to,
        DateTime localNow,
        CancellationToken cancellationToken)
    {
        // Interpolated values become SQL parameters, so this is not open to SQL injection.
        // A stored procedure call cannot be composed, so the query is materialised as-is.
        var rows = await db.Database
            .SqlQuery<AvailableSlotRow>(
                $"EXEC dbo.usp_GetAvailableSlots @FromDate = {from}, @ToDate = {to}, @Now = {localNow}")
            .ToListAsync(cancellationToken);

        return rows.Select(r => new AvailableSlot(r.SlotDate, r.StartTime, r.EndTime)).ToList();
    }
}

/// <summary>Reads the reporting views.</summary>
internal sealed class ReportingQueries(BookingDbContext db) : IReportingQueries
{
    public async Task<IReadOnlyList<UpcomingBookingDto>> GetUpcomingBookingsAsync(CancellationToken cancellationToken) =>
        await db.UpcomingBookings
            .AsNoTracking()
            .OrderBy(r => r.BookingDate)
            .ThenBy(r => r.StartTime)
            .Select(r => new UpcomingBookingDto(
                r.BookingId,
                r.BookingDate,
                r.StartTime,
                r.EndTime,
                r.ServiceName,
                r.ClientName,
                r.ClientEmail,
                r.Phone,
                r.Notes))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<DailyBookingSummaryDto>> GetDailySummaryAsync(
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken) =>
        await db.DailyBookingSummaries
            .AsNoTracking()
            .Where(r => r.BookingDate >= from && r.BookingDate <= to)
            .OrderBy(r => r.BookingDate)
            .Select(r => new DailyBookingSummaryDto(
                r.BookingDate,
                r.TotalBookings,
                r.ConfirmedBookings,
                r.CancelledBookings,
                r.ConfirmedRevenue))
            .ToListAsync(cancellationToken);
}
