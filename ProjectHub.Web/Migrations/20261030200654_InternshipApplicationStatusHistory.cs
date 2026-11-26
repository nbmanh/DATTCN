using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class InternshipApplicationStatusHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InternshipApplicationEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FromStatus = table.Column<int>(type: "int", nullable: true),
                    ToStatus = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InternshipApplicationEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InternshipApplicationEvents_InternshipApplications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "InternshipApplications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_InternshipApplicationEvents_Users_ActorId",
                        column: x => x.ActorId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InternshipApplicationEvents_ActorId",
                table: "InternshipApplicationEvents",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_InternshipApplicationEvents_ApplicationId_CreatedAt",
                table: "InternshipApplicationEvents",
                columns: new[] { "ApplicationId", "CreatedAt" });

            migrationBuilder.Sql("""
                INSERT INTO [InternshipApplicationEvents]
                    ([Id], [ApplicationId], [ActorId], [FromStatus], [ToStatus], [Action], [Note], [CreatedAt])
                SELECT NEWID(), [Id], NULL, NULL, [Status], N'Lưu trạng thái hiện có',
                    N'Nhật ký bắt đầu từ thời điểm nâng cấp; không có lịch sử trước đó.',
                    COALESCE([UpdatedAt], [AppliedAt])
                FROM [InternshipApplications];
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InternshipApplicationEvents");
        }
    }
}
