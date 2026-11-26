using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class WordSpecProfilesAndRelationships : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CompletedCredits",
                table: "Users",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "Semesters",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionComments_AuthorId",
                table: "SubmissionComments",
                column: "AuthorId");

            migrationBuilder.CreateIndex(
                name: "IX_InternshipPlacements_CompanyMentorId",
                table: "InternshipPlacements",
                column: "CompanyMentorId");

            migrationBuilder.CreateIndex(
                name: "IX_InternshipPlacements_FacultyAdvisorId",
                table: "InternshipPlacements",
                column: "FacultyAdvisorId");

            migrationBuilder.CreateIndex(
                name: "IX_InternshipPlacements_OpportunityId",
                table: "InternshipPlacements",
                column: "OpportunityId");

            migrationBuilder.AddForeignKey(
                name: "FK_InternshipPlacements_InternshipOpportunities_OpportunityId",
                table: "InternshipPlacements",
                column: "OpportunityId",
                principalTable: "InternshipOpportunities",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_InternshipPlacements_Users_CompanyMentorId",
                table: "InternshipPlacements",
                column: "CompanyMentorId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.NoAction);

            migrationBuilder.AddForeignKey(
                name: "FK_InternshipPlacements_Users_FacultyAdvisorId",
                table: "InternshipPlacements",
                column: "FacultyAdvisorId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.NoAction);

            migrationBuilder.AddForeignKey(
                name: "FK_SubmissionComments_Users_AuthorId",
                table: "SubmissionComments",
                column: "AuthorId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_InternshipPlacements_InternshipOpportunities_OpportunityId",
                table: "InternshipPlacements");

            migrationBuilder.DropForeignKey(
                name: "FK_InternshipPlacements_Users_CompanyMentorId",
                table: "InternshipPlacements");

            migrationBuilder.DropForeignKey(
                name: "FK_InternshipPlacements_Users_FacultyAdvisorId",
                table: "InternshipPlacements");

            migrationBuilder.DropForeignKey(
                name: "FK_SubmissionComments_Users_AuthorId",
                table: "SubmissionComments");

            migrationBuilder.DropIndex(
                name: "IX_SubmissionComments_AuthorId",
                table: "SubmissionComments");

            migrationBuilder.DropIndex(
                name: "IX_InternshipPlacements_CompanyMentorId",
                table: "InternshipPlacements");

            migrationBuilder.DropIndex(
                name: "IX_InternshipPlacements_FacultyAdvisorId",
                table: "InternshipPlacements");

            migrationBuilder.DropIndex(
                name: "IX_InternshipPlacements_OpportunityId",
                table: "InternshipPlacements");

            migrationBuilder.DropColumn(
                name: "CompletedCredits",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "Semesters");
        }
    }
}
