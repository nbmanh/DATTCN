using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class GradeAppealWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_GradeAppeals_StudentId",
                table: "GradeAppeals");

            migrationBuilder.AddColumn<Guid>(
                name: "AssignedToId",
                table: "GradeAppeals",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ResponseDueAt",
                table: "GradeAppeals",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "GradeAppeals",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.CreateTable(
                name: "GradeAppealEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GradeAppealId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    FromStatus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ToStatus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GradeAppealEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GradeAppealEvents_GradeAppeals_GradeAppealId",
                        column: x => x.GradeAppealId,
                        principalTable: "GradeAppeals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_GradeAppealEvents_Users_ActorId",
                        column: x => x.ActorId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql("""
                INSERT INTO [GradeAppealEvents]
                    ([Id], [GradeAppealId], [ActorId], [Action], [FromStatus], [ToStatus], [Note], [CreatedAt])
                SELECT NEWID(), appeal.[Id], appeal.[StudentId], N'Gửi yêu cầu phúc khảo', NULL,
                    appeal.[Status], appeal.[Reason], appeal.[SubmittedAt]
                FROM [GradeAppeals] AS appeal;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_GradeAppeals_AssignedToId",
                table: "GradeAppeals",
                column: "AssignedToId");

            migrationBuilder.CreateIndex(
                name: "IX_GradeAppeals_StudentId_EvaluationId_Status",
                table: "GradeAppeals",
                columns: new[] { "StudentId", "EvaluationId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_GradeAppealEvents_ActorId",
                table: "GradeAppealEvents",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_GradeAppealEvents_GradeAppealId_CreatedAt",
                table: "GradeAppealEvents",
                columns: new[] { "GradeAppealId", "CreatedAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_GradeAppeals_Users_AssignedToId",
                table: "GradeAppeals",
                column: "AssignedToId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_GradeAppeals_Users_AssignedToId",
                table: "GradeAppeals");

            migrationBuilder.DropTable(
                name: "GradeAppealEvents");

            migrationBuilder.DropIndex(
                name: "IX_GradeAppeals_AssignedToId",
                table: "GradeAppeals");

            migrationBuilder.DropIndex(
                name: "IX_GradeAppeals_StudentId_EvaluationId_Status",
                table: "GradeAppeals");

            migrationBuilder.DropColumn(
                name: "AssignedToId",
                table: "GradeAppeals");

            migrationBuilder.DropColumn(
                name: "ResponseDueAt",
                table: "GradeAppeals");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "GradeAppeals");

            migrationBuilder.CreateIndex(
                name: "IX_GradeAppeals_StudentId",
                table: "GradeAppeals",
                column: "StudentId");
        }
    }
}
