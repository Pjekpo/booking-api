namespace BookingApi.Infrastructure.Persistence.Sql;

/// <summary>
/// Loads the hand-written T-SQL files embedded in this assembly.
/// Scripts are versioned (.v1, .v2, ...) and never edited once a migration uses them:
/// to change a view or procedure, add a new version and a new migration that applies it.
/// </summary>
public static class SqlScripts
{
    public const string GetAvailableSlotsV1 = "usp_GetAvailableSlots.v1.sql";
    public const string UpcomingBookingsViewV1 = "vw_UpcomingBookings.v1.sql";
    public const string DailyBookingSummaryViewV1 = "vw_DailyBookingSummary.v1.sql";

    public static string Load(string fileName)
    {
        var assembly = typeof(SqlScripts).Assembly;
        var resourceName = $"{typeof(SqlScripts).Namespace}.{fileName}";

        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded SQL script '{resourceName}' was not found.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
