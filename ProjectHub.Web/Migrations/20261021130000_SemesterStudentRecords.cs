using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations;

public sealed partial class SemesterStudentRecords : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "SemesterStudentRecords",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SemesterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LecturerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Score = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SemesterStudentRecords", x => x.Id);
                table.CheckConstraint("CK_SemesterStudentRecords_Score", "[Score] IS NULL OR ([Score] >= 0 AND [Score] <= 10)");
                table.ForeignKey(name: "FK_SemesterStudentRecords_Semesters_SemesterId", column: x => x.SemesterId,
                    principalTable: "Semesters", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
                table.ForeignKey(name: "FK_SemesterStudentRecords_Users_StudentId", column: x => x.StudentId,
                    principalTable: "Users", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey(name: "FK_SemesterStudentRecords_Users_LecturerId", column: x => x.LecturerId,
                    principalTable: "Users", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(name: "IX_SemesterStudentRecords_LecturerId", table: "SemesterStudentRecords", column: "LecturerId");
        migrationBuilder.CreateIndex(name: "IX_SemesterStudentRecords_SemesterId_StudentId", table: "SemesterStudentRecords", columns: new[] { "SemesterId", "StudentId" }, unique: true);
        migrationBuilder.CreateIndex(name: "IX_SemesterStudentRecords_StudentId", table: "SemesterStudentRecords", column: "StudentId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "SemesterStudentRecords");
    }
}
