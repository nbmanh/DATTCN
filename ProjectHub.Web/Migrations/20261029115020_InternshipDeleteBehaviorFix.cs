using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class InternshipDeleteBehaviorFix : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_InternshipPlacements_Users_CompanyMentorId",
                table: "InternshipPlacements");

            migrationBuilder.DropForeignKey(
                name: "FK_InternshipPlacements_Users_FacultyAdvisorId",
                table: "InternshipPlacements");

            migrationBuilder.AddForeignKey(
                name: "FK_InternshipPlacements_Users_CompanyMentorId",
                table: "InternshipPlacements",
                column: "CompanyMentorId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InternshipPlacements_Users_FacultyAdvisorId",
                table: "InternshipPlacements",
                column: "FacultyAdvisorId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_InternshipPlacements_Users_CompanyMentorId",
                table: "InternshipPlacements");

            migrationBuilder.DropForeignKey(
                name: "FK_InternshipPlacements_Users_FacultyAdvisorId",
                table: "InternshipPlacements");

            migrationBuilder.AddForeignKey(
                name: "FK_InternshipPlacements_Users_CompanyMentorId",
                table: "InternshipPlacements",
                column: "CompanyMentorId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_InternshipPlacements_Users_FacultyAdvisorId",
                table: "InternshipPlacements",
                column: "FacultyAdvisorId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }
    }
}
