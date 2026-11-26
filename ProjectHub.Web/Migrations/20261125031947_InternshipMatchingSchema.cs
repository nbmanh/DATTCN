using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class InternshipMatchingSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Older local databases may already contain this column without a
            // matching EF history row. Preserve that schema and continue safely.
            migrationBuilder.Sql("""
                IF COL_LENGTH(N'dbo.InternshipApplications', N'PreferenceRank') IS NULL
                    ALTER TABLE [dbo].[InternshipApplications]
                    ADD [PreferenceRank] int NOT NULL CONSTRAINT [DF_InternshipApplications_PreferenceRank_Migration] DEFAULT 1;
                """);

            migrationBuilder.CreateTable(
                name: "InternshipMatchingRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SemesterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RunById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Strategy = table.Column<int>(type: "int", nullable: false),
                    ParametersJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Summary = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    IsPublished = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InternshipMatchingRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InternshipMatchingRuns_Semesters_SemesterId",
                        column: x => x.SemesterId,
                        principalTable: "Semesters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "InternshipMatchingAssignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MatchingRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OpportunityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PreferenceRank = table.Column<int>(type: "int", nullable: true),
                    StudentConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    IsLocked = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InternshipMatchingAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InternshipMatchingAssignments_InternshipMatchingRuns_MatchingRunId",
                        column: x => x.MatchingRunId,
                        principalTable: "InternshipMatchingRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_InternshipMatchingAssignments_InternshipOpportunities_OpportunityId",
                        column: x => x.OpportunityId,
                        principalTable: "InternshipOpportunities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql("""
                IF NOT EXISTS (
                    SELECT 1 FROM sys.check_constraints
                    WHERE name = N'CK_InternshipApplications_PreferenceRank'
                      AND parent_object_id = OBJECT_ID(N'dbo.InternshipApplications'))
                    ALTER TABLE [dbo].[InternshipApplications]
                    ADD CONSTRAINT [CK_InternshipApplications_PreferenceRank]
                    CHECK ([PreferenceRank] >= 1 AND [PreferenceRank] <= 50);
                """);

            migrationBuilder.CreateIndex(
                name: "IX_InternshipMatchingAssignments_MatchingRunId_StudentId",
                table: "InternshipMatchingAssignments",
                columns: new[] { "MatchingRunId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InternshipMatchingAssignments_OpportunityId",
                table: "InternshipMatchingAssignments",
                column: "OpportunityId");

            migrationBuilder.CreateIndex(
                name: "IX_InternshipMatchingRuns_SemesterId",
                table: "InternshipMatchingRuns",
                column: "SemesterId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InternshipMatchingAssignments");

            migrationBuilder.DropTable(
                name: "InternshipMatchingRuns");

            migrationBuilder.Sql("""
                IF EXISTS (
                    SELECT 1 FROM sys.check_constraints
                    WHERE name = N'CK_InternshipApplications_PreferenceRank'
                      AND parent_object_id = OBJECT_ID(N'dbo.InternshipApplications'))
                    ALTER TABLE [dbo].[InternshipApplications]
                    DROP CONSTRAINT [CK_InternshipApplications_PreferenceRank];
                """);

            // PreferenceRank may predate this migration in existing databases.
            // Leave the column in place on rollback to avoid deleting existing data.
        }
    }
}
