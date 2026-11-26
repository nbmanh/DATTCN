using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class CommitteeEvaluationPerLecturer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Evaluations_SubmissionId_RubricId_Kind",
                table: "Evaluations");

            migrationBuilder.CreateIndex(
                name: "IX_Evaluations_SubmissionId_RubricId_Kind_LecturerId",
                table: "Evaluations",
                columns: new[] { "SubmissionId", "RubricId", "Kind", "LecturerId" },
                unique: true,
                filter: "[SubmissionId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Evaluations_SubmissionId_RubricId_Kind_LecturerId",
                table: "Evaluations");

            migrationBuilder.CreateIndex(
                name: "IX_Evaluations_SubmissionId_RubricId_Kind",
                table: "Evaluations",
                columns: new[] { "SubmissionId", "RubricId", "Kind" },
                unique: true,
                filter: "[SubmissionId] IS NOT NULL");
        }
    }
}
