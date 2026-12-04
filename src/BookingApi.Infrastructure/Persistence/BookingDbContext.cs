using BookingApi.Domain.Entities;
using BookingApi.Infrastructure.Persistence.ReadModels;
using Microsoft.EntityFrameworkCore;

namespace BookingApi.Infrastructure.Persistence;

public sealed class BookingDbContext(DbContextOptions<BookingDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<ServiceOffering> Services => Set<ServiceOffering>();

    public DbSet<AvailabilityRule> AvailabilityRules => Set<AvailabilityRule>();

    public DbSet<BlockedDate> BlockedDates => Set<BlockedDate>();

    public DbSet<Booking> Bookings => Set<Booking>();

    /// <summary>Backed by the dbo.vw_UpcomingBookings view (read only).</summary>
    public DbSet<UpcomingBookingRow> UpcomingBookings => Set<UpcomingBookingRow>();

    /// <summary>Backed by the dbo.vw_DailyBookingSummary view (read only).</summary>
    public DbSet<DailyBookingSummaryRow> DailyBookingSummaries => Set<DailyBookingSummaryRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("dbo");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BookingDbContext).Assembly);
    }
}
