namespace BookingApi.Infrastructure.Persistence;

/// <summary>
/// Reference data inserted by the initial migration. The services are the ones offered on
/// coach4improvement.co.uk, at the £150 consultation fee shown in its booking form.
/// The working hours match the live site: every day, hourly slots from 09:00 to 17:00.
/// </summary>
internal static class SeedData
{
    private static readonly string[] ServiceNames =
    [
        "CQC Inspections & Ratings",
        "Registration Forms for CQC",
        "Medicines Optimisation Audits",
        "Health & Safety / IPC Audits",
        "Safeguarding Reviews",
        "Deprivation of Liberty Safeguards",
        "Recruitment Processes",
        "Crisis Turnaround Package",
        "Monthly Consultancy Subscription",
        "Other",
    ];

    public static object[] Services =>
        ServiceNames
            .Select((name, index) => (object)new
            {
                Id = index + 1,
                Name = name,
                Description = (string?)null,
                DurationMinutes = 60,
                Price = 150.00m,
                IsActive = true,
            })
            .ToArray();

    public static object[] AvailabilityRules =>
        Enumerable.Range(0, 7)
            .Select(day => (object)new
            {
                Id = day + 1,
                DayOfWeek = (DayOfWeek)day,
                StartTime = new TimeOnly(9, 0),
                EndTime = new TimeOnly(18, 0),
                SlotLengthMinutes = 60,
            })
            .ToArray();
}
