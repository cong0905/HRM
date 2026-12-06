using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HRM.Next.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RecruitmentEmployeeLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "EmployeeProfileId",
                schema: "personnel",
                table: "Candidates",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Candidates_EmployeeProfileId",
                schema: "personnel",
                table: "Candidates",
                column: "EmployeeProfileId",
                unique: true,
                filter: "[EmployeeProfileId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_Candidates_EmployeeProfiles_EmployeeProfileId",
                schema: "personnel",
                table: "Candidates",
                column: "EmployeeProfileId",
                principalSchema: "personnel",
                principalTable: "EmployeeProfiles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Candidates_EmployeeProfiles_EmployeeProfileId",
                schema: "personnel",
                table: "Candidates");

            migrationBuilder.DropIndex(
                name: "IX_Candidates_EmployeeProfileId",
                schema: "personnel",
                table: "Candidates");

            migrationBuilder.DropColumn(
                name: "EmployeeProfileId",
                schema: "personnel",
                table: "Candidates");
        }
    }
}
