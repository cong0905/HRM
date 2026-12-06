using System.Diagnostics;
using System.Globalization;
using System.Text;
using HRM.Next.Application.Audit;
using HRM.Next.Application.Authorization;
using HRM.Next.Application.Common;
using HRM.Next.Application.Payroll;
using HRM.Next.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HRM.Next.Infrastructure.Payroll;

public sealed class DesktopPayrollArchive(HrmDbContext db, ISecurityContext security, IAuditRepository audit, TimeProvider clock) : IDesktopPayrollArchive
{
    public async Task<PagedResult<DesktopPayrollRow>> ListAsync(
        int? year, int? month, string? search, PageRequest page, CancellationToken token)
    {
        var rows = await QueryAsync(year, month, search, token);
        if (rows is null) return new([], page.Page, page.PageSize, 0);
        var total = await rows.LongCountAsync(token);
        var items = await Order(rows).Skip(page.Offset).Take(page.PageSize).ToListAsync(token);
        return new(items, page.Page, page.PageSize, total);
    }

    public async Task<PayrollCsvFile> ExportAsync(int? year, int? month, string? search, CancellationToken token)
    {
        if (security.HasPermission(HrmPermissions.PayrollReadAll) && !security.HasPermission(HrmPermissions.PayrollExport))
            throw new PayrollAccessDeniedException();
        var query = await QueryAsync(year, month, search, token);
        var rows = query is null ? [] : await Order(query).Take(1001).ToListAsync(token);
        if (rows.Count > 1000)
            throw new RequestValidationException("payroll.archive_export_limit", "Chọn kỳ hoặc nhân viên để xuất tối đa 1.000 bản ghi mỗi lần.");

        var csv = new StringBuilder("Mã nhân viên,Nhân viên,Tháng,Năm,Lương cơ bản,Ngày làm việc,Giờ làm thêm,Tiền làm thêm,Phụ cấp,Thưởng,Phạt,BHXH,BHYT,BHTN,Thuế TNCN,Tổng thu nhập,Tổng khấu trừ,Thực nhận,Ngày tính,Trạng thái\r\n");
        foreach (var row in rows)
        {
            csv.AppendJoin(',', PayrollReadService.CsvText(row.EmployeeCode), PayrollReadService.CsvText(row.EmployeeName),
                Number(row.Month), Number(row.Year), Number(row.BaseSalary), Number(row.WorkDays),
                Number(row.OvertimeHours), Number(row.OvertimePay), Number(row.Allowances), Number(row.Bonus), Number(row.Penalty),
                Number(row.SocialInsurance), Number(row.HealthInsurance), Number(row.UnemploymentInsurance), Number(row.IncomeTax),
                Number(row.Gross), Number(row.Deductions), Number(row.Net),
                row.CalculatedAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), PayrollReadService.CsvText(row.Status))
                .Append("\r\n");
        }

        await audit.RecordAsync(new()
        {
            Id = Guid.NewGuid(), OccurredAtUtc = clock.GetUtcNow(), ActorId = security.CurrentUserId,
            ActorUsername = security.CurrentUsername, TraceId = Activity.Current?.Id ?? Guid.NewGuid().ToString(),
            Action = "payroll.desktop_archive_exported", EntityName = "DesktopPayrollArchive",
            EntityId = "desktop-payroll", Reason = "Xuất CSV lịch sử lương Windows",
            Payload = AuditMasker.MaskObject(new { year, month, exportedRows = rows.Count })
        }, token);
        var encoding = new UTF8Encoding(true);
        var suffix = year.HasValue && month.HasValue ? FormattableString.Invariant($"-{year:D4}-{month:D2}") : "";
        return new([.. encoding.GetPreamble(), .. encoding.GetBytes(csv.ToString())], $"lich-su-luong-windows{suffix}.csv");
    }

    private static string Number(decimal? value) => value?.ToString("0.##", CultureInfo.InvariantCulture) ?? "";

    private static IQueryable<DesktopPayrollRow> Order(IQueryable<DesktopPayrollRow> rows) =>
        rows.OrderByDescending(row => row.Year).ThenByDescending(row => row.Month)
            .ThenBy(row => row.EmployeeName).ThenBy(row => row.Id);

    private async Task<IQueryable<DesktopPayrollRow>?> QueryAsync(int? year, int? month, string? search, CancellationToken token)
    {
        var user = security.CurrentUserId;
        var all = security.HasPermission(HrmPermissions.PayrollReadAll);
        if (!security.IsAuthenticated || user is null || (!all && !security.HasPermission(HrmPermissions.PayrollReadOwn)))
            throw new PayrollAccessDeniedException();

        if (!db.Database.IsSqlServer() || !await db.Database.SqlQueryRaw<int>("""
            SELECT CASE WHEN OBJECT_ID(N'dbo.BangLuong', N'U') IS NOT NULL
                AND OBJECT_ID(N'dbo.NhanVien', N'U') IS NOT NULL THEN 1 ELSE 0 END AS Value
            """).AnyAsync(value => value == 1, token))
            return null;

        var rows = db.Database.SqlQuery<DesktopPayrollRow>($"""
            SELECT salary.MaBangLuong AS Id, employee.MaNV AS EmployeeCode, employee.HoTen AS EmployeeName,
                   salary.Thang AS Month, salary.Nam AS Year, salary.LuongCoBan AS BaseSalary,
                   salary.SoNgayLamViec AS WorkDays, salary.SoGioLamThem AS OvertimeHours,
                   salary.TienLamThem AS OvertimePay, salary.TongPhuCap AS Allowances,
                   salary.TongThuong AS Bonus, salary.TongPhat AS Penalty, salary.BHXH AS SocialInsurance,
                   salary.BHYT AS HealthInsurance, salary.BHTN AS UnemploymentInsurance, salary.ThueTNCN AS IncomeTax,
                   salary.TongThuNhap AS Gross, salary.TongKhauTru AS Deductions, salary.LuongThucNhan AS Net,
                   salary.NgayTinhLuong AS CalculatedAt, salary.TrangThai AS Status
            FROM dbo.BangLuong salary
            JOIN dbo.NhanVien employee ON employee.MaNhanVien = salary.MaNhanVien
            WHERE ({all} = 1 OR EXISTS (
                SELECT 1 FROM personnel.EmployeeProfiles profile
                WHERE profile.UserId = {user} AND profile.EmployeeCode = employee.MaNV
            ))
            """);
        if (year.HasValue) rows = rows.Where(row => row.Year == year.Value);
        if (month.HasValue) rows = rows.Where(row => row.Month == month.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            rows = rows.Where(row => row.EmployeeCode.Contains(term) || row.EmployeeName.Contains(term));
        }
        return rows;
    }
}
