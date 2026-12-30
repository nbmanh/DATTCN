using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddMilestoneCourseClassId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CourseClassId",
                table: "Milestones",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Milestones_CourseClassId",
                table: "Milestones",
                column: "CourseClassId");

            migrationBuilder.AddForeignKey(
                name: "FK_Milestones_CourseClasses_CourseClassId",
                table: "Milestones",
                column: "CourseClassId",
                principalTable: "CourseClasses",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Milestones_CourseClasses_CourseClassId",
                table: "Milestones");

            migrationBuilder.DropIndex(
                name: "IX_Milestones_CourseClassId",
                table: "Milestones");

            migrationBuilder.DropColumn(
                name: "CourseClassId",
                table: "Milestones");
        }
    }
}
