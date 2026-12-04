namespace BookingApi.Domain.Entities;

/// <summary>A whole day the coach is unavailable (holiday, training, sick day).</summary>
public sealed class BlockedDate
{
    private BlockedDate()
    {
    }

    public BlockedDate(DateOnly date, string? reason)
    {
        Date = date;
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    public int Id { get; private set; }

    public DateOnly Date { get; private set; }

    public string? Reason { get; private set; }
}
