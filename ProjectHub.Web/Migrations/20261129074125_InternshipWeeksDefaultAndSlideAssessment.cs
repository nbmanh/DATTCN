using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class InternshipWeeksDefaultAndSlideAssessment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE Semesters SET RequiredInternshipWeeks = 12 WHERE RequiredInternshipWeeks = 0;");
            migrationBuilder.AlterColumn<int>(
                name: "RequiredInternshipWeeks",
                table: "Semesters",
                type: "int",
                nullable: false,
                defaultValue: 12,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<string>(
                name: "SlideOriginalFileName",
                table: "InternshipReports",
                type: "nvarchar(260)",
                maxLength: 260,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "SlideStoredFileName",
                table: "InternshipReports",
                type: "nvarchar(260)",
                maxLength: 260,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AcceptanceConfirmedAt",
                table: "InternshipPlacements",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AcceptanceConfirmedByCompanyId",
                table: "InternshipPlacements",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_InternshipPlacements_AcceptanceConfirmedByCompanyId",
                table: "InternshipPlacements",
                column: "AcceptanceConfirmedByCompanyId");

            migrationBuilder.AddForeignKey(
                name: "FK_InternshipPlacements_Users_AcceptanceConfirmedByCompanyId",
                table: "InternshipPlacements",
                column: "AcceptanceConfirmedByCompanyId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_InternshipPlacements_Users_AcceptanceConfirmedByCompanyId",
                table: "InternshipPlacements");

            migrationBuilder.DropIndex(
                name: "IX_InternshipPlacements_AcceptanceConfirmedByCompanyId",
                table: "InternshipPlacements");

            migrationBuilder.DropColumn(
                name: "SlideOriginalFileName",
                table: "InternshipReports");

            migrationBuilder.DropColumn(
                name: "SlideStoredFileName",
                table: "InternshipReports");

            migrationBuilder.DropColumn(
                name: "AcceptanceConfirmedAt",
                table: "InternshipPlacements");

            migrationBuilder.DropColumn(
                name: "AcceptanceConfirmedByCompanyId",
                table: "InternshipPlacements");

            migrationBuilder.AlterColumn<int>(
                name: "RequiredInternshipWeeks",
                table: "Semesters",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldDefaultValue: 12);
        }
    }
}
