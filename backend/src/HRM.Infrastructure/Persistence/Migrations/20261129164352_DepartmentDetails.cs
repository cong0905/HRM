using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HRM.Next.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DepartmentDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "Budget",
                schema: "personnel",
                table: "Departments",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                schema: "personnel",
                table: "Departments",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "FoundedOn",
                schema: "personnel",
                table: "Departments",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Location",
                schema: "personnel",
                table: "Departments",
                type: "nvarchar(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ManagerId",
                schema: "personnel",
                table: "Departments",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                schema: "personnel",
                table: "Departments",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.Sql("""
                IF OBJECT_ID(N'dbo.PhongBan', N'U') IS NOT NULL
                   AND OBJECT_ID(N'dbo.NhanVien', N'U') IS NOT NULL
                EXEC(N'
                    UPDATE target
                    SET Description = source.MoTaChucNang,
                        Location = source.DiaDiemLamViec,
                        Status = source.TrangThai,
                        Budget = source.NganSach,
                        FoundedOn = CONVERT(date, source.NgayThanhLap),
                        ManagerId = profile.Id
                    FROM personnel.Departments target
                    JOIN dbo.PhongBan source ON target.Name = LTRIM(RTRIM(source.TenPhongBan))
                    LEFT JOIN dbo.NhanVien manager ON manager.MaNhanVien = source.MaTruongPhong
                    LEFT JOIN personnel.EmployeeProfiles profile ON profile.EmployeeCode = manager.MaNV;
                ');
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Departments_ManagerId",
                schema: "personnel",
                table: "Departments",
                column: "ManagerId");

            migrationBuilder.AddForeignKey(
                name: "FK_Departments_EmployeeProfiles_ManagerId",
                schema: "personnel",
                table: "Departments",
                column: "ManagerId",
                principalSchema: "personnel",
                principalTable: "EmployeeProfiles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Departments_EmployeeProfiles_ManagerId",
                schema: "personnel",
                table: "Departments");

            migrationBuilder.DropIndex(
                name: "IX_Departments_ManagerId",
                schema: "personnel",
                table: "Departments");

            migrationBuilder.DropColumn(
                name: "Budget",
                schema: "personnel",
                table: "Departments");

            migrationBuilder.DropColumn(
                name: "Description",
                schema: "personnel",
                table: "Departments");

            migrationBuilder.DropColumn(
                name: "FoundedOn",
                schema: "personnel",
                table: "Departments");

            migrationBuilder.DropColumn(
                name: "Location",
                schema: "personnel",
                table: "Departments");

            migrationBuilder.DropColumn(
                name: "ManagerId",
                schema: "personnel",
                table: "Departments");

            migrationBuilder.DropColumn(
                name: "Status",
                schema: "personnel",
                table: "Departments");
        }
    }
}
