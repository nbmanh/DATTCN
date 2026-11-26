using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations;

public partial class InternshipFinalGradeWeights : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "InternshipCompanyGradeWeight",
            table: "Semesters",
            type: "decimal(5,2)",
            precision: 5,
            scale: 2,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "InternshipFacultyGradeWeight",
            table: "Semesters",
            type: "decimal(5,2)",
            precision: 5,
            scale: 2,
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_Semesters_InternshipGradeWeights",
            table: "Semesters",
            sql: "([InternshipCompanyGradeWeight] IS NULL AND [InternshipFacultyGradeWeight] IS NULL) OR ([InternshipCompanyGradeWeight] BETWEEN 0 AND 100 AND [InternshipFacultyGradeWeight] BETWEEN 0 AND 100 AND [InternshipCompanyGradeWeight] + [InternshipFacultyGradeWeight] = 100)");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_Semesters_InternshipGradeWeights",
            table: "Semesters");

        migrationBuilder.DropColumn(name: "InternshipCompanyGradeWeight", table: "Semesters");
        migrationBuilder.DropColumn(name: "InternshipFacultyGradeWeight", table: "Semesters");
    }
}
