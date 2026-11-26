using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class GuidanceMeetingOpenTeamIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_GuidanceMeetings_TeamId",
                table: "GuidanceMeetings",
                column: "TeamId",
                unique: true,
                filter: "[Status] >= 0 AND [Status] <= 3");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_GuidanceMeetings_TeamId",
                table: "GuidanceMeetings");
        }
    }
}
