using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class EvaluationPerSubmission : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Evaluations_SubmissionId",
                table: "Evaluations");

            migrationBuilder.DropIndex(
                name: "IX_Evaluations_TeamId_RubricId_Kind",
                table: "Evaluations");

            migrationBuilder.CreateIndex(
                name: "IX_Evaluations_SubmissionId_RubricId_Kind",
                table: "Evaluations",
                columns: new[] { "SubmissionId", "RubricId", "Kind" },
                unique: true,
                filter: "[SubmissionId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Evaluations_TeamId",
                table: "Evaluations",
                column: "TeamId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Evaluations_SubmissionId_RubricId_Kind",
                table: "Evaluations");

            migrationBuilder.DropIndex(
                name: "IX_Evaluations_TeamId",
                table: "Evaluations");

            migrationBuilder.CreateIndex(
                name: "IX_Evaluations_SubmissionId",
                table: "Evaluations",
                column: "SubmissionId");

            migrationBuilder.CreateIndex(
                name: "IX_Evaluations_TeamId_RubricId_Kind",
                table: "Evaluations",
                columns: new[] { "TeamId", "RubricId", "Kind" },
                unique: true);
        }
    }
}
