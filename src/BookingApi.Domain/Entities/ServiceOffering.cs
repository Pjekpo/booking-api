namespace BookingApi.Domain.Entities;

/// <summary>A consultancy service a client can book, such as a CQC inspection review.</summary>
public sealed class ServiceOffering
{
    private ServiceOffering()
    {
    }

    public ServiceOffering(string name, string? description, int durationMinutes, decimal price)
    {
        Update(name, description, durationMinutes, price);
        IsActive = true;
    }

    public int Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public int DurationMinutes { get; private set; }

    public decimal Price { get; private set; }

    public bool IsActive { get; private set; }

    public void Update(string name, string? description, int durationMinutes, decimal price)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("Service name is required.");
        }

        if (durationMinutes is < 15 or > 480)
        {
            throw new DomainException("Duration must be between 15 and 480 minutes.");
        }

        if (price < 0)
        {
            throw new DomainException("Price cannot be negative.");
        }

        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        DurationMinutes = durationMinutes;
        Price = price;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
