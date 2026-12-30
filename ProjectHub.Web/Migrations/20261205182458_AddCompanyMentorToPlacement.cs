using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanyMentorToPlacement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CompanyMentorEmail",
                table: "InternshipPlacements",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "CompanyMentorName",
                table: "InternshipPlacements",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "CompanyMentorPhone",
                table: "InternshipPlacements",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CompanyMentorEmail",
                table: "InternshipPlacements");

            migrationBuilder.DropColumn(
                name: "CompanyMentorName",
                table: "InternshipPlacements");

            migrationBuilder.DropColumn(
                name: "CompanyMentorPhone",
                table: "InternshipPlacements");
        }
    }
}
