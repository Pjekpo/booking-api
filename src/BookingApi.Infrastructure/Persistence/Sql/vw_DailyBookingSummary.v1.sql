/*
    dbo.vw_DailyBookingSummary

    One row per day that has bookings: totals by status and confirmed revenue.
    Read by GET /api/admin/reports/daily-summary.
*/
CREATE OR ALTER VIEW dbo.vw_DailyBookingSummary
AS
SELECT
    b.[Date] AS BookingDate,
    COUNT(*) AS TotalBookings,
    SUM(CASE WHEN b.[Status] = N'Confirmed' THEN 1 ELSE 0 END) AS ConfirmedBookings,
    SUM(CASE WHEN b.[Status] = N'Cancelled' THEN 1 ELSE 0 END) AS CancelledBookings,
    CAST(SUM(CASE WHEN b.[Status] = N'Confirmed' THEN s.Price ELSE 0 END) AS decimal(10, 2)) AS ConfirmedRevenue
FROM dbo.Bookings AS b
INNER JOIN dbo.Services AS s ON s.Id = b.ServiceId
GROUP BY b.[Date];
