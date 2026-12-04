using BookingApi.Domain.Entities;
using BookingApi.Infrastructure.Persistence.ReadModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BookingApi.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public const string UniqueEmailIndexName = "UX_Users_Email";

    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).ValueGeneratedNever();
        builder.Property(u => u.Email).HasMaxLength(256).IsRequired();
        builder.Property(u => u.FullName).HasMaxLength(120).IsRequired();
        builder.Property(u => u.PasswordHash).HasMaxLength(500).IsRequired();
        builder.Property(u => u.Role).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(u => u.CreatedAtUtc).HasPrecision(0);
        builder.HasIndex(u => u.Email).IsUnique().HasDatabaseName(UniqueEmailIndexName);
    }
}

internal sealed class ServiceOfferingConfiguration : IEntityTypeConfiguration<ServiceOffering>
{
    public void Configure(EntityTypeBuilder<ServiceOffering> builder)
    {
        builder.ToTable("Services");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Name).HasMaxLength(120).IsRequired();
        builder.Property(s => s.Description).HasMaxLength(500);
        builder.Property(s => s.Price).HasPrecision(10, 2);
        builder.HasIndex(s => s.Name).IsUnique().HasDatabaseName("UX_Services_Name");
        builder.HasData(SeedData.Services);
    }
}

internal sealed class AvailabilityRuleConfiguration : IEntityTypeConfiguration<AvailabilityRule>
{
    public void Configure(EntityTypeBuilder<AvailabilityRule> builder)
    {
        builder.ToTable("AvailabilityRules", table =>
        {
            table.HasCheckConstraint("CK_AvailabilityRules_DayOfWeek", "[DayOfWeek] BETWEEN 0 AND 6");
            table.HasCheckConstraint("CK_AvailabilityRules_TimeWindow", "[EndTime] > [StartTime]");
            table.HasCheckConstraint("CK_AvailabilityRules_SlotLength", "[SlotLengthMinutes] BETWEEN 15 AND 240");
        });
        builder.HasKey(r => r.Id);

        // Stored as 0 (Sunday) to 6 (Saturday), the same numbering the stored procedure uses.
        builder.Property(r => r.DayOfWeek).HasConversion<int>();
        builder.Property(r => r.StartTime).HasPrecision(0);
        builder.Property(r => r.EndTime).HasPrecision(0);
        builder.HasIndex(r => r.DayOfWeek).HasDatabaseName("IX_AvailabilityRules_DayOfWeek");
        builder.HasData(SeedData.AvailabilityRules);
    }
}

internal sealed class BlockedDateConfiguration : IEntityTypeConfiguration<BlockedDate>
{
    public void Configure(EntityTypeBuilder<BlockedDate> builder)
    {
        builder.ToTable("BlockedDates");
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Reason).HasMaxLength(200);
        builder.HasIndex(b => b.Date).IsUnique().HasDatabaseName("UX_BlockedDates_Date");
    }
}

internal sealed class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    /// <summary>
    /// Only one confirmed booking per slot. The filter lets a cancelled slot be booked again.
    /// This is the last line of defence against double booking when two requests race.
    /// </summary>
    public const string UniqueSlotIndexName = "UX_Bookings_Date_StartTime_Confirmed";

    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.ToTable("Bookings", table =>
            table.HasCheckConstraint("CK_Bookings_TimeRange", "[EndTime] > [StartTime]"));
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).ValueGeneratedNever();
        builder.Property(b => b.StartTime).HasPrecision(0);
        builder.Property(b => b.EndTime).HasPrecision(0);
        builder.Property(b => b.FullName).HasMaxLength(120).IsRequired();
        builder.Property(b => b.Phone).HasMaxLength(30).IsRequired();
        builder.Property(b => b.Notes).HasMaxLength(2000);
        builder.Property(b => b.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(b => b.CreatedAtUtc).HasPrecision(0);
        builder.Property(b => b.CancelledAtUtc).HasPrecision(0);
        builder.Property(b => b.RowVersion).IsRowVersion();
        builder.Ignore(b => b.StartsAt);

        builder.HasOne(b => b.User)
            .WithMany()
            .HasForeignKey(b => b.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(b => b.Service)
            .WithMany()
            .HasForeignKey(b => b.ServiceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(b => new { b.Date, b.StartTime })
            .IsUnique()
            .HasFilter("[Status] = N'Confirmed'")
            .HasDatabaseName(UniqueSlotIndexName);

        // Covers the stored procedure's "is this slot taken?" lookup.
        builder.HasIndex(b => new { b.Date, b.Status })
            .IncludeProperties(b => new { b.StartTime, b.EndTime })
            .HasDatabaseName("IX_Bookings_Date_Status");
    }
}

internal sealed class UpcomingBookingRowConfiguration : IEntityTypeConfiguration<UpcomingBookingRow>
{
    public void Configure(EntityTypeBuilder<UpcomingBookingRow> builder)
    {
        builder.HasNoKey();
        builder.ToView("vw_UpcomingBookings");
    }
}

internal sealed class DailyBookingSummaryRowConfiguration : IEntityTypeConfiguration<DailyBookingSummaryRow>
{
    public void Configure(EntityTypeBuilder<DailyBookingSummaryRow> builder)
    {
        builder.HasNoKey();
        builder.ToView("vw_DailyBookingSummary");
        builder.Property(r => r.ConfirmedRevenue).HasPrecision(10, 2);
    }
}
