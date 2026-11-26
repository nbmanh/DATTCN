using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectHub.Web.Migrations
{
    /// <inheritdoc />
    public partial class ExceptionRequestAssignment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AssignedToId",
                table: "ExceptionRequests",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExceptionRequests_AssignedToId_Status_ResponseDueAt",
                table: "ExceptionRequests",
                columns: new[] { "AssignedToId", "Status", "ResponseDueAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_ExceptionRequests_Users_AssignedToId",
                table: "ExceptionRequests",
                column: "AssignedToId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ExceptionRequests_Users_AssignedToId",
                table: "ExceptionRequests");

            migrationBuilder.DropIndex(
                name: "IX_ExceptionRequests_AssignedToId_Status_ResponseDueAt",
                table: "ExceptionRequests");

            migrationBuilder.DropColumn(
                name: "AssignedToId",
                table: "ExceptionRequests");
        }
    }
}
