using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class ReplaceWithCourseClasses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SemesterClassAdvisors");

            migrationBuilder.AddColumn<Guid>(
                name: "CourseClassId",
                table: "SemesterStudentRecords",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CourseClasses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SemesterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    LecturerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CourseClasses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CourseClasses_Semesters_SemesterId",
                        column: x => x.SemesterId,
                        principalTable: "Semesters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CourseClasses_Users_LecturerId",
                        column: x => x.LecturerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SemesterStudentRecords_CourseClassId",
                table: "SemesterStudentRecords",
                column: "CourseClassId");

            migrationBuilder.CreateIndex(
                name: "IX_CourseClasses_LecturerId",
                table: "CourseClasses",
                column: "LecturerId");

            migrationBuilder.CreateIndex(
                name: "IX_CourseClasses_SemesterId_Name",
                table: "CourseClasses",
                columns: new[] { "SemesterId", "Name" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_SemesterStudentRecords_CourseClasses_CourseClassId",
                table: "SemesterStudentRecords",
                column: "CourseClassId",
                principalTable: "CourseClasses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SemesterStudentRecords_CourseClasses_CourseClassId",
                table: "SemesterStudentRecords");

            migrationBuilder.DropTable(
                name: "CourseClasses");

            migrationBuilder.DropIndex(
                name: "IX_SemesterStudentRecords_CourseClassId",
                table: "SemesterStudentRecords");

            migrationBuilder.DropColumn(
                name: "CourseClassId",
                table: "SemesterStudentRecords");

            migrationBuilder.CreateTable(
                name: "SemesterClassAdvisors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AcademicClassId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LecturerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SemesterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SemesterClassAdvisors", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SemesterClassAdvisors_AcademicCatalogEntries_AcademicClassId",
                        column: x => x.AcademicClassId,
                        principalTable: "AcademicCatalogEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SemesterClassAdvisors_Semesters_SemesterId",
                        column: x => x.SemesterId,
                        principalTable: "Semesters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SemesterClassAdvisors_Users_LecturerId",
                        column: x => x.LecturerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SemesterClassAdvisors_AcademicClassId",
                table: "SemesterClassAdvisors",
                column: "AcademicClassId");

            migrationBuilder.CreateIndex(
                name: "IX_SemesterClassAdvisors_LecturerId",
                table: "SemesterClassAdvisors",
                column: "LecturerId");

            migrationBuilder.CreateIndex(
                name: "IX_SemesterClassAdvisors_SemesterId_AcademicClassId",
                table: "SemesterClassAdvisors",
                columns: new[] { "SemesterId", "AcademicClassId" },
                unique: true);
        }
    }
}
