using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class AcademicPeriodsAndSemesterRelations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AcademicPeriodId",
                table: "Semesters",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AcademicPeriods",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AcademicYear = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AcademicPeriods", x => x.Id);
                });

            migrationBuilder.Sql("""
                INSERT INTO [AcademicPeriods] ([Id], [AcademicYear], [Name], [IsActive])
                SELECT NEWID(), source.[AcademicYear], source.[Name], 1
                FROM (
                    SELECT DISTINCT LTRIM(RTRIM([AcademicYear])) AS [AcademicYear], LTRIM(RTRIM([Name])) AS [Name]
                    FROM [Semesters]
                    WHERE LTRIM(RTRIM([AcademicYear])) <> N'' AND LTRIM(RTRIM([Name])) <> N''
                ) AS source;

                UPDATE semester
                SET semester.[AcademicPeriodId] = period.[Id]
                FROM [Semesters] AS semester
                INNER JOIN [AcademicPeriods] AS period
                    ON period.[AcademicYear] = LTRIM(RTRIM(semester.[AcademicYear]))
                    AND period.[Name] = LTRIM(RTRIM(semester.[Name]));
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Semesters_AcademicPeriodId",
                table: "Semesters",
                column: "AcademicPeriodId");

            migrationBuilder.CreateIndex(
                name: "IX_AcademicPeriods_AcademicYear_Name",
                table: "AcademicPeriods",
                columns: new[] { "AcademicYear", "Name" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Semesters_AcademicPeriods_AcademicPeriodId",
                table: "Semesters",
                column: "AcademicPeriodId",
                principalTable: "AcademicPeriods",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Semesters_AcademicPeriods_AcademicPeriodId",
                table: "Semesters");

            migrationBuilder.DropTable(
                name: "AcademicPeriods");

            migrationBuilder.DropIndex(
                name: "IX_Semesters_AcademicPeriodId",
                table: "Semesters");

            migrationBuilder.DropColumn(
                name: "AcademicPeriodId",
                table: "Semesters");
        }
    }
}
