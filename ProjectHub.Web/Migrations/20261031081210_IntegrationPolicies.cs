using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class IntegrationPolicies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsArchivePublic",
                table: "Topics",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "LateSubmissionAuthorized",
                table: "Submissions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PlagiarismCheckedAt",
                table: "Submissions",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PlagiarismProvider",
                table: "Submissions",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "SimilarityPercent",
                table: "Submissions",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "Semesters",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "SubmissionMakeupPermissions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilestoneId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GrantedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OpensAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ClosesAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1200)", maxLength: 1200, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubmissionMakeupPermissions", x => x.Id);
                    table.CheckConstraint("CK_SubmissionMakeupPermissions_Window", "[ClosesAt] > [OpensAt]");
                    table.ForeignKey(
                        name: "FK_SubmissionMakeupPermissions_Milestones_MilestoneId",
                        column: x => x.MilestoneId,
                        principalTable: "Milestones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SubmissionMakeupPermissions_Users_GrantedById",
                        column: x => x.GrantedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubmissionMakeupPermissions_Users_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Submissions_SimilarityPercent",
                table: "Submissions",
                sql: "[SimilarityPercent] IS NULL OR ([SimilarityPercent] >= 0 AND [SimilarityPercent] <= 100)");

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionMakeupPermissions_GrantedById",
                table: "SubmissionMakeupPermissions",
                column: "GrantedById");

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionMakeupPermissions_MilestoneId_StudentId",
                table: "SubmissionMakeupPermissions",
                columns: new[] { "MilestoneId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionMakeupPermissions_StudentId",
                table: "SubmissionMakeupPermissions",
                column: "StudentId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SubmissionMakeupPermissions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Submissions_SimilarityPercent",
                table: "Submissions");

            migrationBuilder.DropColumn(
                name: "IsArchivePublic",
                table: "Topics");

            migrationBuilder.DropColumn(
                name: "LateSubmissionAuthorized",
                table: "Submissions");

            migrationBuilder.DropColumn(
                name: "PlagiarismCheckedAt",
                table: "Submissions");

            migrationBuilder.DropColumn(
                name: "PlagiarismProvider",
                table: "Submissions");

            migrationBuilder.DropColumn(
                name: "SimilarityPercent",
                table: "Submissions");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "Semesters");
        }
    }
}
