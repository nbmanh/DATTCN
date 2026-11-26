using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class CapstoneGradeWeightChecks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(
                name: "ReviewerGradeWeight",
                table: "Semesters",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)",
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "DefenseGradeWeight",
                table: "Semesters",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)",
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "AdvisorGradeWeight",
                table: "Semesters",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)",
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Semesters_CapstoneGradeWeights",
                table: "Semesters",
                sql: "([AdvisorGradeWeight] IS NULL AND [ReviewerGradeWeight] IS NULL AND [DefenseGradeWeight] IS NULL) OR ([AdvisorGradeWeight] BETWEEN 0 AND 100 AND [ReviewerGradeWeight] BETWEEN 0 AND 100 AND [DefenseGradeWeight] BETWEEN 0 AND 100 AND [AdvisorGradeWeight] + [ReviewerGradeWeight] + [DefenseGradeWeight] = 100)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Semesters_CapstoneGradeWeights",
                table: "Semesters");

            migrationBuilder.AlterColumn<decimal>(
                name: "ReviewerGradeWeight",
                table: "Semesters",
                type: "decimal(18,2)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(5,2)",
                oldPrecision: 5,
                oldScale: 2,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "DefenseGradeWeight",
                table: "Semesters",
                type: "decimal(18,2)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(5,2)",
                oldPrecision: 5,
                oldScale: 2,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "AdvisorGradeWeight",
                table: "Semesters",
                type: "decimal(18,2)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(5,2)",
                oldPrecision: 5,
                oldScale: 2,
                oldNullable: true);
        }
    }
}
