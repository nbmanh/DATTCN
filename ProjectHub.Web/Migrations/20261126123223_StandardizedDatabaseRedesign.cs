using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class StandardizedDatabaseRedesign : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RubricCriterionLevels",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CriterionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LevelName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    MinScore = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: false),
                    MaxScore = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RubricCriterionLevels", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RubricCriterionLevels_RubricCriteria_CriterionId",
                        column: x => x.CriterionId,
                        principalTable: "RubricCriteria",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SelfFoundInternshipRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SemesterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    CompanyTaxCode = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CompanyAddress = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    MentorContactName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    MentorContactPhone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    MentorContactEmail = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    AcceptanceLetterUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ReviewNote = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SelfFoundInternshipRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SelfFoundInternshipRequests_Semesters_SemesterId",
                        column: x => x.SemesterId,
                        principalTable: "Semesters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SelfFoundInternshipRequests_Users_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StudentCompanyFeedbacks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlacementId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RatingTrainingQuality = table.Column<int>(type: "int", nullable: false),
                    RatingWorkingEnvironment = table.Column<int>(type: "int", nullable: false),
                    RecommendToNextCohorts = table.Column<bool>(type: "bit", nullable: false),
                    StudentFeedbackNote = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentCompanyFeedbacks", x => x.Id);
                    table.CheckConstraint("CK_StudentCompanyFeedback_Env", "[RatingWorkingEnvironment] >= 1 AND [RatingWorkingEnvironment] <= 5");
                    table.CheckConstraint("CK_StudentCompanyFeedback_Quality", "[RatingTrainingQuality] >= 1 AND [RatingTrainingQuality] <= 5");
                    table.ForeignKey(
                        name: "FK_StudentCompanyFeedbacks_InternshipPlacements_PlacementId",
                        column: x => x.PlacementId,
                        principalTable: "InternshipPlacements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RubricCriterionLevels_CriterionId",
                table: "RubricCriterionLevels",
                column: "CriterionId");

            migrationBuilder.CreateIndex(
                name: "IX_SelfFoundInternshipRequests_SemesterId",
                table: "SelfFoundInternshipRequests",
                column: "SemesterId");

            migrationBuilder.CreateIndex(
                name: "IX_SelfFoundInternshipRequests_StudentId",
                table: "SelfFoundInternshipRequests",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentCompanyFeedbacks_PlacementId",
                table: "StudentCompanyFeedbacks",
                column: "PlacementId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RubricCriterionLevels");

            migrationBuilder.DropTable(
                name: "SelfFoundInternshipRequests");

            migrationBuilder.DropTable(
                name: "StudentCompanyFeedbacks");
        }
    }
}
