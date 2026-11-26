using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class CompleteWordSpecFollowUp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "InternshipFinalReportDueAt",
                table: "Semesters",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "InternshipProgressReportDueAt",
                table: "Semesters",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Purpose",
                table: "Rubrics",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "RubricCriteria",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "LevelDescriptions",
                table: "RubricCriteria",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "RubricId",
                table: "InternshipEvaluations",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RubricVersion",
                table: "InternshipEvaluations",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "InternshipEvaluationGrades",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EvaluationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CriterionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Score = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    Comment = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InternshipEvaluationGrades", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InternshipEvaluationGrades_InternshipEvaluations_EvaluationId",
                        column: x => x.EvaluationId,
                        principalTable: "InternshipEvaluations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_InternshipEvaluationGrades_RubricCriteria_CriterionId",
                        column: x => x.CriterionId,
                        principalTable: "RubricCriteria",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InternshipReports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlacementId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    PeriodLabel = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    OriginalFileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    StoredFileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    SubmittedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    DueAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    IsLate = table.Column<bool>(type: "bit", nullable: false),
                    Feedback = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    FeedbackById = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FeedbackAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InternshipReports", x => x.Id);
                    table.CheckConstraint("CK_InternshipReports_VersionNumber", "[VersionNumber] > 0");
                    table.ForeignKey(
                        name: "FK_InternshipReports_InternshipPlacements_PlacementId",
                        column: x => x.PlacementId,
                        principalTable: "InternshipPlacements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Rubrics_Purpose_IsPublished",
                table: "Rubrics",
                columns: new[] { "Purpose", "IsPublished" });

            migrationBuilder.CreateIndex(
                name: "IX_InternshipEvaluations_RubricId",
                table: "InternshipEvaluations",
                column: "RubricId");

            migrationBuilder.CreateIndex(
                name: "IX_InternshipEvaluationGrades_CriterionId",
                table: "InternshipEvaluationGrades",
                column: "CriterionId");

            migrationBuilder.CreateIndex(
                name: "IX_InternshipEvaluationGrades_EvaluationId_CriterionId",
                table: "InternshipEvaluationGrades",
                columns: new[] { "EvaluationId", "CriterionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InternshipReports_PlacementId_Kind_PeriodLabel_VersionNumber",
                table: "InternshipReports",
                columns: new[] { "PlacementId", "Kind", "PeriodLabel", "VersionNumber" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_InternshipEvaluations_Rubrics_RubricId",
                table: "InternshipEvaluations",
                column: "RubricId",
                principalTable: "Rubrics",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_InternshipEvaluations_Rubrics_RubricId",
                table: "InternshipEvaluations");

            migrationBuilder.DropTable(
                name: "InternshipEvaluationGrades");

            migrationBuilder.DropTable(
                name: "InternshipReports");

            migrationBuilder.DropIndex(
                name: "IX_Rubrics_Purpose_IsPublished",
                table: "Rubrics");

            migrationBuilder.DropIndex(
                name: "IX_InternshipEvaluations_RubricId",
                table: "InternshipEvaluations");

            migrationBuilder.DropColumn(
                name: "InternshipFinalReportDueAt",
                table: "Semesters");

            migrationBuilder.DropColumn(
                name: "InternshipProgressReportDueAt",
                table: "Semesters");

            migrationBuilder.DropColumn(
                name: "Purpose",
                table: "Rubrics");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "RubricCriteria");

            migrationBuilder.DropColumn(
                name: "LevelDescriptions",
                table: "RubricCriteria");

            migrationBuilder.DropColumn(
                name: "RubricId",
                table: "InternshipEvaluations");

            migrationBuilder.DropColumn(
                name: "RubricVersion",
                table: "InternshipEvaluations");
        }
    }
}
