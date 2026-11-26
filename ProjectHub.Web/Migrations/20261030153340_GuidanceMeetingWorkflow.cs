using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class GuidanceMeetingWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "GuidanceMeetings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TeamId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestedById = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReviewedById = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StartsAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndsAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Location = table.Column<string>(type: "nvarchar(220)", maxLength: 220, nullable: false),
                    Agenda = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: false),
                    MeetingNotes = table.Column<string>(type: "nvarchar(3000)", maxLength: 3000, nullable: false),
                    NextSteps = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: false),
                    ReviewNote = table.Column<string>(type: "nvarchar(1200)", maxLength: 1200, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GuidanceMeetings", x => x.Id);
                    table.CheckConstraint("CK_GuidanceMeetings_DateRange", "[EndsAt] > [StartsAt]");
                    table.ForeignKey(
                        name: "FK_GuidanceMeetings_Teams_TeamId",
                        column: x => x.TeamId,
                        principalTable: "Teams",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GuidanceMeetings_Users_RequestedById",
                        column: x => x.RequestedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GuidanceMeetings_Users_ReviewedById",
                        column: x => x.ReviewedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GuidanceMeetingEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GuidanceMeetingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    FromStatus = table.Column<int>(type: "int", nullable: true),
                    ToStatus = table.Column<int>(type: "int", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(3000)", maxLength: 3000, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GuidanceMeetingEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GuidanceMeetingEvents_GuidanceMeetings_GuidanceMeetingId",
                        column: x => x.GuidanceMeetingId,
                        principalTable: "GuidanceMeetings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_GuidanceMeetingEvents_Users_ActorId",
                        column: x => x.ActorId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GuidanceMeetingEvents_ActorId",
                table: "GuidanceMeetingEvents",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_GuidanceMeetingEvents_GuidanceMeetingId_CreatedAt",
                table: "GuidanceMeetingEvents",
                columns: new[] { "GuidanceMeetingId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_GuidanceMeetings_RequestedById",
                table: "GuidanceMeetings",
                column: "RequestedById");

            migrationBuilder.CreateIndex(
                name: "IX_GuidanceMeetings_ReviewedById",
                table: "GuidanceMeetings",
                column: "ReviewedById");

            migrationBuilder.CreateIndex(
                name: "IX_GuidanceMeetings_TeamId_Status_StartsAt",
                table: "GuidanceMeetings",
                columns: new[] { "TeamId", "Status", "StartsAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GuidanceMeetingEvents");

            migrationBuilder.DropTable(
                name: "GuidanceMeetings");
        }
    }
}
