using BookingApi.Application.Contracts;
using BookingApi.Domain.Entities;

namespace BookingApi.Application.Abstractions;

/// <summary>Commits all tracked changes in one transaction.</summary>
public interface IUnitOfWork
{
    /// <exception cref="SlotAlreadyBookedException">The bookings unique index rejected a double booking.</exception>
    /// <exception cref="DuplicateEmailException">The users unique index rejected a duplicate email.</exception>
    /// <exception cref="ConcurrencyConflictException">The row was changed since it was read.</exception>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface IUserRepository
{
    Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<User?> GetByEmailAsync(string normalisedEmail, CancellationToken cancellationToken);

    Task<bool> EmailExistsAsync(string normalisedEmail, CancellationToken cancellationToken);

    void Add(User user);
}

public interface IServiceOfferingRepository
{
    Task<IReadOnlyList<ServiceOffering>> ListAsync(bool includeInactive, CancellationToken cancellationToken);

    Task<ServiceOffering?> GetByIdAsync(int id, CancellationToken cancellationToken);

    Task<bool> NameExistsAsync(string name, int? excludingId, CancellationToken cancellationToken);

    void Add(ServiceOffering service);
}

public interface IAvailabilityRepository
{
    Task<IReadOnlyList<AvailabilityRule>> GetRulesAsync(CancellationToken cancellationToken);

    void RemoveRules(IEnumerable<AvailabilityRule> rules);

    void AddRules(IEnumerable<AvailabilityRule> rules);

    Task<IReadOnlyList<BlockedDate>> GetBlockedDatesFromAsync(DateOnly from, CancellationToken cancellationToken);

    Task<BlockedDate?> GetBlockedDateAsync(int id, CancellationToken cancellationToken);

    Task<bool> IsDateBlockedAsync(DateOnly date, CancellationToken cancellationToken);

    void AddBlockedDate(BlockedDate blockedDate);

    void RemoveBlockedDate(BlockedDate blockedDate);
}

public interface IBookingRepository
{
    /// <summary>Loads a booking with its service.</summary>
    Task<Booking?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Booking>> ListForUserAsync(Guid userId, CancellationToken cancellationToken);

    void Add(Booking booking);
}

/// <summary>Free slot returned by the dbo.usp_GetAvailableSlots stored procedure.</summary>
public sealed record AvailableSlot(DateOnly Date, TimeOnly StartTime, TimeOnly EndTime);

public interface ISlotAvailabilityQuery
{
    /// <summary>Runs the slot availability stored procedure for an inclusive date range.</summary>
    Task<IReadOnlyList<AvailableSlot>> GetAvailableSlotsAsync(
        DateOnly from,
        DateOnly to,
        DateTime localNow,
        CancellationToken cancellationToken);
}

/// <summary>Read models backed by the hand-written T-SQL reporting views.</summary>
public interface IReportingQueries
{
    Task<IReadOnlyList<UpcomingBookingDto>> GetUpcomingBookingsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<DailyBookingSummaryDto>> GetDailySummaryAsync(
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken);
}

public sealed class SlotAlreadyBookedException(Exception innerException)
    : Exception("The slot was booked by another request.", innerException);

public sealed class DuplicateEmailException(Exception innerException)
    : Exception("An account with this email already exists.", innerException);

public sealed class ConcurrencyConflictException(Exception innerException)
    : Exception("The record was changed by another request.", innerException);
