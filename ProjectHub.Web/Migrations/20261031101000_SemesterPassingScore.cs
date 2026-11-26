using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations;

public partial class SemesterPassingScore : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "PassingScore",
            table: "Semesters",
            type: "decimal(4,2)",
            precision: 4,
            scale: 2,
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_Semesters_PassingScore",
            table: "Semesters",
            sql: "[PassingScore] IS NULL OR ([PassingScore] >= 0 AND [PassingScore] <= 10)");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_Semesters_PassingScore",
            table: "Semesters");
        migrationBuilder.DropColumn(name: "PassingScore", table: "Semesters");
    }
}
