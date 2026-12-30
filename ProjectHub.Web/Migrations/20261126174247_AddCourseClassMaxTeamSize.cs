using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddCourseClassMaxTeamSize : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MaxTeamSize",
                table: "CourseClasses",
                type: "int",
                nullable: false,
                defaultValue: 3);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MaxTeamSize",
                table: "CourseClasses");
        }
    }
}
