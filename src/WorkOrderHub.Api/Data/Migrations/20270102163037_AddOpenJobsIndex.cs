using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkOrderHub.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddOpenJobsIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_WorkOrders_Status_DueAt",
                table: "WorkOrders",
                columns: new[] { "Status", "DueAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WorkOrders_Status_DueAt",
                table: "WorkOrders");
        }
    }
}
