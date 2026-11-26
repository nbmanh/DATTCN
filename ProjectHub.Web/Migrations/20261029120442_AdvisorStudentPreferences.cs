using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class AdvisorStudentPreferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AdvisorStudentPreferences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SemesterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LecturerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Rank = table.Column<int>(type: "int", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdvisorStudentPreferences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdvisorStudentPreferences_Semesters_SemesterId",
                        column: x => x.SemesterId,
                        principalTable: "Semesters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdvisorStudentPreferences_Users_LecturerId",
                        column: x => x.LecturerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdvisorStudentPreferences_Users_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdvisorStudentPreferences_LecturerId",
                table: "AdvisorStudentPreferences",
                column: "LecturerId");

            migrationBuilder.CreateIndex(
                name: "IX_AdvisorStudentPreferences_SemesterId_LecturerId_Rank",
                table: "AdvisorStudentPreferences",
                columns: new[] { "SemesterId", "LecturerId", "Rank" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AdvisorStudentPreferences_SemesterId_LecturerId_StudentId",
                table: "AdvisorStudentPreferences",
                columns: new[] { "SemesterId", "LecturerId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AdvisorStudentPreferences_StudentId",
                table: "AdvisorStudentPreferences",
                column: "StudentId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AdvisorStudentPreferences");
        }
    }
}
