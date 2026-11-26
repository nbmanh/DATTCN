using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class SemesterAcademicFilterIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Semesters_AcademicYear_AcademicCohortId_AcademicCourseId_Kind",
                table: "Semesters",
                columns: new[] { "AcademicYear", "AcademicCohortId", "AcademicCourseId", "Kind" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Semesters_AcademicYear_AcademicCohortId_AcademicCourseId_Kind",
                table: "Semesters");
        }
    }
}
