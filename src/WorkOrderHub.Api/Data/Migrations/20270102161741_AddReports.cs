using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkOrderHub.Api.Data.Migrations
{
    // Written by hand: EF Core cannot make a view or a stored procedure from our classes.
    /// <inheritdoc />
    public partial class AddReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE VIEW dbo.LateJobs AS
                -- Jobs that are still open after their due date. All times are UTC.
                SELECT w.Id AS WorkOrderId,
                       c.Name AS CustomerName,
                       t.Name AS TechnicianName,   -- empty if nobody is assigned yet
                       w.Description,
                       w.Status,
                       w.DueAt,
                       DATEDIFF(DAY, w.DueAt, SYSUTCDATETIME()) AS DaysLate
                FROM dbo.WorkOrders AS w
                JOIN dbo.Customers AS c ON c.Id = w.CustomerId
                LEFT JOIN dbo.Technicians AS t ON t.Id = w.TechnicianId   -- LEFT: keep jobs without a technician
                WHERE w.Status IN (N'New', N'Assigned', N'InProgress')
                  AND w.DueAt < SYSUTCDATETIME();
                """);

            migrationBuilder.Sql("""
                CREATE PROCEDURE dbo.MonthlyPartsCost
                    @From date,
                    @To date   -- not included, so the year 2026 is '2026-01-01' to '2027-01-01'
                AS
                BEGIN
                    SET NOCOUNT ON;

                    -- Only completed jobs count. The parts of an open job may still come back.
                    SELECT m.[Month],
                           COUNT(DISTINCT w.Id) AS Jobs,
                           -SUM(s.Quantity) AS Parts,               -- reserved parts are minus lines
                           -SUM(s.Quantity * s.UnitPrice) AS Cost   -- the price on the day, not today's price
                    FROM dbo.WorkOrders AS w
                    CROSS APPLY (SELECT DATEFROMPARTS(YEAR(w.CompletedAt), MONTH(w.CompletedAt), 1) AS [Month]) AS m
                    JOIN dbo.StockMovements AS s ON s.WorkOrderId = w.Id
                    WHERE w.Status = N'Completed'
                      AND w.CompletedAt >= @From
                      AND w.CompletedAt < @To
                    GROUP BY m.[Month]
                    ORDER BY m.[Month];
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP PROCEDURE dbo.MonthlyPartsCost;");
            migrationBuilder.Sql("DROP VIEW dbo.LateJobs;");
        }
    }
}
