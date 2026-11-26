using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class SeparateStudentAndLecturerProfiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LecturerProfiles",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StaffCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    ResearchAreas = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SupervisorCapacity = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LecturerProfiles", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_LecturerProfiles_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StudentProfiles",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Major = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    GPA = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: true),
                    CompletedCredits = table.Column<int>(type: "int", nullable: true),
                    Skills = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Interests = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CvStoredFileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentProfiles", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_StudentProfiles_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql("""
                INSERT INTO [StudentProfiles] ([UserId], [StudentCode], [Major], [GPA], [CompletedCredits], [Skills], [Interests], [CvStoredFileName])
                SELECT [u].[Id], [u].[StudentCode], [u].[Major], [u].[GPA], [u].[CompletedCredits], [u].[Skills], [u].[Interests], [u].[CvStoredFileName]
                FROM [Users] AS [u]
                WHERE EXISTS (
                    SELECT 1 FROM [AspNetUserRoles] AS [ur]
                    INNER JOIN [Roles] AS [r] ON [r].[Id] = [ur].[RoleId]
                    WHERE [ur].[UserId] = [u].[Id] AND [r].[Name] = N'Student'
                ) OR [u].[StudentCode] IS NOT NULL OR [u].[Major] <> N'' OR [u].[GPA] IS NOT NULL
                    OR [u].[CompletedCredits] IS NOT NULL OR [u].[Skills] <> N'' OR [u].[Interests] <> N'' OR [u].[CvStoredFileName] IS NOT NULL;

                INSERT INTO [LecturerProfiles] ([UserId], [StaffCode], [ResearchAreas], [SupervisorCapacity])
                SELECT [u].[Id], [u].[StaffCode], [u].[ResearchAreas], [u].[SupervisorCapacity]
                FROM [Users] AS [u]
                WHERE EXISTS (
                    SELECT 1 FROM [AspNetUserRoles] AS [ur]
                    INNER JOIN [Roles] AS [r] ON [r].[Id] = [ur].[RoleId]
                    WHERE [ur].[UserId] = [u].[Id] AND [r].[Name] = N'Lecturer'
                ) OR [u].[StaffCode] IS NOT NULL OR [u].[ResearchAreas] <> N'' OR [u].[SupervisorCapacity] IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE [u]
                SET [u].[StudentCode] = [p].[StudentCode], [u].[Major] = [p].[Major], [u].[GPA] = [p].[GPA],
                    [u].[CompletedCredits] = [p].[CompletedCredits], [u].[Skills] = [p].[Skills],
                    [u].[Interests] = [p].[Interests], [u].[CvStoredFileName] = [p].[CvStoredFileName]
                FROM [Users] AS [u] INNER JOIN [StudentProfiles] AS [p] ON [p].[UserId] = [u].[Id];

                UPDATE [u]
                SET [u].[StaffCode] = [p].[StaffCode], [u].[ResearchAreas] = [p].[ResearchAreas],
                    [u].[SupervisorCapacity] = [p].[SupervisorCapacity]
                FROM [Users] AS [u] INNER JOIN [LecturerProfiles] AS [p] ON [p].[UserId] = [u].[Id];
                """);
            migrationBuilder.DropTable(
                name: "LecturerProfiles");

            migrationBuilder.DropTable(
                name: "StudentProfiles");

        }
    }
}
