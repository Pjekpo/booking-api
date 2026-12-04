using BookingApi.Infrastructure.Persistence.Sql;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookingApi.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Adds the hand-written T-SQL objects: the two reporting views and the slot
    /// availability stored procedure. The SQL lives in Persistence/Sql as versioned files.
    /// </summary>
    public partial class AddReportingViewsAndSlotProcedure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlScripts.Load(SqlScripts.UpcomingBookingsViewV1));
            migrationBuilder.Sql(SqlScripts.Load(SqlScripts.DailyBookingSummaryViewV1));
            migrationBuilder.Sql(SqlScripts.Load(SqlScripts.GetAvailableSlotsV1));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS dbo.usp_GetAvailableSlots;");
            migrationBuilder.Sql("DROP VIEW IF EXISTS dbo.vw_DailyBookingSummary;");
            migrationBuilder.Sql("DROP VIEW IF EXISTS dbo.vw_UpcomingBookings;");
        }
    }
}
