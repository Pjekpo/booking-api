using BookingApi.Application.Abstractions;
using BookingApi.Infrastructure.Persistence.Configurations;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace BookingApi.Infrastructure.Persistence;

/// <summary>
/// Saves changes and turns SQL Server errors the application cares about into
/// application-level exceptions, so services never reference EF Core or SqlClient.
/// </summary>
internal sealed class UnitOfWork(BookingDbContext db) : IUnitOfWork
{
    // SQL Server error numbers for "duplicate key in unique index" and "unique constraint violation".
    private const int DuplicateKeyInUniqueIndex = 2601;
    private const int UniqueConstraintViolation = 2627;

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyConflictException(ex);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex, BookingConfiguration.UniqueSlotIndexName))
        {
            throw new SlotAlreadyBookedException(ex);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex, UserConfiguration.UniqueEmailIndexName))
        {
            throw new DuplicateEmailException(ex);
        }
    }

    private static bool IsUniqueViolation(DbUpdateException exception, string indexName) =>
        exception.InnerException is SqlException { Number: DuplicateKeyInUniqueIndex or UniqueConstraintViolation } sql
        && sql.Message.Contains(indexName, StringComparison.OrdinalIgnoreCase);
}
