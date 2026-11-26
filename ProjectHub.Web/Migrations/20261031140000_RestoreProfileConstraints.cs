using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ProjectHub.Web.Data;

#nullable disable

namespace ProjectHub.Web.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261031140000_RestoreProfileConstraints")]
public sealed class RestoreProfileConstraints : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_StudentProfiles_StudentCode",
            table: "StudentProfiles",
            column: "StudentCode",
            unique: true,
            filter: "[StudentCode] IS NOT NULL AND [StudentCode] <> N''");

        migrationBuilder.CreateIndex(
            name: "IX_LecturerProfiles_StaffCode",
            table: "LecturerProfiles",
            column: "StaffCode",
            unique: true,
            filter: "[StaffCode] IS NOT NULL AND [StaffCode] <> N''");

        migrationBuilder.AddCheckConstraint(
            name: "CK_StudentProfiles_GPA",
            table: "StudentProfiles",
            sql: "[GPA] IS NULL OR ([GPA] >= 0 AND [GPA] <= 4)");

        migrationBuilder.AddCheckConstraint(
            name: "CK_StudentProfiles_CompletedCredits",
            table: "StudentProfiles",
            sql: "[CompletedCredits] IS NULL OR ([CompletedCredits] >= 0 AND [CompletedCredits] <= 500)");

        migrationBuilder.AddCheckConstraint(
            name: "CK_LecturerProfiles_SupervisorCapacity",
            table: "LecturerProfiles",
            sql: "[SupervisorCapacity] IS NULL OR ([SupervisorCapacity] >= 0 AND [SupervisorCapacity] <= 100)");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint("CK_StudentProfiles_GPA", "StudentProfiles");
        migrationBuilder.DropCheckConstraint("CK_StudentProfiles_CompletedCredits", "StudentProfiles");
        migrationBuilder.DropCheckConstraint("CK_LecturerProfiles_SupervisorCapacity", "LecturerProfiles");
        migrationBuilder.DropIndex("IX_StudentProfiles_StudentCode", "StudentProfiles");
        migrationBuilder.DropIndex("IX_LecturerProfiles_StaffCode", "LecturerProfiles");
    }
}
