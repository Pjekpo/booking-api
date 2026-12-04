namespace BookingApi.Domain.Entities;

public enum BookingStatus
{
    Confirmed = 0,
    Cancelled = 1,
}

/// <summary>A client's consultation in a single slot.</summary>
public sealed class Booking
{
    private Booking()
    {
    }

    private Booking(
        Guid userId,
        int serviceId,
        DateOnly date,
        TimeOnly startTime,
        TimeOnly endTime,
        string fullName,
        string phone,
        string? notes,
        DateTime createdAtUtc)
    {
        Id = Guid.NewGuid();
        UserId = userId;
        ServiceId = serviceId;
        Date = date;
        StartTime = startTime;
        EndTime = endTime;
        FullName = fullName;
        Phone = phone;
        Notes = notes;
        Status = BookingStatus.Confirmed;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public int ServiceId { get; private set; }

    public DateOnly Date { get; private set; }

    public TimeOnly StartTime { get; private set; }

    public TimeOnly EndTime { get; private set; }

    public string FullName { get; private set; } = string.Empty;

    public string Phone { get; private set; } = string.Empty;

    public string? Notes { get; private set; }

    public BookingStatus Status { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime? CancelledAtUtc { get; private set; }

    /// <summary>SQL Server rowversion, used for optimistic concurrency.</summary>
    public byte[] RowVersion { get; private set; } = [];

    public User? User { get; private set; }

    public ServiceOffering? Service { get; private set; }

    public static Booking Create(
        Guid userId,
        int serviceId,
        DateOnly date,
        TimeOnly startTime,
        TimeOnly endTime,
        string fullName,
        string phone,
        string? notes,
        DateTime createdAtUtc)
    {
        if (endTime <= startTime)
        {
            throw new DomainException("End time must be after start time.");
        }

        if (string.IsNullOrWhiteSpace(fullName))
        {
            throw new DomainException("Full name is required.");
        }

        if (string.IsNullOrWhiteSpace(phone))
        {
            throw new DomainException("Phone number is required.");
        }

        return new Booking(
            userId,
            serviceId,
            date,
            startTime,
            endTime,
            fullName.Trim(),
            phone.Trim(),
            string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            createdAtUtc);
    }

    public DateTime StartsAt => Date.ToDateTime(StartTime);

    public bool HasStarted(DateTime localNow) => StartsAt <= localNow;

    public void Cancel(DateTime utcNow, DateTime localNow)
    {
        if (Status == BookingStatus.Cancelled)
        {
            throw new DomainException("This booking is already cancelled.");
        }

        if (HasStarted(localNow))
        {
            throw new DomainException("A booking cannot be cancelled once it has started.");
        }

        Status = BookingStatus.Cancelled;
        CancelledAtUtc = utcNow;
    }
}
