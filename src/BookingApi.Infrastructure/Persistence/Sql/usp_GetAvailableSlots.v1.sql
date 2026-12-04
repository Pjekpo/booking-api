/*
    dbo.usp_GetAvailableSlots

    Expands the weekly availability rules into concrete slots for every date in
    @FromDate..@ToDate (inclusive), then removes:
      - whole days in dbo.BlockedDates
      - slots that overlap a confirmed booking
      - slots that start at or before @Now (the business's local time)

    Returns one row per free slot: SlotDate, StartTime, EndTime.
    Set based: a tally of numbers replaces loops and recursive CTEs.
*/
CREATE OR ALTER PROCEDURE dbo.usp_GetAvailableSlots
    @FromDate date,
    @ToDate   date,
    @Now      datetime2(0)
AS
BEGIN
    SET NOCOUNT ON;

    IF @FromDate IS NULL OR @ToDate IS NULL OR @Now IS NULL
        THROW 50000, 'All parameters are required.', 1;

    IF @ToDate < @FromDate
        THROW 50001, '@ToDate must be on or after @FromDate.', 1;

    IF DATEDIFF(DAY, @FromDate, @ToDate) > 92
        THROW 50002, 'The date range cannot be longer than 93 days.', 1;

    WITH Numbers AS
    (
        -- 0..1439: enough for 93 days, and for one-minute slots across a whole day.
        SELECT TOP (1440) CAST(ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) - 1 AS int) AS N
        FROM sys.all_objects AS a
        CROSS JOIN sys.all_objects AS b
    ),
    Days AS
    (
        SELECT
            DATEADD(DAY, n.N, @FromDate) AS SlotDate,
            -- 7 Jan 1900 was a Sunday, so this gives 0 = Sunday ... 6 = Saturday
            -- (the same numbering as .NET's DayOfWeek) whatever the server's DATEFIRST is.
            DATEDIFF(DAY, '19000107', DATEADD(DAY, n.N, @FromDate)) % 7 AS DayOfWeekNumber
        FROM Numbers AS n
        WHERE n.N <= DATEDIFF(DAY, @FromDate, @ToDate)
    ),
    CandidateSlots AS
    (
        SELECT
            d.SlotDate,
            DATEADD(MINUTE, n.N * r.SlotLengthMinutes, r.StartTime)       AS StartTime,
            DATEADD(MINUTE, (n.N + 1) * r.SlotLengthMinutes, r.StartTime) AS EndTime
        FROM Days AS d
        INNER JOIN dbo.AvailabilityRules AS r
            ON r.DayOfWeek = d.DayOfWeekNumber
        INNER JOIN Numbers AS n
            ON n.N < DATEDIFF(MINUTE, r.StartTime, r.EndTime) / r.SlotLengthMinutes
    )
    SELECT
        c.SlotDate,
        CAST(c.StartTime AS time(0)) AS StartTime,
        CAST(c.EndTime AS time(0))   AS EndTime
    FROM CandidateSlots AS c
    WHERE NOT EXISTS
        (
            SELECT 1
            FROM dbo.BlockedDates AS bd
            WHERE bd.[Date] = c.SlotDate
        )
      AND NOT EXISTS
        (
            SELECT 1
            FROM dbo.Bookings AS bk
            WHERE bk.[Date] = c.SlotDate
              AND bk.[Status] = N'Confirmed'
              AND bk.StartTime < c.EndTime
              AND bk.EndTime > c.StartTime
        )
      AND DATEADD(SECOND, DATEDIFF(SECOND, CAST('00:00' AS time(0)), c.StartTime), CAST(c.SlotDate AS datetime2(0))) > @Now
    ORDER BY c.SlotDate, c.StartTime;
END
