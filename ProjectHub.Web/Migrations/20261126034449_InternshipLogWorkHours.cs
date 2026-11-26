using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class InternshipLogWorkHours : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "WorkHours",
                table: "InternshipLogs",
                type: "decimal(4,2)",
                precision: 4,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddCheckConstraint(
                name: "CK_InternshipLogs_WorkHours",
                table: "InternshipLogs",
                sql: "[WorkHours] >= 0 AND [WorkHours] <= 24");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_InternshipLogs_WorkHours",
                table: "InternshipLogs");

            migrationBuilder.DropColumn(
                name: "WorkHours",
                table: "InternshipLogs");
        }
    }
}
