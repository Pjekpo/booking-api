using System.Reflection;
using BookingApi.Application.Abstractions;
using BookingApi.Domain.Entities;

namespace BookingApi.UnitTests;

/// <summary>Builders for entities in a known state.</summary>
internal static class TestData
{
    public static readonly DateTime UtcNow = new(2026, 12, 4, 10, 0, 0, DateTimeKind.Utc);

    // UK is on GMT in December, so local time equals UTC here.
    public static readonly DateTime LocalNow = new(2026, 12, 4, 10, 0, 0);

    public static readonly DateOnly Today = DateOnly.FromDateTime(LocalNow);

    public static Mock<IClock> Clock()
    {
        var clock = new Mock<IClock>();
        clock.SetupGet(c => c.UtcNow).Returns(UtcNow);
        clock.SetupGet(c => c.LocalNow).Returns(LocalNow);
        return clock;
    }

    public static ServiceOffering Service(int id = 1, string name = "CQC Inspections & Ratings", bool active = true)
    {
        var service = new ServiceOffering(name, null, 60, 150m);
        SetId(service, id);
        if (!active)
        {
            service.Deactivate();
        }

        return service;
    }

    public static Booking Booking(Guid userId, DateOnly date, TimeOnly start, int serviceId = 1) =>
        BookingApi.Domain.Entities.Booking.Create(
            userId,
            serviceId,
            date,
            start,
            start.AddHours(1),
            "Jane Doe",
            "07123456789",
            null,
            UtcNow.AddDays(-1));

    public static User Client(string email = "jane@example.com")
    {
        var user = new User(email, "Jane Doe", UserRole.Client, UtcNow);
        user.SetPasswordHash("stored-hash");
        return user;
    }

    private static void SetId<T>(T entity, int id) =>
        typeof(T).GetProperty("Id", BindingFlags.Public | BindingFlags.Instance)!.SetValue(entity, id);
}
