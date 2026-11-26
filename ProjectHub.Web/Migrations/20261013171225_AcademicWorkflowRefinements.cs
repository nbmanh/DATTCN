using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class AcademicWorkflowRefinements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Submissions_TeamId_MilestoneId",
                table: "Submissions");

            migrationBuilder.DropIndex(
                name: "IX_Evaluations_TeamId_RubricId",
                table: "Evaluations");

            migrationBuilder.AddColumn<string>(
                name: "Feedback",
                table: "Submissions",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FeedbackAt",
                table: "Submissions",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FeedbackById",
                table: "Submissions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsLate",
                table: "Submissions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "VersionNumber",
                table: "Submissions",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<bool>(
                name: "IsPublished",
                table: "Evaluations",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Kind",
                table: "Evaluations",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "ReviewerAssignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TeamId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReviewerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewerAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReviewerAssignments_Teams_TeamId",
                        column: x => x.TeamId,
                        principalTable: "Teams",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ReviewerAssignments_Users_AssignedById",
                        column: x => x.AssignedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewerAssignments_Users_ReviewerId",
                        column: x => x.ReviewerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Submissions_FeedbackById",
                table: "Submissions",
                column: "FeedbackById");

            migrationBuilder.CreateIndex(
                name: "IX_Submissions_TeamId_MilestoneId_VersionNumber",
                table: "Submissions",
                columns: new[] { "TeamId", "MilestoneId", "VersionNumber" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Submissions_VersionNumber",
                table: "Submissions",
                sql: "[VersionNumber] > 0");

            migrationBuilder.CreateIndex(
                name: "IX_Evaluations_TeamId_RubricId_Kind",
                table: "Evaluations",
                columns: new[] { "TeamId", "RubricId", "Kind" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReviewerAssignments_AssignedById",
                table: "ReviewerAssignments",
                column: "AssignedById");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewerAssignments_ReviewerId",
                table: "ReviewerAssignments",
                column: "ReviewerId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewerAssignments_TeamId",
                table: "ReviewerAssignments",
                column: "TeamId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Submissions_Users_FeedbackById",
                table: "Submissions",
                column: "FeedbackById",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Submissions_Users_FeedbackById",
                table: "Submissions");

            migrationBuilder.DropTable(
                name: "ReviewerAssignments");

            migrationBuilder.DropIndex(
                name: "IX_Submissions_FeedbackById",
                table: "Submissions");

            migrationBuilder.DropIndex(
                name: "IX_Submissions_TeamId_MilestoneId_VersionNumber",
                table: "Submissions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Submissions_VersionNumber",
                table: "Submissions");

            migrationBuilder.DropIndex(
                name: "IX_Evaluations_TeamId_RubricId_Kind",
                table: "Evaluations");

            migrationBuilder.DropColumn(
                name: "Feedback",
                table: "Submissions");

            migrationBuilder.DropColumn(
                name: "FeedbackAt",
                table: "Submissions");

            migrationBuilder.DropColumn(
                name: "FeedbackById",
                table: "Submissions");

            migrationBuilder.DropColumn(
                name: "IsLate",
                table: "Submissions");

            migrationBuilder.DropColumn(
                name: "VersionNumber",
                table: "Submissions");

            migrationBuilder.DropColumn(
                name: "IsPublished",
                table: "Evaluations");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "Evaluations");

            migrationBuilder.CreateIndex(
                name: "IX_Submissions_TeamId_MilestoneId",
                table: "Submissions",
                columns: new[] { "TeamId", "MilestoneId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Evaluations_TeamId_RubricId",
                table: "Evaluations",
                columns: new[] { "TeamId", "RubricId" },
                unique: true);
        }
    }
}
