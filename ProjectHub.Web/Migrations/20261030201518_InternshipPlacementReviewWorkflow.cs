using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class InternshipPlacementReviewWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "InternshipPlacements",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "InternshipPlacementEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlacementId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FromStatus = table.Column<int>(type: "int", nullable: true),
                    ToStatus = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InternshipPlacementEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InternshipPlacementEvents_InternshipPlacements_PlacementId",
                        column: x => x.PlacementId,
                        principalTable: "InternshipPlacements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_InternshipPlacementEvents_Users_ActorId",
                        column: x => x.ActorId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InternshipPlacementEvents_ActorId",
                table: "InternshipPlacementEvents",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_InternshipPlacementEvents_PlacementId_CreatedAt",
                table: "InternshipPlacementEvents",
                columns: new[] { "PlacementId", "CreatedAt" });

            migrationBuilder.Sql("""
                UPDATE [InternshipPlacements]
                SET [Status] = CASE WHEN [IsApproved] = 1 THEN 2 ELSE 0 END;

                INSERT INTO [InternshipPlacementEvents]
                    ([Id], [PlacementId], [ActorId], [FromStatus], [ToStatus], [Action], [Note], [CreatedAt])
                SELECT NEWID(), [Id], NULL, NULL, [Status], N'Lưu trạng thái hiện có',
                    N'Nhật ký bắt đầu từ thời điểm nâng cấp; không có lịch sử trước đó.', SYSUTCDATETIME()
                FROM [InternshipPlacements];
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InternshipPlacementEvents");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "InternshipPlacements");
        }
    }
}
