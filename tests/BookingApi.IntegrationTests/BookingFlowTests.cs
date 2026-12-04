using System.Net;
using System.Net.Http.Json;
using BookingApi.Application.Contracts;

namespace BookingApi.IntegrationTests;

/// <summary>
/// End-to-end tests through HTTP, EF Core and SQL Server. Each test books on its own
/// date so tests stay independent while sharing one database.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class BookingFlowTests(ApiFixture fixture)
{
    private static readonly TimeOnly TenAm = new(10, 0);

    [Fact]
    public async Task Services_AreSeededFromTheCoach4ImprovementSite()
    {
        using var client = fixture.CreateClient();

        var services = await client.GetFromJsonAsync<List<ServiceDto>>("/api/services", ApiFixture.Json);

        Assert.Equal(10, services!.Count);
        Assert.Contains(services, s => s.Name == "CQC Inspections & Ratings" && s.Price == 150m);
    }

    [Fact]
    public async Task Availability_ForAFutureDay_ReturnsNineHourlySlotsFromTheStoredProcedure()
    {
        var date = ApiFixture.UkToday.AddDays(20);

        var day = await GetDayAsync(date);

        Assert.Equal(9, day.Slots.Count);
        Assert.Equal(new TimeOnly(9, 0), day.Slots[0].StartTime);
        Assert.Equal(new TimeOnly(18, 0), day.Slots[^1].EndTime);
    }

    [Fact]
    public async Task Availability_WithAnInvalidRange_Returns400()
    {
        using var client = fixture.CreateClient();
        var from = ApiFixture.UkToday.AddDays(5);

        var response = await client.GetAsync($"/api/availability?from={from:yyyy-MM-dd}&to={from.AddDays(-1):yyyy-MM-dd}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateBooking_RemovesTheSlotFromAvailability()
    {
        var date = ApiFixture.UkToday.AddDays(21);
        using var client = fixture.CreateClient(await fixture.RegisterClientAsync());

        var response = await client.PostAsJsonAsync("/api/bookings", Booking(date, TenAm), ApiFixture.Json);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var booking = await response.Content.ReadFromJsonAsync<BookingDto>(ApiFixture.Json);
        Assert.Equal(new TimeOnly(11, 0), booking!.EndTime);
        Assert.Equal("Confirmed", booking.Status);

        var day = await GetDayAsync(date);
        Assert.Equal(8, day.Slots.Count);
        Assert.DoesNotContain(day.Slots, s => s.StartTime == TenAm);
    }

    [Fact]
    public async Task CreateBooking_ForATakenSlot_Returns409()
    {
        var date = ApiFixture.UkToday.AddDays(22);
        using var first = fixture.CreateClient(await fixture.RegisterClientAsync());
        using var second = fixture.CreateClient(await fixture.RegisterClientAsync());

        var firstResponse = await first.PostAsJsonAsync("/api/bookings", Booking(date, TenAm), ApiFixture.Json);
        var secondResponse = await second.PostAsJsonAsync("/api/bookings", Booking(date, TenAm), ApiFixture.Json);

        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, secondResponse.StatusCode);
    }

    [Fact]
    public async Task CreateBooking_WhenManyRequestsRaceForOneSlot_ExactlyOneWins()
    {
        // All requests can pass the availability check before any insert lands.
        // The filtered unique index makes sure only one booking is stored.
        var date = ApiFixture.UkToday.AddDays(23);
        var tokens = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => fixture.RegisterClientAsync()));
        var clients = tokens.Select(t => fixture.CreateClient(t)).ToList();

        var responses = await Task.WhenAll(clients.Select(c =>
            c.PostAsJsonAsync("/api/bookings", Booking(date, TenAm), ApiFixture.Json)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.Created), r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        clients.ForEach(c => c.Dispose());
    }

    [Fact]
    public async Task CancelBooking_FreesTheSlotSoItCanBeBookedAgain()
    {
        var date = ApiFixture.UkToday.AddDays(24);
        using var owner = fixture.CreateClient(await fixture.RegisterClientAsync());
        var created = await owner.PostAsJsonAsync("/api/bookings", Booking(date, TenAm), ApiFixture.Json);
        var booking = await created.Content.ReadFromJsonAsync<BookingDto>(ApiFixture.Json);

        var cancel = await owner.PostAsync($"/api/bookings/{booking!.Id}/cancel", content: null);

        Assert.Equal(HttpStatusCode.NoContent, cancel.StatusCode);
        Assert.Contains((await GetDayAsync(date)).Slots, s => s.StartTime == TenAm);

        using var someoneElse = fixture.CreateClient(await fixture.RegisterClientAsync());
        var rebook = await someoneElse.PostAsJsonAsync("/api/bookings", Booking(date, TenAm), ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Created, rebook.StatusCode);
    }

    [Fact]
    public async Task CancelBooking_ByAnotherClient_Returns404()
    {
        var date = ApiFixture.UkToday.AddDays(25);
        using var owner = fixture.CreateClient(await fixture.RegisterClientAsync());
        var created = await owner.PostAsJsonAsync("/api/bookings", Booking(date, TenAm), ApiFixture.Json);
        var booking = await created.Content.ReadFromJsonAsync<BookingDto>(ApiFixture.Json);

        using var intruder = fixture.CreateClient(await fixture.RegisterClientAsync());
        var response = await intruder.PostAsync($"/api/bookings/{booking!.Id}/cancel", content: null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task BlockedDate_HasNoAvailabilityUntilUnblocked()
    {
        var date = ApiFixture.UkToday.AddDays(26);
        using var admin = fixture.CreateClient(await fixture.AdminTokenAsync());

        var block = await admin.PostAsJsonAsync("/api/admin/blocked-dates", new { date, reason = "Training day" }, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Created, block.StatusCode);
        Assert.Empty((await GetDayAsync(date)).Slots);

        var blocked = await block.Content.ReadFromJsonAsync<BlockedDateDto>(ApiFixture.Json);
        var unblock = await admin.DeleteAsync($"/api/admin/blocked-dates/{blocked!.Id}");
        Assert.Equal(HttpStatusCode.NoContent, unblock.StatusCode);
        Assert.Equal(9, (await GetDayAsync(date)).Slots.Count);
    }

    [Fact]
    public async Task AdminReports_ReadFromTheSqlViews()
    {
        var date = ApiFixture.UkToday.AddDays(27);
        using var clientApi = fixture.CreateClient(await fixture.RegisterClientAsync());
        var created = await clientApi.PostAsJsonAsync("/api/bookings", Booking(date, new TimeOnly(14, 0)), ApiFixture.Json);
        var booking = await created.Content.ReadFromJsonAsync<BookingDto>(ApiFixture.Json);
        using var admin = fixture.CreateClient(await fixture.AdminTokenAsync());

        var upcoming = await admin.GetFromJsonAsync<List<UpcomingBookingDto>>("/api/admin/bookings/upcoming", ApiFixture.Json);
        var summary = await admin.GetFromJsonAsync<List<DailyBookingSummaryDto>>(
            $"/api/admin/reports/daily-summary?from={date:yyyy-MM-dd}&to={date:yyyy-MM-dd}", ApiFixture.Json);

        var row = Assert.Single(upcoming!, u => u.BookingId == booking!.Id);
        Assert.Equal("CQC Inspections & Ratings", row.ServiceName);
        var day = Assert.Single(summary!);
        Assert.Equal(1, day.ConfirmedBookings);
        Assert.Equal(150m, day.ConfirmedRevenue);
    }

    [Fact]
    public async Task Bookings_RequireSignIn()
    {
        using var anonymous = fixture.CreateClient();

        var response = await anonymous.PostAsJsonAsync("/api/bookings", Booking(ApiFixture.UkToday.AddDays(28), TenAm), ApiFixture.Json);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AdminEndpoints_RejectClients()
    {
        using var client = fixture.CreateClient(await fixture.RegisterClientAsync());

        var response = await client.GetAsync("/api/admin/bookings/upcoming");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Login_WithWrongPassword_Returns401()
    {
        using var client = fixture.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new { email = ApiFixture.AdminEmail, password = "not-the-password" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<AvailabilityDayDto> GetDayAsync(DateOnly date)
    {
        using var client = fixture.CreateClient();
        var days = await client.GetFromJsonAsync<List<AvailabilityDayDto>>(
            $"/api/availability?from={date:yyyy-MM-dd}&to={date:yyyy-MM-dd}", ApiFixture.Json);
        return Assert.Single(days!);
    }

    private static object Booking(DateOnly date, TimeOnly start) => new
    {
        serviceId = 1,
        date,
        startTime = start,
        fullName = "Integration Client",
        phone = "07123456789",
        notes = "Booked by an integration test",
    };
}
