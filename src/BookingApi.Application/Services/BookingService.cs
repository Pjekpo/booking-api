using BookingApi.Application.Abstractions;
using BookingApi.Application.Common;
using BookingApi.Application.Contracts;
using BookingApi.Domain.Entities;

namespace BookingApi.Application.Services;

public interface IBookingService
{
    Task<Result<BookingDto>> CreateAsync(Guid userId, CreateBookingRequest request, CancellationToken cancellationToken);

    Task<Result<BookingDto>> GetAsync(Guid bookingId, Guid userId, bool isAdmin, CancellationToken cancellationToken);

    Task<IReadOnlyList<BookingDto>> ListMineAsync(Guid userId, CancellationToken cancellationToken);

    Task<Result> CancelAsync(Guid bookingId, Guid userId, bool isAdmin, CancellationToken cancellationToken);
}

public sealed class BookingService(
    IBookingRepository bookings,
    IServiceOfferingRepository services,
    ISlotAvailabilityQuery slotQuery,
    IUnitOfWork unitOfWork,
    IClock clock) : IBookingService
{
    public async Task<Result<BookingDto>> CreateAsync(
        Guid userId,
        CreateBookingRequest request,
        CancellationToken cancellationToken)
    {
        var service = await services.GetByIdAsync(request.ServiceId, cancellationToken);
        if (service is null || !service.IsActive)
        {
            return Errors.Services.NotFound(request.ServiceId);
        }

        var date = request.Date!.Value;
        var startTime = request.StartTime!.Value;
        var localNow = clock.LocalNow;

        if (date.ToDateTime(startTime) <= localNow)
        {
            return Errors.Bookings.SlotInPast;
        }

        // Ask the stored procedure which slots are free that day, so the API and the
        // availability calendar always agree on what can be booked.
        var freeSlots = await slotQuery.GetAvailableSlotsAsync(date, date, localNow, cancellationToken);
        var slot = freeSlots.FirstOrDefault(s => s.StartTime == startTime);
        if (slot is null)
        {
            return Errors.Bookings.SlotUnavailable;
        }

        var booking = Booking.Create(
            userId,
            service.Id,
            date,
            slot.StartTime,
            slot.EndTime,
            request.FullName,
            request.Phone,
            request.Notes,
            clock.UtcNow);

        bookings.Add(booking);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (SlotAlreadyBookedException)
        {
            // Two people raced for the same slot; the unique index let only one through.
            return Errors.Bookings.SlotUnavailable;
        }

        return booking.ToDto(service.Name);
    }

    public async Task<Result<BookingDto>> GetAsync(
        Guid bookingId,
        Guid userId,
        bool isAdmin,
        CancellationToken cancellationToken)
    {
        var booking = await bookings.GetByIdAsync(bookingId, cancellationToken);

        // Another client's booking is reported as not found, so ids cannot be probed.
        if (booking is null || (booking.UserId != userId && !isAdmin))
        {
            return Errors.Bookings.NotFound;
        }

        return booking.ToDto(booking.Service?.Name ?? string.Empty);
    }

    public async Task<IReadOnlyList<BookingDto>> ListMineAsync(Guid userId, CancellationToken cancellationToken)
    {
        var mine = await bookings.ListForUserAsync(userId, cancellationToken);
        return mine.Select(b => b.ToDto(b.Service?.Name ?? string.Empty)).ToList();
    }

    public async Task<Result> CancelAsync(
        Guid bookingId,
        Guid userId,
        bool isAdmin,
        CancellationToken cancellationToken)
    {
        var booking = await bookings.GetByIdAsync(bookingId, cancellationToken);
        if (booking is null || (booking.UserId != userId && !isAdmin))
        {
            return Errors.Bookings.NotFound;
        }

        if (booking.Status == BookingStatus.Cancelled)
        {
            return Errors.Bookings.AlreadyCancelled;
        }

        var localNow = clock.LocalNow;
        if (booking.HasStarted(localNow))
        {
            return Errors.Bookings.AlreadyStarted;
        }

        booking.Cancel(clock.UtcNow, localNow);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return Errors.Bookings.ChangedByAnotherUser;
        }

        return Result.Success();
    }
}
