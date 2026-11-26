using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class CapstoneFinalGradeWeights : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "AdvisorGradeWeight",
                table: "Semesters",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DefenseGradeWeight",
                table: "Semesters",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ReviewerGradeWeight",
                table: "Semesters",
                type: "decimal(18,2)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AdvisorGradeWeight",
                table: "Semesters");

            migrationBuilder.DropColumn(
                name: "DefenseGradeWeight",
                table: "Semesters");

            migrationBuilder.DropColumn(
                name: "ReviewerGradeWeight",
                table: "Semesters");
        }
    }
}
