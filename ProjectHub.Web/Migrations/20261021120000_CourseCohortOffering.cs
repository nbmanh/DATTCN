using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ProjectHub.Web.Data;

#nullable disable

namespace ProjectHub.Web.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261021120000_CourseCohortOffering")]
public sealed class CourseCohortOffering : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "CourseName", table: "Semesters", type: "nvarchar(150)", maxLength: 150,
            nullable: false, defaultValue: "Đồ án chuyên ngành");
        migrationBuilder.AddColumn<string>(
            name: "CohortName", table: "Semesters", type: "nvarchar(80)", maxLength: 80,
            nullable: false, defaultValue: "Chưa phân lớp");
        migrationBuilder.AddColumn<Guid>(
            name: "LecturerId", table: "Semesters", type: "uniqueidentifier", nullable: true);
        migrationBuilder.CreateIndex(
            name: "IX_Semesters_LecturerId", table: "Semesters", column: "LecturerId");
        migrationBuilder.AddForeignKey(
            name: "FK_Semesters_Users_LecturerId", table: "Semesters", column: "LecturerId",
            principalTable: "Users", principalColumn: "Id", onDelete: ReferentialAction.SetNull);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(name: "FK_Semesters_Users_LecturerId", table: "Semesters");
        migrationBuilder.DropIndex(name: "IX_Semesters_LecturerId", table: "Semesters");
        migrationBuilder.DropColumn(name: "CourseName", table: "Semesters");
        migrationBuilder.DropColumn(name: "CohortName", table: "Semesters");
        migrationBuilder.DropColumn(name: "LecturerId", table: "Semesters");
    }
}
