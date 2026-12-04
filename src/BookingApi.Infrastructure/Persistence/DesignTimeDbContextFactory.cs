using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BookingApi.Infrastructure.Persistence;

/// <summary>
/// Lets the dotnet-ef tool create the DbContext for migrations without starting the API.
/// Creating migrations and bundles does not open a connection; applying them uses
/// the connection string passed on the command line.
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<BookingDbContext>
{
    public BookingDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__BookingDb")
            ?? "Server=localhost,1433;Database=BookingDb;User Id=sa;Password=BookingApi_Dev_Pa55word!;TrustServerCertificate=True";

        var options = new DbContextOptionsBuilder<BookingDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new BookingDbContext(options);
    }
}
