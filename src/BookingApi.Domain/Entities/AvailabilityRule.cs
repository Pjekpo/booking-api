namespace BookingApi.Domain.Entities;

/// <summary>
/// A weekly working window, for example Monday 09:00 to 18:00 in 60 minute slots.
/// The slot availability stored procedure expands these rules into bookable slots.
/// </summary>
public sealed class AvailabilityRule
{
    private AvailabilityRule()
    {
    }

    public AvailabilityRule(DayOfWeek dayOfWeek, TimeOnly startTime, TimeOnly endTime, int slotLengthMinutes)
    {
        if (endTime <= startTime)
        {
            throw new DomainException("End time must be after start time.");
        }

        if (slotLengthMinutes is < 15 or > 240)
        {
            throw new DomainException("Slot length must be between 15 and 240 minutes.");
        }

        if ((endTime - startTime).TotalMinutes < slotLengthMinutes)
        {
            throw new DomainException("The window must fit at least one slot.");
        }

        DayOfWeek = dayOfWeek;
        StartTime = startTime;
        EndTime = endTime;
        SlotLengthMinutes = slotLengthMinutes;
    }

    public int Id { get; private set; }

    public DayOfWeek DayOfWeek { get; private set; }

    public TimeOnly StartTime { get; private set; }

    public TimeOnly EndTime { get; private set; }

    public int SlotLengthMinutes { get; private set; }

    public bool Overlaps(AvailabilityRule other) =>
        DayOfWeek == other.DayOfWeek && StartTime < other.EndTime && other.StartTime < EndTime;
}
