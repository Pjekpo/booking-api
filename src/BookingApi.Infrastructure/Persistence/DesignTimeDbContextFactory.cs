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

        // The migrations bundle uses this factory in the pipeline. The free Azure SQL tier pauses
        // when idle and rejects connections while it resumes, so retry for up to a few minutes.
        var options = new DbContextOptionsBuilder<BookingDbContext>()
            .UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(
                maxRetryCount: 8,
                maxRetryDelay: TimeSpan.FromSeconds(30),
                errorNumbersToAdd: null))
            .Options;

        return new BookingDbContext(options);
    }
}
