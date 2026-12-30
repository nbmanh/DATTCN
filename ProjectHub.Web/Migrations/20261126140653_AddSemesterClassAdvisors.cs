using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddSemesterClassAdvisors : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SemesterClassAdvisors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SemesterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AcademicClassId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LecturerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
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

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SemesterClassAdvisors");
        }
    }
}
