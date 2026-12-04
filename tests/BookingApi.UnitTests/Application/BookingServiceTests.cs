using BookingApi.Application.Abstractions;
using BookingApi.Application.Common;
using BookingApi.Application.Contracts;
using BookingApi.Application.Services;
using BookingApi.Domain.Entities;

namespace BookingApi.UnitTests.Application;

public sealed class BookingServiceTests
{
    private static readonly DateOnly BookingDate = TestData.Today.AddDays(6);
    private static readonly TimeOnly TenAm = new(10, 0);
    private static readonly Guid ClientId = Guid.NewGuid();

    private readonly Mock<IBookingRepository> _bookings = new();
    private readonly Mock<IServiceOfferingRepository> _services = new();
    private readonly Mock<ISlotAvailabilityQuery> _slots = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<IClock> _clock = TestData.Clock();
    private readonly BookingService _sut;

    public BookingServiceTests()
    {
        _services
            .Setup(s => s.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(TestData.Service(id: 1));

        _sut = new BookingService(_bookings.Object, _services.Object, _slots.Object, _unitOfWork.Object, _clock.Object);
    }

    [Fact]
    public async Task CreateAsync_WhenServiceDoesNotExist_ReturnsNotFoundAndSavesNothing()
    {
        var result = await _sut.CreateAsync(ClientId, Request(serviceId: 99), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_WhenServiceIsInactive_ReturnsNotFound()
    {
        _services
            .Setup(s => s.GetByIdAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(TestData.Service(id: 2, name: "Old service", active: false));

        var result = await _sut.CreateAsync(ClientId, Request(serviceId: 2), CancellationToken.None);

        Assert.Equal(ErrorType.NotFound, result.Error.Type);
    }

    [Fact]
    public async Task CreateAsync_WhenSlotIsInThePast_ReturnsValidationErrorWithoutQueryingSlots()
    {
        // Clock says 10:00 today, so 09:00 today has gone.
        var result = await _sut.CreateAsync(
            ClientId,
            Request(date: TestData.Today, startTime: new TimeOnly(9, 0)),
            CancellationToken.None);

        Assert.Equal(Errors.Bookings.SlotInPast, result.Error);
        _slots.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task CreateAsync_WhenSlotIsNotFree_ReturnsConflict()
    {
        SetupFreeSlots(new TimeOnly(9, 0), new TimeOnly(11, 0));

        var result = await _sut.CreateAsync(ClientId, Request(), CancellationToken.None);

        Assert.Equal(Errors.Bookings.SlotUnavailable, result.Error);
        _bookings.Verify(b => b.Add(It.IsAny<Booking>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_AsksTheStoredProcedureForThatDayUsingLocalTime()
    {
        SetupFreeSlots(TenAm);

        await _sut.CreateAsync(ClientId, Request(), CancellationToken.None);

        _slots.Verify(s => s.GetAvailableSlotsAsync(BookingDate, BookingDate, TestData.LocalNow, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_WhenSlotIsFree_AddsConfirmedBookingAndSavesOnce()
    {
        SetupFreeSlots(TenAm);

        var result = await _sut.CreateAsync(ClientId, Request(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("CQC Inspections & Ratings", result.Value.ServiceName);
        Assert.Equal(new TimeOnly(11, 0), result.Value.EndTime);
        Assert.Equal("Confirmed", result.Value.Status);
        _bookings.Verify(
            b => b.Add(It.Is<Booking>(x =>
                x.UserId == ClientId &&
                x.ServiceId == 1 &&
                x.Date == BookingDate &&
                x.StartTime == TenAm &&
                x.Status == BookingStatus.Confirmed)),
            Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_WhenUniqueIndexRejectsTheInsert_ReturnsConflict()
    {
        // Both requests saw the slot as free; the database lets only one through.
        SetupFreeSlots(TenAm);
        _unitOfWork
            .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SlotAlreadyBookedException(new Exception("2601")));

        var result = await _sut.CreateAsync(ClientId, Request(), CancellationToken.None);

        Assert.Equal(Errors.Bookings.SlotUnavailable, result.Error);
    }

    [Fact]
    public async Task CancelAsync_WhenBookingDoesNotExist_ReturnsNotFound()
    {
        var result = await _sut.CancelAsync(Guid.NewGuid(), ClientId, isAdmin: false, CancellationToken.None);

        Assert.Equal(Errors.Bookings.NotFound, result.Error);
    }

    [Fact]
    public async Task CancelAsync_WhenBookingBelongsToAnotherClient_ReturnsNotFound()
    {
        var booking = SetupExistingBooking(ownerId: Guid.NewGuid());

        var result = await _sut.CancelAsync(booking.Id, ClientId, isAdmin: false, CancellationToken.None);

        Assert.Equal(Errors.Bookings.NotFound, result.Error);
        Assert.Equal(BookingStatus.Confirmed, booking.Status);
    }

    [Fact]
    public async Task CancelAsync_WhenAdmin_CanCancelAnyBooking()
    {
        var booking = SetupExistingBooking(ownerId: Guid.NewGuid());

        var result = await _sut.CancelAsync(booking.Id, Guid.NewGuid(), isAdmin: true, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(BookingStatus.Cancelled, booking.Status);
    }

    [Fact]
    public async Task CancelAsync_ByOwner_MarksBookingCancelledAndSaves()
    {
        var booking = SetupExistingBooking(ownerId: ClientId);

        var result = await _sut.CancelAsync(booking.Id, ClientId, isAdmin: false, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(BookingStatus.Cancelled, booking.Status);
        Assert.Equal(TestData.UtcNow, booking.CancelledAtUtc);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CancelAsync_WhenAlreadyCancelled_ReturnsConflict()
    {
        var booking = SetupExistingBooking(ownerId: ClientId);
        booking.Cancel(TestData.UtcNow, TestData.LocalNow);

        var result = await _sut.CancelAsync(booking.Id, ClientId, isAdmin: false, CancellationToken.None);

        Assert.Equal(Errors.Bookings.AlreadyCancelled, result.Error);
    }

    [Fact]
    public async Task CancelAsync_WhenBookingHasStarted_ReturnsValidationError()
    {
        var booking = SetupExistingBooking(ownerId: ClientId, date: TestData.Today, start: new TimeOnly(9, 0));

        var result = await _sut.CancelAsync(booking.Id, ClientId, isAdmin: false, CancellationToken.None);

        Assert.Equal(Errors.Bookings.AlreadyStarted, result.Error);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CancelAsync_WhenRowWasChangedByAnotherRequest_ReturnsConflict()
    {
        var booking = SetupExistingBooking(ownerId: ClientId);
        _unitOfWork
            .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ConcurrencyConflictException(new Exception("rowversion")));

        var result = await _sut.CancelAsync(booking.Id, ClientId, isAdmin: false, CancellationToken.None);

        Assert.Equal(Errors.Bookings.ChangedByAnotherUser, result.Error);
    }

    private static CreateBookingRequest Request(int serviceId = 1, DateOnly? date = null, TimeOnly? startTime = null) =>
        new()
        {
            ServiceId = serviceId,
            Date = date ?? BookingDate,
            StartTime = startTime ?? TenAm,
            FullName = "Jane Doe",
            Phone = "07123456789",
            Notes = "Preparing for a CQC visit",
        };

    private void SetupFreeSlots(params TimeOnly[] starts) =>
        _slots
            .Setup(s => s.GetAvailableSlotsAsync(BookingDate, BookingDate, It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(starts.Select(t => new AvailableSlot(BookingDate, t, t.AddHours(1))).ToList());

    private Booking SetupExistingBooking(Guid ownerId, DateOnly? date = null, TimeOnly? start = null)
    {
        var booking = TestData.Booking(ownerId, date ?? BookingDate, start ?? TenAm);
        _bookings.Setup(b => b.GetByIdAsync(booking.Id, It.IsAny<CancellationToken>())).ReturnsAsync(booking);
        return booking;
    }
}
