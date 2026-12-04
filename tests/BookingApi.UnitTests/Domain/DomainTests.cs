using BookingApi.Domain;
using BookingApi.Domain.Entities;

namespace BookingApi.UnitTests.Domain;

public sealed class BookingTests
{
    [Fact]
    public void Create_TrimsInputAndStartsConfirmed()
    {
        var booking = Booking.Create(
            Guid.NewGuid(), 1, new DateOnly(2026, 12, 10), new TimeOnly(10, 0), new TimeOnly(11, 0),
            "  Jane Doe ", " 07123456789 ", "   ", TestData.UtcNow);

        Assert.Equal("Jane Doe", booking.FullName);
        Assert.Equal("07123456789", booking.Phone);
        Assert.Null(booking.Notes);
        Assert.Equal(BookingStatus.Confirmed, booking.Status);
    }

    [Fact]
    public void Create_WhenEndIsNotAfterStart_Throws()
    {
        Assert.Throws<DomainException>(() => Booking.Create(
            Guid.NewGuid(), 1, new DateOnly(2026, 12, 10), new TimeOnly(11, 0), new TimeOnly(11, 0),
            "Jane Doe", "07123456789", null, TestData.UtcNow));
    }

    [Fact]
    public void Cancel_Twice_Throws()
    {
        var booking = TestData.Booking(Guid.NewGuid(), TestData.Today.AddDays(2), new TimeOnly(10, 0));
        booking.Cancel(TestData.UtcNow, TestData.LocalNow);

        Assert.Throws<DomainException>(() => booking.Cancel(TestData.UtcNow, TestData.LocalNow));
    }

    [Fact]
    public void Cancel_AfterTheBookingHasStarted_Throws()
    {
        var booking = TestData.Booking(Guid.NewGuid(), TestData.Today, new TimeOnly(9, 0));

        Assert.Throws<DomainException>(() => booking.Cancel(TestData.UtcNow, TestData.LocalNow));
    }
}

public sealed class AvailabilityRuleTests
{
    [Fact]
    public void Constructor_AcceptsANormalWorkingDay()
    {
        var rule = new AvailabilityRule(DayOfWeek.Monday, new TimeOnly(9, 0), new TimeOnly(17, 0), 60);

        Assert.Equal(60, rule.SlotLengthMinutes);
    }

    [Theory]
    [InlineData(9, 9, 60)]   // empty window
    [InlineData(17, 9, 60)]  // ends before it starts
    [InlineData(9, 10, 10)]  // slot shorter than 15 minutes
    [InlineData(9, 10, 90)]  // slot longer than the window
    public void Constructor_RejectsInvalidWindows(int startHour, int endHour, int slotMinutes)
    {
        Assert.Throws<DomainException>(() =>
            new AvailabilityRule(DayOfWeek.Monday, new TimeOnly(startHour, 0), new TimeOnly(endHour, 0), slotMinutes));
    }

    [Fact]
    public void Overlaps_IsTrueOnlyForTheSameDayAndIntersectingTimes()
    {
        var morning = new AvailabilityRule(DayOfWeek.Monday, new TimeOnly(9, 0), new TimeOnly(12, 0), 60);
        var lunch = new AvailabilityRule(DayOfWeek.Monday, new TimeOnly(11, 0), new TimeOnly(14, 0), 60);
        var afternoon = new AvailabilityRule(DayOfWeek.Monday, new TimeOnly(12, 0), new TimeOnly(17, 0), 60);
        var tuesday = new AvailabilityRule(DayOfWeek.Tuesday, new TimeOnly(9, 0), new TimeOnly(12, 0), 60);

        Assert.True(morning.Overlaps(lunch));
        Assert.False(morning.Overlaps(afternoon));
        Assert.False(morning.Overlaps(tuesday));
    }
}

public sealed class UserTests
{
    [Fact]
    public void Constructor_NormalisesEmail()
    {
        var user = new User("  Jane.Doe@Example.COM ", "Jane Doe", UserRole.Client, TestData.UtcNow);

        Assert.Equal("jane.doe@example.com", user.Email);
    }
}
