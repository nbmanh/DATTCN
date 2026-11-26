using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class ExceptionRequestWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ExceptionRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Scope = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    SemesterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TeamId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PlacementId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DesiredChange = table.Column<string>(type: "nvarchar(1200)", maxLength: 1200, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1200)", maxLength: 1200, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ResponseDueAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewedById = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewNote = table.Column<string>(type: "nvarchar(1200)", maxLength: 1200, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExceptionRequests", x => x.Id);
                    table.CheckConstraint("CK_ExceptionRequests_ScopeContext", "([Scope] = 0 AND [TeamId] IS NOT NULL AND [PlacementId] IS NULL) OR ([Scope] = 1 AND [PlacementId] IS NOT NULL AND [TeamId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_ExceptionRequests_InternshipPlacements_PlacementId",
                        column: x => x.PlacementId,
                        principalTable: "InternshipPlacements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExceptionRequests_Semesters_SemesterId",
                        column: x => x.SemesterId,
                        principalTable: "Semesters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExceptionRequests_Teams_TeamId",
                        column: x => x.TeamId,
                        principalTable: "Teams",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExceptionRequests_Users_ReviewedById",
                        column: x => x.ReviewedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExceptionRequests_Users_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExceptionRequestEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExceptionRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Action = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    FromStatus = table.Column<int>(type: "int", nullable: true),
                    ToStatus = table.Column<int>(type: "int", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(1200)", maxLength: 1200, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExceptionRequestEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExceptionRequestEvents_ExceptionRequests_ExceptionRequestId",
                        column: x => x.ExceptionRequestId,
                        principalTable: "ExceptionRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ExceptionRequestEvents_Users_ActorId",
                        column: x => x.ActorId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ExceptionRequestEvents_ActorId",
                table: "ExceptionRequestEvents",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_ExceptionRequestEvents_ExceptionRequestId_CreatedAt",
                table: "ExceptionRequestEvents",
                columns: new[] { "ExceptionRequestId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ExceptionRequests_PlacementId",
                table: "ExceptionRequests",
                column: "PlacementId");

            migrationBuilder.CreateIndex(
                name: "IX_ExceptionRequests_ReviewedById",
                table: "ExceptionRequests",
                column: "ReviewedById");

            migrationBuilder.CreateIndex(
                name: "IX_ExceptionRequests_SemesterId_Status_SubmittedAt",
                table: "ExceptionRequests",
                columns: new[] { "SemesterId", "Status", "SubmittedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ExceptionRequests_StudentId_SubmittedAt",
                table: "ExceptionRequests",
                columns: new[] { "StudentId", "SubmittedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ExceptionRequests_TeamId",
                table: "ExceptionRequests",
                column: "TeamId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExceptionRequestEvents");

            migrationBuilder.DropTable(
                name: "ExceptionRequests");
        }
    }
}
