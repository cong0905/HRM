using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HRM.Next.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SharedDesktopPerformance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LegacyId",
                schema: "personnel",
                table: "ReviewPeriods",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AttendanceRate",
                schema: "personnel",
                table: "EmployeeReviews",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "HoursRate",
                schema: "personnel",
                table: "EmployeeReviews",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "HoursWorked",
                schema: "personnel",
                table: "EmployeeReviews",
                type: "decimal(7,2)",
                precision: 7,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LegacyId",
                schema: "personnel",
                table: "EmployeeReviews",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PunctualityRate",
                schema: "personnel",
                table: "EmployeeReviews",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ReviewedOn",
                schema: "personnel",
                table: "EmployeeReviews",
                type: "date",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReviewPeriods_LegacyId",
                schema: "personnel",
                table: "ReviewPeriods",
                column: "LegacyId",
                unique: true,
                filter: "[LegacyId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeReviews_LegacyId",
                schema: "personnel",
                table: "EmployeeReviews",
                column: "LegacyId",
                unique: true,
                filter: "[LegacyId] IS NOT NULL");

            migrationBuilder.Sql("""
                IF OBJECT_ID(N'dbo.KyDanhGia', N'U') IS NULL AND OBJECT_ID(N'dbo.HieuSuatNhanVien', N'U') IS NULL
                    RETURN;

                IF OBJECT_ID(N'dbo.KyDanhGia', N'U') IS NULL OR OBJECT_ID(N'dbo.HieuSuatNhanVien', N'U') IS NULL
                    OR OBJECT_ID(N'dbo.NhanVien', N'U') IS NULL
                    THROW 51034, 'Incomplete Windows performance schema.', 1;

                IF EXISTS (
                    SELECT 1 FROM dbo.HieuSuatNhanVien review
                    LEFT JOIN dbo.KyDanhGia period ON period.MaKyDanhGia = review.MaKyDanhGia
                    LEFT JOIN dbo.NhanVien employee ON employee.MaNhanVien = review.MaNhanVien
                    LEFT JOIN personnel.EmployeeProfiles profile ON profile.EmployeeCode = employee.MaNV
                    WHERE period.MaKyDanhGia IS NULL OR profile.Id IS NULL
                ) THROW 51035, 'A Windows review has no shared employee or review period.', 1;

                INSERT personnel.ReviewPeriods (Id, LegacyId, Name, StartDate, EndDate, IsClosed)
                SELECT NEWID(), source.MaKyDanhGia, source.TenKyDanhGia,
                       CONVERT(date, source.NgayBatDau), CONVERT(date, source.NgayKetThuc),
                       CASE WHEN source.TrangThai = N'Đã khóa' THEN 1 ELSE 0 END
                FROM dbo.KyDanhGia source
                WHERE NOT EXISTS (SELECT 1 FROM personnel.ReviewPeriods existing WHERE existing.LegacyId = source.MaKyDanhGia);

                INSERT personnel.EmployeeReviews (Id, LegacyId, ReviewPeriodId, EmployeeId,
                    KpiScore, DeadlineScore, AttendanceScore, AttendanceRate, HoursRate, PunctualityRate, HoursWorked, ReviewedOn, Notes)
                SELECT NEWID(), source.MaHieuSuat, period.Id, profile.Id,
                       source.DiemKPI, source.TyLeHoanThanhDeadline, source.DiemChuyenCan, source.TyLeDiLam, source.TyLeGioLam,
                       source.TyLeDungGio, source.SoGioLamViec, CONVERT(date, source.NgayDanhGia), source.NhanXetCuaQuanLy
                FROM dbo.HieuSuatNhanVien source
                JOIN personnel.ReviewPeriods period ON period.LegacyId = source.MaKyDanhGia
                JOIN dbo.NhanVien employee ON employee.MaNhanVien = source.MaNhanVien
                JOIN personnel.EmployeeProfiles profile ON profile.EmployeeCode = employee.MaNV
                WHERE NOT EXISTS (SELECT 1 FROM personnel.EmployeeReviews existing WHERE existing.LegacyId = source.MaHieuSuat);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ReviewPeriods_LegacyId",
                schema: "personnel",
                table: "ReviewPeriods");

            migrationBuilder.DropIndex(
                name: "IX_EmployeeReviews_LegacyId",
                schema: "personnel",
                table: "EmployeeReviews");

            migrationBuilder.DropColumn(
                name: "LegacyId",
                schema: "personnel",
                table: "ReviewPeriods");

            migrationBuilder.DropColumn(
                name: "AttendanceRate",
                schema: "personnel",
                table: "EmployeeReviews");

            migrationBuilder.DropColumn(
                name: "HoursRate",
                schema: "personnel",
                table: "EmployeeReviews");

            migrationBuilder.DropColumn(
                name: "HoursWorked",
                schema: "personnel",
                table: "EmployeeReviews");

            migrationBuilder.DropColumn(
                name: "LegacyId",
                schema: "personnel",
                table: "EmployeeReviews");

            migrationBuilder.DropColumn(
                name: "PunctualityRate",
                schema: "personnel",
                table: "EmployeeReviews");

            migrationBuilder.DropColumn(
                name: "ReviewedOn",
                schema: "personnel",
                table: "EmployeeReviews");
        }
    }
}
