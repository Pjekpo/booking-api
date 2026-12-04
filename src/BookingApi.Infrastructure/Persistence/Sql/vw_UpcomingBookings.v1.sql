/*
    dbo.vw_UpcomingBookings

    Confirmed bookings from today (UK date) onwards, with the service and client details
    the coach needs for the day. Read by GET /api/admin/bookings/upcoming.
*/
CREATE OR ALTER VIEW dbo.vw_UpcomingBookings
AS
SELECT
    b.Id          AS BookingId,
    b.[Date]      AS BookingDate,
    b.StartTime,
    b.EndTime,
    s.[Name]      AS ServiceName,
    b.FullName    AS ClientName,
    u.Email       AS ClientEmail,
    b.Phone,
    b.Notes
FROM dbo.Bookings AS b
INNER JOIN dbo.Services AS s ON s.Id = b.ServiceId
INNER JOIN dbo.Users    AS u ON u.Id = b.UserId
WHERE b.[Status] = N'Confirmed'
  AND b.[Date] >= CAST(SYSUTCDATETIME() AT TIME ZONE 'UTC' AT TIME ZONE 'GMT Standard Time' AS date);
