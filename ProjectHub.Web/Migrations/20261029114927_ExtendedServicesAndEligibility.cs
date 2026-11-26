using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class ExtendedServicesAndEligibility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EndsAt",
                table: "DefenseSessions",
                type: "datetimeoffset",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.CreateTable(
                name: "DefenseCommitteeMembers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DefenseSessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LecturerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Role = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DefenseCommitteeMembers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DefenseCommitteeMembers_DefenseSessions_DefenseSessionId",
                        column: x => x.DefenseSessionId,
                        principalTable: "DefenseSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DefenseCommitteeMembers_Users_LecturerId",
                        column: x => x.LecturerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MatchingAssignments_TopicId",
                table: "MatchingAssignments",
                column: "TopicId");

            migrationBuilder.CreateIndex(
                name: "IX_GradeAppeals_EvaluationId",
                table: "GradeAppeals",
                column: "EvaluationId");

            migrationBuilder.CreateIndex(
                name: "IX_GradeAppeals_StudentId",
                table: "GradeAppeals",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_DefenseSessions_SemesterId",
                table: "DefenseSessions",
                column: "SemesterId");

            migrationBuilder.CreateIndex(
                name: "IX_DefenseSessions_TeamId",
                table: "DefenseSessions",
                column: "TeamId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DefenseCommitteeMembers_DefenseSessionId_LecturerId",
                table: "DefenseCommitteeMembers",
                columns: new[] { "DefenseSessionId", "LecturerId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DefenseCommitteeMembers_LecturerId",
                table: "DefenseCommitteeMembers",
                column: "LecturerId");

            migrationBuilder.AddForeignKey(
                name: "FK_DefenseSessions_Semesters_SemesterId",
                table: "DefenseSessions",
                column: "SemesterId",
                principalTable: "Semesters",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DefenseSessions_Teams_TeamId",
                table: "DefenseSessions",
                column: "TeamId",
                principalTable: "Teams",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_GradeAppeals_Evaluations_EvaluationId",
                table: "GradeAppeals",
                column: "EvaluationId",
                principalTable: "Evaluations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_GradeAppeals_Teams_TeamId",
                table: "GradeAppeals",
                column: "TeamId",
                principalTable: "Teams",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_GradeAppeals_Users_StudentId",
                table: "GradeAppeals",
                column: "StudentId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MatchingAssignments_Topics_TopicId",
                table: "MatchingAssignments",
                column: "TopicId",
                principalTable: "Topics",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DefenseSessions_Semesters_SemesterId",
                table: "DefenseSessions");

            migrationBuilder.DropForeignKey(
                name: "FK_DefenseSessions_Teams_TeamId",
                table: "DefenseSessions");

            migrationBuilder.DropForeignKey(
                name: "FK_GradeAppeals_Evaluations_EvaluationId",
                table: "GradeAppeals");

            migrationBuilder.DropForeignKey(
                name: "FK_GradeAppeals_Teams_TeamId",
                table: "GradeAppeals");

            migrationBuilder.DropForeignKey(
                name: "FK_GradeAppeals_Users_StudentId",
                table: "GradeAppeals");

            migrationBuilder.DropForeignKey(
                name: "FK_MatchingAssignments_Topics_TopicId",
                table: "MatchingAssignments");

            migrationBuilder.DropTable(
                name: "DefenseCommitteeMembers");

            migrationBuilder.DropIndex(
                name: "IX_MatchingAssignments_TopicId",
                table: "MatchingAssignments");

            migrationBuilder.DropIndex(
                name: "IX_GradeAppeals_EvaluationId",
                table: "GradeAppeals");

            migrationBuilder.DropIndex(
                name: "IX_GradeAppeals_StudentId",
                table: "GradeAppeals");

            migrationBuilder.DropIndex(
                name: "IX_DefenseSessions_SemesterId",
                table: "DefenseSessions");

            migrationBuilder.DropIndex(
                name: "IX_DefenseSessions_TeamId",
                table: "DefenseSessions");

            migrationBuilder.DropColumn(
                name: "EndsAt",
                table: "DefenseSessions");
        }
    }
}
