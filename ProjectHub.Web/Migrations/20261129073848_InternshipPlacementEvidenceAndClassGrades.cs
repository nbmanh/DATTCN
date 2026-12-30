using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class InternshipPlacementEvidenceAndClassGrades : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RequiredInternshipWeeks",
                table: "Semesters",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "AcceptanceLetterOriginalFileName",
                table: "InternshipPlacements",
                type: "nvarchar(260)",
                maxLength: 260,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "AcceptanceLetterStoredFileName",
                table: "InternshipPlacements",
                type: "nvarchar(260)",
                maxLength: 260,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AcceptanceLetterUploadedAt",
                table: "InternshipPlacements",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "JobDescription",
                table: "InternshipPlacements",
                type: "nvarchar(3000)",
                maxLength: 3000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "PositionTitle",
                table: "InternshipPlacements",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "EvidenceUrl",
                table: "InternshipLogs",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "TechnologiesUsed",
                table: "InternshipLogs",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "TaxCode",
                table: "Companies",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RequiredInternshipWeeks",
                table: "Semesters");

            migrationBuilder.DropColumn(
                name: "AcceptanceLetterOriginalFileName",
                table: "InternshipPlacements");

            migrationBuilder.DropColumn(
                name: "AcceptanceLetterStoredFileName",
                table: "InternshipPlacements");

            migrationBuilder.DropColumn(
                name: "AcceptanceLetterUploadedAt",
                table: "InternshipPlacements");

            migrationBuilder.DropColumn(
                name: "JobDescription",
                table: "InternshipPlacements");

            migrationBuilder.DropColumn(
                name: "PositionTitle",
                table: "InternshipPlacements");

            migrationBuilder.DropColumn(
                name: "EvidenceUrl",
                table: "InternshipLogs");

            migrationBuilder.DropColumn(
                name: "TechnologiesUsed",
                table: "InternshipLogs");

            migrationBuilder.DropColumn(
                name: "TaxCode",
                table: "Companies");
        }
    }
}
