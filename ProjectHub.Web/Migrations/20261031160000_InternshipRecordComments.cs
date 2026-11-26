using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class InternshipRecordComments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InternshipRecordComments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReportId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LogId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AuthorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Body = table.Column<string>(type: "nvarchar(3000)", maxLength: 3000, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InternshipRecordComments", x => x.Id);
                    table.CheckConstraint("CK_InternshipRecordComments_OneTarget", "([ReportId] IS NOT NULL AND [LogId] IS NULL) OR ([ReportId] IS NULL AND [LogId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_InternshipRecordComments_InternshipLogs_LogId",
                        column: x => x.LogId,
                        principalTable: "InternshipLogs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InternshipRecordComments_InternshipReports_ReportId",
                        column: x => x.ReportId,
                        principalTable: "InternshipReports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InternshipRecordComments_Users_AuthorId",
                        column: x => x.AuthorId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InternshipRecordComments_AuthorId",
                table: "InternshipRecordComments",
                column: "AuthorId");

            migrationBuilder.CreateIndex(
                name: "IX_InternshipRecordComments_LogId_CreatedAt",
                table: "InternshipRecordComments",
                columns: new[] { "LogId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_InternshipRecordComments_ReportId_CreatedAt",
                table: "InternshipRecordComments",
                columns: new[] { "ReportId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InternshipRecordComments");
        }
    }
}
