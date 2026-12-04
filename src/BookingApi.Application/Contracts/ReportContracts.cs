namespace BookingApi.Application.Contracts;

/// <summary>A row from the dbo.vw_UpcomingBookings view.</summary>
public sealed record UpcomingBookingDto(
    Guid BookingId,
    DateOnly Date,
    TimeOnly StartTime,
    TimeOnly EndTime,
    string ServiceName,
    string ClientName,
    string ClientEmail,
    string Phone,
    string? Notes);

/// <summary>A row from the dbo.vw_DailyBookingSummary view.</summary>
public sealed record DailyBookingSummaryDto(
    DateOnly Date,
    int TotalBookings,
    int ConfirmedBookings,
    int CancelledBookings,
    decimal ConfirmedRevenue);
