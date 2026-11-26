using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class AcademicCohortCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "IX_AcademicCatalogEntries_Kind_Name", table: "AcademicCatalogEntries");
            migrationBuilder.DropCheckConstraint(name: "CK_AcademicCatalogEntries_Kind", table: "AcademicCatalogEntries");

            migrationBuilder.AddColumn<Guid>(name: "AcademicClassId", table: "StudentProfiles", type: "uniqueidentifier", nullable: true);
            migrationBuilder.AddColumn<Guid>(name: "AcademicCohortId", table: "Semesters", type: "uniqueidentifier", nullable: true);
            migrationBuilder.AddColumn<Guid>(name: "AcademicCourseId", table: "Semesters", type: "uniqueidentifier", nullable: true);
            migrationBuilder.AddColumn<string>(name: "Code", table: "AcademicCatalogEntries", type: "nvarchar(40)", maxLength: 40, nullable: true);
            migrationBuilder.AddColumn<Guid>(name: "ParentId", table: "AcademicCatalogEntries", type: "uniqueidentifier", nullable: true);

            migrationBuilder.CreateIndex(name: "IX_StudentProfiles_AcademicClassId", table: "StudentProfiles", column: "AcademicClassId");
            migrationBuilder.CreateIndex(name: "IX_Semesters_AcademicCohortId", table: "Semesters", column: "AcademicCohortId");
            migrationBuilder.CreateIndex(name: "IX_Semesters_AcademicCourseId", table: "Semesters", column: "AcademicCourseId");
            migrationBuilder.CreateIndex(name: "IX_AcademicCatalogEntries_Kind_ParentId_Code", table: "AcademicCatalogEntries", columns: new[] { "Kind", "ParentId", "Code" }, unique: true, filter: "[Code] IS NOT NULL AND [Code] <> N''");
            migrationBuilder.CreateIndex(name: "IX_AcademicCatalogEntries_Kind_ParentId_Name", table: "AcademicCatalogEntries", columns: new[] { "Kind", "ParentId", "Name" }, unique: true, filter: "[ParentId] IS NOT NULL");
            migrationBuilder.CreateIndex(name: "IX_AcademicCatalogEntries_ParentId", table: "AcademicCatalogEntries", column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_AcademicCatalogEntries_Kind_Name",
                table: "AcademicCatalogEntries",
                columns: new[] { "Kind", "Name" },
                unique: true,
                filter: "[ParentId] IS NULL");

            migrationBuilder.Sql("""
                INSERT INTO [AcademicCatalogEntries] ([Id], [Kind], [Name], [IsActive], [CreatedAt])
                SELECT NEWID(), 0, source.[Name], 1, SYSUTCDATETIME()
                FROM (
                    SELECT DISTINCT NULLIF(LTRIM(RTRIM([Department])), N'') AS [Name] FROM [Semesters]
                    UNION
                    SELECT DISTINCT NULLIF(LTRIM(RTRIM([Department])), N'') FROM [Users]
                ) AS source
                WHERE source.[Name] IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM [AcademicCatalogEntries] entry
                                  WHERE entry.[Kind] = 0 AND entry.[ParentId] IS NULL AND entry.[Name] = source.[Name]);

                INSERT INTO [AcademicCatalogEntries] ([Id], [Kind], [Name], [ParentId], [IsActive], [CreatedAt])
                SELECT NEWID(), 1, source.[Major], faculty.[Id], 1, SYSUTCDATETIME()
                FROM (
                    SELECT DISTINCT NULLIF(LTRIM(RTRIM(s.[Department])), N'') AS [Department],
                           NULLIF(LTRIM(RTRIM(s.[Major])), N'') AS [Major] FROM [Semesters] s
                    UNION
                    SELECT DISTINCT NULLIF(LTRIM(RTRIM(u.[Department])), N''),
                           NULLIF(LTRIM(RTRIM(p.[Major])), N'') FROM [Users] u
                    INNER JOIN [StudentProfiles] p ON p.[UserId] = u.[Id]
                ) AS source
                INNER JOIN [AcademicCatalogEntries] faculty ON faculty.[Kind] = 0 AND faculty.[ParentId] IS NULL
                    AND faculty.[Name] = source.[Department]
                WHERE source.[Department] IS NOT NULL AND source.[Major] IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM [AcademicCatalogEntries] major
                                  WHERE major.[Kind] = 1 AND major.[ParentId] = faculty.[Id] AND major.[Name] = source.[Major]);

                INSERT INTO [AcademicCatalogEntries] ([Id], [Kind], [Name], [ParentId], [IsActive], [CreatedAt])
                SELECT NEWID(), 4, source.[Cohort], major.[Id], 1, SYSUTCDATETIME()
                FROM (
                    SELECT DISTINCT NULLIF(LTRIM(RTRIM([Department])), N'') AS [Department],
                           NULLIF(LTRIM(RTRIM([Major])), N'') AS [Major],
                           NULLIF(LTRIM(RTRIM([CohortName])), N'') AS [Cohort] FROM [Semesters]
                ) AS source
                INNER JOIN [AcademicCatalogEntries] faculty ON faculty.[Kind] = 0 AND faculty.[ParentId] IS NULL
                    AND faculty.[Name] = source.[Department]
                INNER JOIN [AcademicCatalogEntries] major ON major.[Kind] = 1 AND major.[ParentId] = faculty.[Id]
                    AND major.[Name] = source.[Major]
                WHERE source.[Department] IS NOT NULL AND source.[Major] IS NOT NULL AND source.[Cohort] IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM [AcademicCatalogEntries] cohort
                                  WHERE cohort.[Kind] = 4 AND cohort.[ParentId] = major.[Id] AND cohort.[Name] = source.[Cohort]);

                INSERT INTO [AcademicCatalogEntries] ([Id], [Kind], [Name], [IsActive], [CreatedAt])
                SELECT NEWID(), 2, source.[Name], 1, SYSUTCDATETIME()
                FROM (SELECT DISTINCT NULLIF(LTRIM(RTRIM([CourseName])), N'') AS [Name] FROM [Semesters]) AS source
                WHERE source.[Name] IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM [AcademicCatalogEntries] course
                                  WHERE course.[Kind] = 2 AND course.[ParentId] IS NULL AND course.[Name] = source.[Name]);

                UPDATE semester SET [AcademicCourseId] = course.[Id]
                FROM [Semesters] semester
                INNER JOIN [AcademicCatalogEntries] course ON course.[Kind] = 2 AND course.[ParentId] IS NULL
                    AND course.[Name] = semester.[CourseName]
                WHERE semester.[AcademicCourseId] IS NULL;

                UPDATE semester SET [AcademicCohortId] = cohort.[Id]
                FROM [Semesters] semester
                INNER JOIN [AcademicCatalogEntries] faculty ON faculty.[Kind] = 0 AND faculty.[ParentId] IS NULL
                    AND faculty.[Name] = LTRIM(RTRIM(semester.[Department]))
                INNER JOIN [AcademicCatalogEntries] major ON major.[Kind] = 1 AND major.[ParentId] = faculty.[Id]
                    AND major.[Name] = LTRIM(RTRIM(semester.[Major]))
                INNER JOIN [AcademicCatalogEntries] cohort ON cohort.[Kind] = 4 AND cohort.[ParentId] = major.[Id]
                    AND cohort.[Name] = LTRIM(RTRIM(semester.[CohortName]))
                WHERE semester.[AcademicCohortId] IS NULL;
                """);

            migrationBuilder.AddForeignKey(
                name: "FK_Semesters_AcademicCatalogEntries_AcademicCohortId",
                table: "Semesters",
                column: "AcademicCohortId",
                principalTable: "AcademicCatalogEntries",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
            migrationBuilder.AddForeignKey(name: "FK_AcademicCatalogEntries_AcademicCatalogEntries_ParentId", table: "AcademicCatalogEntries", column: "ParentId", principalTable: "AcademicCatalogEntries", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
            migrationBuilder.AddForeignKey(name: "FK_Semesters_AcademicCatalogEntries_AcademicCourseId", table: "Semesters", column: "AcademicCourseId", principalTable: "AcademicCatalogEntries", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
            migrationBuilder.AddForeignKey(name: "FK_StudentProfiles_AcademicCatalogEntries_AcademicClassId", table: "StudentProfiles", column: "AcademicClassId", principalTable: "AcademicCatalogEntries", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(name: "FK_AcademicCatalogEntries_AcademicCatalogEntries_ParentId", table: "AcademicCatalogEntries");
            migrationBuilder.DropForeignKey(name: "FK_Semesters_AcademicCatalogEntries_AcademicCohortId", table: "Semesters");
            migrationBuilder.DropForeignKey(name: "FK_Semesters_AcademicCatalogEntries_AcademicCourseId", table: "Semesters");
            migrationBuilder.DropForeignKey(name: "FK_StudentProfiles_AcademicCatalogEntries_AcademicClassId", table: "StudentProfiles");
            migrationBuilder.DropIndex(name: "IX_StudentProfiles_AcademicClassId", table: "StudentProfiles");
            migrationBuilder.DropIndex(name: "IX_Semesters_AcademicCohortId", table: "Semesters");
            migrationBuilder.DropIndex(name: "IX_Semesters_AcademicCourseId", table: "Semesters");
            migrationBuilder.DropIndex(name: "IX_AcademicCatalogEntries_Kind_ParentId_Code", table: "AcademicCatalogEntries");
            migrationBuilder.DropIndex(name: "IX_AcademicCatalogEntries_Kind_ParentId_Name", table: "AcademicCatalogEntries");
            migrationBuilder.DropIndex(name: "IX_AcademicCatalogEntries_ParentId", table: "AcademicCatalogEntries");
            migrationBuilder.DropIndex(name: "IX_AcademicCatalogEntries_Kind_Name", table: "AcademicCatalogEntries");
            migrationBuilder.DropCheckConstraint(name: "CK_AcademicCatalogEntries_Kind", table: "AcademicCatalogEntries");
            migrationBuilder.DropColumn(name: "AcademicClassId", table: "StudentProfiles");
            migrationBuilder.DropColumn(name: "AcademicCohortId", table: "Semesters");
            migrationBuilder.DropColumn(name: "AcademicCourseId", table: "Semesters");
            migrationBuilder.DropColumn(name: "Code", table: "AcademicCatalogEntries");
            migrationBuilder.DropColumn(name: "ParentId", table: "AcademicCatalogEntries");
            migrationBuilder.CreateIndex(name: "IX_AcademicCatalogEntries_Kind_Name", table: "AcademicCatalogEntries", columns: new[] { "Kind", "Name" }, unique: true);
            migrationBuilder.AddCheckConstraint(name: "CK_AcademicCatalogEntries_Kind", table: "AcademicCatalogEntries", sql: "[Kind] >= 0 AND [Kind] <= 3");
        }
    }
}
