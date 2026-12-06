using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HRM.Next.Api.Controllers;
using HRM.Next.Application.Authorization;
using HRM.Next.Domain.Attendance;
using HRM.Next.Domain.Calendar;
using HRM.Next.Domain.Personnel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace HRM.Next.Tests.Integration;

public sealed partial class FoundationSqlTests
{
    [Fact]
    public async Task SharedPerformanceImportsWindowsSnapshotsAndUsesSharedAttendance()
    {
        await using var harness = new AuthHarness(sql.ConnectionString);
        var admin = await CreateUserWithRolesAsync(harness, "performance-admin", HrmRoles.SystemAdmin);
        var staff = await CreateUserWithRolesAsync(harness, "performance-employee", HrmRoles.Employee);
        var employee = await CreateEmployeeProfileAsync(harness, staff, "Nhân viên kiểm thử hiệu suất", "001200000641");
        await using var db = sql.CreateContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261201040027_RecruitmentEmployeeLink");
        var hadRoster = await db.Database.SqlQueryRaw<int>(
            "SELECT CASE WHEN OBJECT_ID(N'dbo.NhanVien', N'U') IS NULL THEN 0 ELSE 1 END AS Value").SingleAsync() == 1;
        if (!hadRoster)
            await db.Database.ExecuteSqlRawAsync("CREATE TABLE dbo.NhanVien (MaNhanVien int NOT NULL PRIMARY KEY, MaNV nvarchar(50) NOT NULL);");

        var testDay = new DateOnly(2032, 3, 1);
        var calendar = new WorkCalendarDefinition("shared-performance-test", CalendarMath.TimeZoneId,
            new TimeOnly(8, 0), new TimeOnly(16, 0), [], [testDay.DayOfWeek], []);
        var calendarVersion = new WorkCalendarVersion
        {
            Id = Guid.NewGuid(), EffectiveFrom = testDay, DefinitionJson = JsonSerializer.Serialize(calendar),
            CreatedAtUtc = harness.Clock.GetUtcNow()
        };
        try
        {
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TABLE dbo.KyDanhGia (MaKyDanhGia int NOT NULL PRIMARY KEY, TenKyDanhGia nvarchar(100) NOT NULL,
                    NgayBatDau datetime NOT NULL, NgayKetThuc datetime NOT NULL, TrangThai nvarchar(20));
                CREATE TABLE dbo.HieuSuatNhanVien (MaHieuSuat int NOT NULL PRIMARY KEY, MaKyDanhGia int NOT NULL,
                    MaNhanVien int NOT NULL, DiemKPI decimal(5,2), TyLeHoanThanhDeadline decimal(5,2), DiemChuyenCan decimal(5,2),
                    TyLeDiLam decimal(5,2), TyLeGioLam decimal(5,2), TyLeDungGio decimal(5,2), SoGioLamViec decimal(7,2),
                    NgayDanhGia datetime NOT NULL, NhanXetCuaQuanLy nvarchar(1000));
                INSERT dbo.KyDanhGia VALUES (645, N'Kỳ Windows đã khóa', '20261101', '20261130', N'Đã khóa');
                INSERT dbo.HieuSuatNhanVien VALUES (646, 645, 647, 95, 90, 80, 75, 100, 80, 25.5, '20261123', N'Nhận xét từ Windows');
                """);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT dbo.NhanVien (MaNhanVien, MaNV) VALUES (647, {employee.EmployeeCode});");
            await migrator.MigrateAsync();

            var oldPeriod = await db.ReviewPeriods.SingleAsync(row => row.LegacyId == 645);
            var imported = await db.EmployeeReviews.SingleAsync(row => row.LegacyId == 646);
            Assert.True(oldPeriod.IsClosed);
            Assert.Equal(employee.Id, imported.EmployeeId);
            Assert.Equal(oldPeriod.Id, imported.ReviewPeriodId);
            Assert.Equal(new DateOnly(2026, 11, 23), imported.ReviewedOn);
            Assert.Equal(25.50m, imported.HoursWorked);
            Assert.Equal(75m, imported.AttendanceRate);
            Assert.Equal(100m, imported.HoursRate);
            Assert.Equal(80m, imported.PunctualityRate);
            Assert.Equal(89m, imported.TotalScore);
            Assert.Equal("Nhận xét từ Windows", imported.Notes);

            db.WorkCalendarVersions.Add(calendarVersion);
            db.AttendanceSummaries.Add(new AttendanceSummary
            {
                Id = Guid.NewGuid(), EmployeeId = employee.Id, BusinessDate = testDay,
                CalendarVersionId = calendarVersion.Id, CalendarDefinitionJson = calendarVersion.DefinitionJson,
                CheckInUtc = new DateTimeOffset(2032, 3, 1, 1, 0, 0, TimeSpan.Zero),
                CheckOutUtc = new DateTimeOffset(2032, 3, 1, 7, 0, 0, TimeSpan.Zero),
                Phase = "Closed", EligibleMinutes = 360m, LateMinutes = 0m, UpdatedAtUtc = harness.Clock.GetUtcNow()
            });
            await db.SaveChangesAsync();

            using var adminClient = await BearerClientAsync(harness, admin);
            using var staffClient = await BearerClientAsync(harness, staff);
            using var denied = await staffClient.GetAsync("/api/v1/performance/reviews");
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
            using var periodWrite = await adminClient.PostAsJsonAsync("/api/v1/performance/periods",
                new ReviewPeriodInput("Kỳ đánh giá dùng chung", testDay, testDay, false));
            Assert.Equal(HttpStatusCode.Created, periodWrite.StatusCode);
            var period = (await periodWrite.Content.ReadFromJsonAsync<ReviewPeriod>(LeaveJsonOptions))!;
            var input = new EmployeeReviewInput(employee.Id, period.Id, 80m, 90m, 10m, "Tính từ công chung",
                ReviewedOn: testDay, UseAttendance: true);

            using var invalidDate = await adminClient.PostAsJsonAsync("/api/v1/performance/reviews",
                input with { ReviewedOn = testDay.AddDays(1) }, LeaveJsonOptions);
            Assert.Equal("performance.review_date", (await ProblemAsync(invalidDate, HttpStatusCode.BadRequest)).GetProperty("errorCode").GetString());
            using var write = await adminClient.PostAsJsonAsync("/api/v1/performance/reviews", input, LeaveJsonOptions);
            Assert.Equal(HttpStatusCode.Created, write.StatusCode);
            var shared = (await write.Content.ReadFromJsonAsync<EmployeeReview>(LeaveJsonOptions))!;
            Assert.Equal(90m, shared.AttendanceScore);
            Assert.Equal(6m, shared.HoursWorked);
            Assert.Equal(75m, shared.HoursRate);
            Assert.Equal(86m, shared.TotalScore);
            Assert.Equal(.15m, shared.PerformanceBonusRate);

            using var locked = await adminClient.PutAsJsonAsync($"/api/v1/performance/reviews/{imported.Id}",
                input with { ReviewPeriodId = oldPeriod.Id, ReviewedOn = imported.ReviewedOn, RowVersion = imported.RowVersion }, LeaveJsonOptions);
            Assert.Equal(HttpStatusCode.Conflict, locked.StatusCode);
            using var csv = await adminClient.GetAsync("/api/v1/performance/reviews/export");
            var exported = await csv.Content.ReadAsStringAsync();
            Assert.Contains("Ngày đánh giá,Giờ làm việc", exported);
            Assert.Contains("Nhận xét từ Windows", exported);
        }
        finally
        {
            await db.EmployeeReviews.Where(row => row.EmployeeId == employee.Id).ExecuteDeleteAsync();
            await db.ReviewPeriods.Where(row => row.LegacyId == 645 || row.Name == "Kỳ đánh giá dùng chung").ExecuteDeleteAsync();
            await db.AttendanceSummaries.Where(row => row.CalendarVersionId == calendarVersion.Id).ExecuteDeleteAsync();
            await db.WorkCalendarVersions.Where(row => row.Id == calendarVersion.Id).ExecuteDeleteAsync();
            await db.Database.ExecuteSqlRawAsync("DROP TABLE IF EXISTS dbo.HieuSuatNhanVien; DROP TABLE IF EXISTS dbo.KyDanhGia; DELETE dbo.NhanVien WHERE MaNhanVien = 647;");
            if (!hadRoster) await db.Database.ExecuteSqlRawAsync("DROP TABLE dbo.NhanVien;");
        }
    }
}
