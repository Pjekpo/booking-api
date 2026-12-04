using BookingApi.Application.Abstractions;
using BookingApi.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BookingApi.Infrastructure.Persistence.Repositories;

internal sealed class UserRepository(BookingDbContext db) : IUserRepository
{
    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        db.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

    public Task<User?> GetByEmailAsync(string normalisedEmail, CancellationToken cancellationToken) =>
        db.Users.FirstOrDefaultAsync(u => u.Email == normalisedEmail, cancellationToken);

    public Task<bool> EmailExistsAsync(string normalisedEmail, CancellationToken cancellationToken) =>
        db.Users.AnyAsync(u => u.Email == normalisedEmail, cancellationToken);

    public void Add(User user) => db.Users.Add(user);
}

internal sealed class ServiceOfferingRepository(BookingDbContext db) : IServiceOfferingRepository
{
    public async Task<IReadOnlyList<ServiceOffering>> ListAsync(bool includeInactive, CancellationToken cancellationToken) =>
        await db.Services
            .AsNoTracking()
            .Where(s => includeInactive || s.IsActive)
            .OrderBy(s => s.Id)
            .ToListAsync(cancellationToken);

    public Task<ServiceOffering?> GetByIdAsync(int id, CancellationToken cancellationToken) =>
        db.Services.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    public Task<bool> NameExistsAsync(string name, int? excludingId, CancellationToken cancellationToken) =>
        db.Services.AnyAsync(s => s.Name == name && (excludingId == null || s.Id != excludingId), cancellationToken);

    public void Add(ServiceOffering service) => db.Services.Add(service);
}

internal sealed class AvailabilityRepository(BookingDbContext db) : IAvailabilityRepository
{
    public async Task<IReadOnlyList<AvailabilityRule>> GetRulesAsync(CancellationToken cancellationToken) =>
        await db.AvailabilityRules.OrderBy(r => r.DayOfWeek).ThenBy(r => r.StartTime).ToListAsync(cancellationToken);

    public void RemoveRules(IEnumerable<AvailabilityRule> rules) => db.AvailabilityRules.RemoveRange(rules);

    public void AddRules(IEnumerable<AvailabilityRule> rules) => db.AvailabilityRules.AddRange(rules);

    public async Task<IReadOnlyList<BlockedDate>> GetBlockedDatesFromAsync(DateOnly from, CancellationToken cancellationToken) =>
        await db.BlockedDates
            .AsNoTracking()
            .Where(b => b.Date >= from)
            .OrderBy(b => b.Date)
            .ToListAsync(cancellationToken);

    public Task<BlockedDate?> GetBlockedDateAsync(int id, CancellationToken cancellationToken) =>
        db.BlockedDates.FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

    public Task<bool> IsDateBlockedAsync(DateOnly date, CancellationToken cancellationToken) =>
        db.BlockedDates.AnyAsync(b => b.Date == date, cancellationToken);

    public void AddBlockedDate(BlockedDate blockedDate) => db.BlockedDates.Add(blockedDate);

    public void RemoveBlockedDate(BlockedDate blockedDate) => db.BlockedDates.Remove(blockedDate);
}

internal sealed class BookingRepository(BookingDbContext db) : IBookingRepository
{
    public Task<Booking?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        db.Bookings.Include(b => b.Service).FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Booking>> ListForUserAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.Bookings
            .AsNoTracking()
            .Include(b => b.Service)
            .Where(b => b.UserId == userId)
            .OrderByDescending(b => b.Date)
            .ThenByDescending(b => b.StartTime)
            .ToListAsync(cancellationToken);

    public void Add(Booking booking) => db.Bookings.Add(booking);
}
