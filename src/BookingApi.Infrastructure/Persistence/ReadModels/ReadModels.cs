namespace BookingApi.Infrastructure.Persistence.ReadModels;

/// <summary>Row shape of dbo.vw_UpcomingBookings.</summary>
public sealed class UpcomingBookingRow
{
    public Guid BookingId { get; init; }

    public DateOnly BookingDate { get; init; }

    public TimeOnly StartTime { get; init; }

    public TimeOnly EndTime { get; init; }

    public string ServiceName { get; init; } = string.Empty;

    public string ClientName { get; init; } = string.Empty;

    public string ClientEmail { get; init; } = string.Empty;

    public string Phone { get; init; } = string.Empty;

    public string? Notes { get; init; }
}

/// <summary>Row shape of dbo.vw_DailyBookingSummary.</summary>
public sealed class DailyBookingSummaryRow
{
    public DateOnly BookingDate { get; init; }

    public int TotalBookings { get; init; }

    public int ConfirmedBookings { get; init; }

    public int CancelledBookings { get; init; }

    public decimal ConfirmedRevenue { get; init; }
}

/// <summary>Row shape returned by dbo.usp_GetAvailableSlots.</summary>
public sealed class AvailableSlotRow
{
    public DateOnly SlotDate { get; init; }

    public TimeOnly StartTime { get; init; }

    public TimeOnly EndTime { get; init; }
}
