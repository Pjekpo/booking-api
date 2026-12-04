using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace BookingApi.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "dbo");

            migrationBuilder.CreateTable(
                name: "AvailabilityRules",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DayOfWeek = table.Column<int>(type: "int", nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "time(0)", precision: 0, nullable: false),
                    EndTime = table.Column<TimeOnly>(type: "time(0)", precision: 0, nullable: false),
                    SlotLengthMinutes = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AvailabilityRules", x => x.Id);
                    table.CheckConstraint("CK_AvailabilityRules_DayOfWeek", "[DayOfWeek] BETWEEN 0 AND 6");
                    table.CheckConstraint("CK_AvailabilityRules_SlotLength", "[SlotLengthMinutes] BETWEEN 15 AND 240");
                    table.CheckConstraint("CK_AvailabilityRules_TimeWindow", "[EndTime] > [StartTime]");
                });

            migrationBuilder.CreateTable(
                name: "BlockedDates",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BlockedDates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Services",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DurationMinutes = table.Column<int>(type: "int", nullable: false),
                    Price = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Services", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Role = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Bookings",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceId = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "time(0)", precision: 0, nullable: false),
                    EndTime = table.Column<TimeOnly>(type: "time(0)", precision: 0, nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Phone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false),
                    CancelledAtUtc = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bookings", x => x.Id);
                    table.CheckConstraint("CK_Bookings_TimeRange", "[EndTime] > [StartTime]");
                    table.ForeignKey(
                        name: "FK_Bookings_Services_ServiceId",
                        column: x => x.ServiceId,
                        principalSchema: "dbo",
                        principalTable: "Services",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Bookings_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "dbo",
                table: "AvailabilityRules",
                columns: new[] { "Id", "DayOfWeek", "EndTime", "SlotLengthMinutes", "StartTime" },
                values: new object[,]
                {
                    { 1, 0, new TimeOnly(18, 0, 0), 60, new TimeOnly(9, 0, 0) },
                    { 2, 1, new TimeOnly(18, 0, 0), 60, new TimeOnly(9, 0, 0) },
                    { 3, 2, new TimeOnly(18, 0, 0), 60, new TimeOnly(9, 0, 0) },
                    { 4, 3, new TimeOnly(18, 0, 0), 60, new TimeOnly(9, 0, 0) },
                    { 5, 4, new TimeOnly(18, 0, 0), 60, new TimeOnly(9, 0, 0) },
                    { 6, 5, new TimeOnly(18, 0, 0), 60, new TimeOnly(9, 0, 0) },
                    { 7, 6, new TimeOnly(18, 0, 0), 60, new TimeOnly(9, 0, 0) }
                });

            migrationBuilder.InsertData(
                schema: "dbo",
                table: "Services",
                columns: new[] { "Id", "Description", "DurationMinutes", "IsActive", "Name", "Price" },
                values: new object[,]
                {
                    { 1, null, 60, true, "CQC Inspections & Ratings", 150.00m },
                    { 2, null, 60, true, "Registration Forms for CQC", 150.00m },
                    { 3, null, 60, true, "Medicines Optimisation Audits", 150.00m },
                    { 4, null, 60, true, "Health & Safety / IPC Audits", 150.00m },
                    { 5, null, 60, true, "Safeguarding Reviews", 150.00m },
                    { 6, null, 60, true, "Deprivation of Liberty Safeguards", 150.00m },
                    { 7, null, 60, true, "Recruitment Processes", 150.00m },
                    { 8, null, 60, true, "Crisis Turnaround Package", 150.00m },
                    { 9, null, 60, true, "Monthly Consultancy Subscription", 150.00m },
                    { 10, null, 60, true, "Other", 150.00m }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AvailabilityRules_DayOfWeek",
                schema: "dbo",
                table: "AvailabilityRules",
                column: "DayOfWeek");

            migrationBuilder.CreateIndex(
                name: "UX_BlockedDates_Date",
                schema: "dbo",
                table: "BlockedDates",
                column: "Date",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_Date_Status",
                schema: "dbo",
                table: "Bookings",
                columns: new[] { "Date", "Status" })
                .Annotation("SqlServer:Include", new[] { "StartTime", "EndTime" });

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_ServiceId",
                schema: "dbo",
                table: "Bookings",
                column: "ServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_UserId",
                schema: "dbo",
                table: "Bookings",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "UX_Bookings_Date_StartTime_Confirmed",
                schema: "dbo",
                table: "Bookings",
                columns: new[] { "Date", "StartTime" },
                unique: true,
                filter: "[Status] = N'Confirmed'");

            migrationBuilder.CreateIndex(
                name: "UX_Services_Name",
                schema: "dbo",
                table: "Services",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Users_Email",
                schema: "dbo",
                table: "Users",
                column: "Email",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AvailabilityRules",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "BlockedDates",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Bookings",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Services",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Users",
                schema: "dbo");
        }
    }
}
