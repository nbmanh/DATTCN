using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddSubmissionProgressScore : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsSubmittedToAdmin",
                table: "Evaluations");

            migrationBuilder.DropColumn(
                name: "SubmittedToAdminAt",
                table: "Evaluations");

            migrationBuilder.RenameColumn(
                name: "Score",
                table: "Submissions",
                newName: "ProgressScore");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "ProgressScore",
                table: "Submissions",
                newName: "Score");

            migrationBuilder.AddColumn<bool>(
                name: "IsSubmittedToAdmin",
                table: "Evaluations",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SubmittedToAdminAt",
                table: "Evaluations",
                type: "datetimeoffset",
                nullable: true);
        }
    }
}
