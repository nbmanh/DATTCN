using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class EmailNotificationsAndLockedMatches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EmailSentAt",
                table: "AppNotifications",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppNotifications_EmailSentAt_CreatedAt",
                table: "AppNotifications",
                columns: new[] { "EmailSentAt", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AppNotifications_EmailSentAt_CreatedAt",
                table: "AppNotifications");

            migrationBuilder.DropColumn(
                name: "EmailSentAt",
                table: "AppNotifications");
        }
    }
}
