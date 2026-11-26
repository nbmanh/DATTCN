using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class RemoveLegacyUserProfileColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "StudentCode", table: "Users");
            migrationBuilder.DropColumn(name: "Major", table: "Users");
            migrationBuilder.DropColumn(name: "GPA", table: "Users");
            migrationBuilder.DropColumn(name: "CompletedCredits", table: "Users");
            migrationBuilder.DropColumn(name: "Skills", table: "Users");
            migrationBuilder.DropColumn(name: "Interests", table: "Users");
            migrationBuilder.DropColumn(name: "CvStoredFileName", table: "Users");
            migrationBuilder.DropColumn(name: "StaffCode", table: "Users");
            migrationBuilder.DropColumn(name: "ResearchAreas", table: "Users");
            migrationBuilder.DropColumn(name: "SupervisorCapacity", table: "Users");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(name: "StudentCode", table: "Users", type: "nvarchar(30)", maxLength: 30, nullable: true);
            migrationBuilder.AddColumn<string>(name: "Major", table: "Users", type: "nvarchar(150)", maxLength: 150, nullable: false, defaultValue: "");
            migrationBuilder.AddColumn<decimal>(name: "GPA", table: "Users", type: "decimal(3,2)", precision: 3, scale: 2, nullable: true);
            migrationBuilder.AddColumn<int>(name: "CompletedCredits", table: "Users", type: "int", nullable: true);
            migrationBuilder.AddColumn<string>(name: "Skills", table: "Users", type: "nvarchar(max)", nullable: false, defaultValue: "");
            migrationBuilder.AddColumn<string>(name: "Interests", table: "Users", type: "nvarchar(max)", nullable: false, defaultValue: "");
            migrationBuilder.AddColumn<string>(name: "CvStoredFileName", table: "Users", type: "nvarchar(260)", maxLength: 260, nullable: true);
            migrationBuilder.AddColumn<string>(name: "StaffCode", table: "Users", type: "nvarchar(30)", maxLength: 30, nullable: true);
            migrationBuilder.AddColumn<string>(name: "ResearchAreas", table: "Users", type: "nvarchar(max)", nullable: false, defaultValue: "");
            migrationBuilder.AddColumn<int>(name: "SupervisorCapacity", table: "Users", type: "int", nullable: true);
            migrationBuilder.Sql("""
                UPDATE [u] SET [StudentCode] = [p].[StudentCode], [Major] = [p].[Major], [GPA] = [p].[GPA],
                    [CompletedCredits] = [p].[CompletedCredits], [Skills] = [p].[Skills], [Interests] = [p].[Interests],
                    [CvStoredFileName] = [p].[CvStoredFileName]
                FROM [Users] AS [u] INNER JOIN [StudentProfiles] AS [p] ON [p].[UserId] = [u].[Id];
                UPDATE [u] SET [StaffCode] = [p].[StaffCode], [ResearchAreas] = [p].[ResearchAreas],
                    [SupervisorCapacity] = [p].[SupervisorCapacity]
                FROM [Users] AS [u] INNER JOIN [LecturerProfiles] AS [p] ON [p].[UserId] = [u].[Id];
                """);
        }
    }
}
