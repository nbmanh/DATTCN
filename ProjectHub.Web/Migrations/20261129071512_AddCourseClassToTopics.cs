using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddCourseClassToTopics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CourseClassId",
                table: "Topics",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.Sql("""
                IF COL_LENGTH('Topics', 'IsTeamSizeFixed') IS NULL
                    ALTER TABLE Topics ADD IsTeamSizeFixed bit NOT NULL CONSTRAINT DF_Topics_IsTeamSizeFixed DEFAULT (0);
                IF COL_LENGTH('Topics', 'MinMembersPerTeam') IS NULL
                    ALTER TABLE Topics ADD MinMembersPerTeam int NOT NULL CONSTRAINT DF_Topics_MinMembersPerTeam DEFAULT (0);
                """);

            migrationBuilder.Sql("""
                UPDATE topic
                SET CourseClassId = assignedClass.Id
                FROM Topics AS topic
                CROSS APPLY (
                    SELECT TOP (1) candidate.Id
                    FROM CourseClasses AS candidate
                    WHERE candidate.SemesterId = topic.SemesterId
                      AND (candidate.LecturerId = topic.LecturerId OR candidate.LecturerId IS NULL)
                    ORDER BY CASE WHEN candidate.LecturerId = topic.LecturerId THEN 0 ELSE 1 END,
                             candidate.Code, candidate.Name
                ) AS assignedClass
                WHERE topic.CourseClassId IS NULL;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Topics_CourseClassId_Status",
                table: "Topics",
                columns: new[] { "CourseClassId", "Status" });

            migrationBuilder.AddForeignKey(
                name: "FK_Topics_CourseClasses_CourseClassId",
                table: "Topics",
                column: "CourseClassId",
                principalTable: "CourseClasses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Topics_CourseClasses_CourseClassId",
                table: "Topics");

            migrationBuilder.DropIndex(
                name: "IX_Topics_CourseClassId_Status",
                table: "Topics");

            migrationBuilder.DropColumn(
                name: "CourseClassId",
                table: "Topics");

        }
    }
}
