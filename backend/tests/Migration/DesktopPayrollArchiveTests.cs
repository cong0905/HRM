using System.Net;
using System.Net.Http.Json;
using System.Text;
using HRM.Next.Application.Authorization;
using HRM.Next.Application.Common;
using HRM.Next.Application.Payroll;
using HRM.Next.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace HRM.Next.Tests.Integration;

public sealed partial class FoundationSqlTests
{
    [Fact]
    public async Task DesktopPayrollArchiveReadsExactAmountsAndScopesOwnRows()
    {
        await using var harness = new AuthHarness(sql.ConnectionString);
        var employee = await CreateUserWithRolesAsync(harness, "archive-employee", HrmRoles.Employee);
        var payroll = await CreateUserWithRolesAsync(harness, "archive-payroll", HrmRoles.Payroll);
        var admin = await CreateUserWithRolesAsync(harness, "archive-admin", HrmRoles.SystemAdmin);
        var profile = await CreateEmployeeProfileAsync(harness, employee, "Nhân viên kiểm thử lương", "001200000815");
        using var ownClient = await BearerClientAsync(harness, employee);
        using var managerClient = await BearerClientAsync(harness, payroll);
        using var adminClient = await BearerClientAsync(harness, admin);
        const string endpoint = "/api/v1/payroll/desktop-archive";

        var before = await managerClient.GetFromJsonAsync<PagedResult<DesktopPayrollRow>>(endpoint);
        Assert.NotNull(before);
        Assert.Empty(before.Items);
        await using var db = sql.CreateContext();
        await DesktopPayrollArchiveFixture.SeedAsync(db, profile.EmployeeCode, "NV900002");
        try
        {
            using var denied = await adminClient.GetAsync(endpoint);
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
            var own = await ownClient.GetFromJsonAsync<PagedResult<DesktopPayrollRow>>(endpoint);
            Assert.NotNull(own);
            var row = Assert.Single(own.Items);
            Assert.Equal(profile.EmployeeCode, row.EmployeeCode);
            Assert.Equal(0m, row.Net);
            Assert.Equal(100.25m, row.Gross);
            Assert.Equal(100.25m, row.Deductions);
            Assert.Equal(20, row.WorkDays);
            var other = await ownClient.GetFromJsonAsync<PagedResult<DesktopPayrollRow>>(endpoint + "?search=NV900002");
            Assert.NotNull(other);
            Assert.Empty(other.Items);
            var pageTwo = await managerClient.GetFromJsonAsync<PagedResult<DesktopPayrollRow>>(endpoint + "?year=2026&month=3&pageSize=1&page=2");
            Assert.NotNull(pageTwo);
            Assert.Equal(2L, pageTwo.TotalCount);
            Assert.Null(Assert.Single(pageTwo.Items).Net);
            using var invalid = await managerClient.GetAsync(endpoint + "?month=13");
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

            using var exportDenied = await adminClient.GetAsync(endpoint + "/export");
            Assert.Equal(HttpStatusCode.Forbidden, exportDenied.StatusCode);
            using var ownExport = await ownClient.GetAsync(endpoint + "/export?year=2026&month=3");
            Assert.Equal(HttpStatusCode.OK, ownExport.StatusCode);
            Assert.Equal("text/csv", ownExport.Content.Headers.ContentType?.MediaType);
            Assert.Equal("lich-su-luong-windows-2026-03.csv", ownExport.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
            Assert.True(ownExport.Headers.CacheControl?.NoStore);
            var bytes = await ownExport.Content.ReadAsByteArrayAsync();
            Assert.Equal(new byte[] { 0xef, 0xbb, 0xbf }, bytes[..3]);
            var contents = Encoding.UTF8.GetString(bytes);
            Assert.Contains("Archive Alpha", contents, StringComparison.Ordinal);
            Assert.DoesNotContain("Archive Beta", contents, StringComparison.Ordinal);
            Assert.Equal("0", contents.Split("\r\n")[1].Split(',')[17]);

            await db.Database.ExecuteSqlRawAsync("UPDATE dbo.NhanVien SET HoTen=N'=test' WHERE MaNhanVien=2;");
            using var managerExport = await managerClient.GetAsync(endpoint + "/export?search=NV900002");
            Assert.Equal(HttpStatusCode.OK, managerExport.StatusCode);
            var managerCsv = Encoding.UTF8.GetString(await managerExport.Content.ReadAsByteArrayAsync());
            Assert.Contains("\"'=test\"", managerCsv, StringComparison.Ordinal);
            Assert.DoesNotContain("Archive Alpha", managerCsv, StringComparison.Ordinal);
            Assert.Equal("", managerCsv.Split("\r\n")[1].Split(',')[17]);
            Assert.Equal(2, await db.AuditEvents.CountAsync(entry => entry.Action == "payroll.desktop_archive_exported" &&
                (entry.ActorId == employee.Id || entry.ActorId == payroll.Id)));
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("DROP TABLE dbo.BangLuong; DROP TABLE dbo.NhanVien;");
        }
    }
}

public static class DesktopPayrollArchiveFixture
{
    public static async Task SeedAsync(HrmDbContext db, string firstCode, string secondCode)
    {
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE dbo.NhanVien (MaNhanVien int NOT NULL PRIMARY KEY, MaNV nvarchar(50) NOT NULL, HoTen nvarchar(120) NOT NULL);
            CREATE TABLE dbo.BangLuong (
                MaBangLuong int NOT NULL PRIMARY KEY, MaNhanVien int NOT NULL, Thang int NOT NULL, Nam int NOT NULL,
                LuongCoBan decimal(18,2) NOT NULL, SoNgayLamViec int NOT NULL, SoGioLamThem decimal(5,2) NOT NULL,
                TienLamThem decimal(18,2) NOT NULL, TongPhuCap decimal(18,2) NOT NULL, TongThuong decimal(18,2) NOT NULL,
                TongPhat decimal(18,2) NOT NULL, BHXH decimal(18,2) NOT NULL, BHYT decimal(18,2) NOT NULL,
                BHTN decimal(18,2) NOT NULL, ThueTNCN decimal(18,2) NOT NULL, TongThuNhap decimal(18,2) NULL,
                TongKhauTru decimal(18,2) NULL, LuongThucNhan decimal(18,2) NULL, NgayTinhLuong datetime2 NOT NULL,
                TrangThai nvarchar(20) NOT NULL);
            """);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT dbo.NhanVien VALUES (1, {firstCode}, N'Archive Alpha'), (2, {secondCode}, N'Archive Beta');
            INSERT dbo.BangLuong VALUES
              (11, 1, 3, 2026, 100.25, 20, 1.5, 0, 0, 0, 0, 100.25, 0, 0, 0, 100.25, 100.25, 0, '20260331', N'Chờ duyệt'),
              (12, 2, 3, 2026, 150.25, 18, 0, 0, 0, 0, 0, 0, 0, 0, 0, NULL, NULL, NULL, '20260331', N'Chờ duyệt');
            """);
    }
}
