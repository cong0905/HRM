using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using HRM.BLL.Interfaces;
using HRM.BLL.Services;
using HRM.Common.DTOs;

namespace HRM.GUI.Integration;

internal sealed class ApiAttendanceService(HrmApiSession api, ChamCongService legacy, NhanVienService employees) : IChamCongService
{
    private const string Attendance = "/api/v1/attendance";
    private const string Networks = Attendance + "/networks";
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
    private sealed record Page<T>(T[] Items, int TotalCount);
    private sealed record Employee(Guid Id, string EmployeeCode, string FullName, string? DepartmentName, string? PositionName);
    private sealed record Day(Guid EmployeeId, DateOnly BusinessDate, DateTimeOffset CheckInUtc,
        DateTimeOffset? CheckOutUtc, string EligibleMinutes, string LateMinutes, string Status, string RowVersion);
    private sealed record Leave(DateOnly StartDate, DateOnly EndDate, string Status);
    private sealed record Problem(string? ErrorCode, string? Detail);
    private sealed record NetworkStatus(bool EnforcementEnabled, bool CanClock);
    private sealed record NetworkRule(int Id, string Rule, string? Note, DateTime CreatedAt);
    private sealed record NetworkList(bool Available, NetworkRule[] Rules);

    public bool UsesSharedAttendance => true;

    public async Task<bool> IsCurrentNetworkAllowedAsync()
    {
        using var response = await api.SendAsync(HttpMethod.Get, $"{Attendance}/me/network");
        if (response.StatusCode != HttpStatusCode.NotFound)
        {
            var status = await ReadAsync<NetworkStatus>(response);
            if (status.EnforcementEnabled) return status.CanClock;
        }
        return await legacy.IsCurrentNetworkAllowedAsync();
    }
    public async Task<List<ChamCongWhitelistDTO>> GetWhitelistAsync()
    {
        using var response = await api.SendAsync(HttpMethod.Get, Networks);
        var list = await ReadAsync<NetworkList>(response);
        if (!list.Available) throw new InvalidOperationException("Danh sách mạng chấm công chưa được cấu hình trên máy chủ.");
        return list.Rules.Select(rule => new ChamCongWhitelistDTO
        {
            MaWhitelist = rule.Id, Rule = rule.Rule, GhiChu = rule.Note, NgayTao = rule.CreatedAt
        }).ToList();
    }

    public async Task AddWhitelistAsync(ChamCongWhitelistCreateDTO dto)
    {
        using var response = await api.SendAsync(HttpMethod.Post, Networks, new { dto.Rule, Note = dto.GhiChu });
        await ReadAsync<NetworkRule>(response);
    }

    public async Task RemoveWhitelistAsync(int maWhitelist)
    {
        using var response = await api.SendAsync(HttpMethod.Delete, $"{Networks}/{maWhitelist}");
        if (!response.IsSuccessStatusCode) await ReadAsync<NetworkRule>(response);
    }

    public async Task<LichChamCongDTO?> GetTodayShiftAsync()
    {
        using var response = await api.SendAsync(HttpMethod.Get, $"{Attendance}/me/shift");
        return response.StatusCode == HttpStatusCode.NotFound ? null : await ReadAsync<LichChamCongDTO>(response);
    }

    public Task<ChamCongDTO?> CheckInAsync(int maNhanVien, string? hwid = null) => ClockAsync("check-in", maNhanVien);
    public Task<ChamCongDTO?> CheckOutAsync(int maNhanVien, string? hwid = null) => ClockAsync("check-out", maNhanVien);

    private async Task<ChamCongDTO?> ClockAsync(string action, int desktopEmployeeId)
    {
        using var response = await api.SendAsync(HttpMethod.Post, $"{Attendance}/me/{action}",
            new { }, Guid.NewGuid().ToString());
        return View(await ReadAsync<Day>(response), desktopEmployeeId, null);
    }

    public async Task<ChamCongDTO?> GetTodayAsync(int maNhanVien)
    {
        using var response = await api.SendAsync(HttpMethod.Get, $"{Attendance}/me/today");
        if (response.StatusCode == HttpStatusCode.NotFound &&
            (await response.Content.ReadFromJsonAsync<Problem>())?.ErrorCode == "attendance.not_found") return null;
        return View(await ReadAsync<Day>(response), maNhanVien, null);
    }

    public async Task<bool> HasApprovedLeaveOnDateAsync(int maNhanVien, DateTime ngay)
    {
        var day = DateOnly.FromDateTime(ngay);
        var leaves = await PagesAsync<Leave>("/api/v1/me/leave-requests");
        return leaves.Any(leave => leave.Status == "Approved" && leave.StartDate <= day && leave.EndDate >= day);
    }

    public async Task<List<ChamCongDTO>> GetHistoryAsync(int maNhanVien, DateTime tuNgay, DateTime denNgay)
    {
        var from = DateOnly.FromDateTime(tuNgay);
        var to = DateOnly.FromDateTime(denNgay);
        var rows = await PagesAsync<Day>($"{Attendance}/me/history");
        return rows.Where(row => row.BusinessDate >= from && row.BusinessDate <= to)
            .Select(row => View(row, maNhanVien, null)).ToList();
    }

    public async Task<List<ChamCongDTO>> GetAllInPeriodAsync(DateTime tuNgay, DateTime denNgay)
    {
        var rows = await PagesAsync<Day>($"{Attendance}?from={DateText(tuNgay)}&to={DateText(denNgay)}");
        if (rows.Count == 0) return [];
        var labels = (await PagesAsync<Employee>("/api/v1/employees")).ToDictionary(employee => employee.Id);
        var desktopIds = (await employees.GetAllAsync()).Where(employee => !string.IsNullOrWhiteSpace(employee.MaNV))
            .ToDictionary(employee => employee.MaNV!, employee => employee.MaNhanVien, StringComparer.OrdinalIgnoreCase);
        return rows.Select(row =>
        {
            var employee = labels.GetValueOrDefault(row.EmployeeId);
            return View(row, employee is null ? 0 : desktopIds.GetValueOrDefault(employee.EmployeeCode), employee);
        }).ToList();
    }

    public async Task<List<DateTime>> GetDistinctAttendanceDatesInMonthAsync(int maNhanVien, int year, int month)
    {
        var start = new DateTime(year, month, 1);
        return Dates(await GetHistoryAsync(maNhanVien, start, start.AddMonths(1).AddDays(-1)));
    }

    public async Task<List<DateTime>> GetDistinctAttendanceDatesInMonthAllAsync(int year, int month)
    {
        var start = new DateTime(year, month, 1);
        return Dates(await GetAllInPeriodAsync(start, start.AddMonths(1).AddDays(-1)));
    }

    private static List<DateTime> Dates(List<ChamCongDTO> rows) => rows.Select(row => row.NgayChamCong).Distinct().Order().ToList();

    public async Task<ChamCongDTO> AddByAdminAsync(int maNhanVien, ChamCongAdminUpdateDTO dto)
    {
        var desktop = await employees.GetByIdAsync(maNhanVien);
        var employee = (await PagesAsync<Employee>("/api/v1/employees")).SingleOrDefault(candidate =>
            string.Equals(candidate.EmployeeCode, desktop?.MaNV, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("Không tìm thấy hồ sơ nhân viên dùng chung.");
        var (checkInUtc, checkOutUtc, reason) = Input(dto);
        using var response = await api.SendAsync(HttpMethod.Post, $"{Attendance}/employees/{employee.Id}/days/{DateText(dto.NgayChamCong)}",
            new { checkInUtc, checkOutUtc, reason }, Guid.NewGuid().ToString());
        return View(await ReadAsync<Day>(response), maNhanVien, employee);
    }

    public async Task UpdateByAdminAsync(ChamCongDTO row, ChamCongAdminUpdateDTO dto)
    {
        if (row.ApiEmployeeId is not Guid employeeId || string.IsNullOrEmpty(row.RowVersion))
            throw new InvalidOperationException("Tải lại danh sách trước khi sửa ngày công.");
        var (checkInUtc, checkOutUtc, reason) = Input(dto);
        using var response = await api.SendAsync(HttpMethod.Post, $"{Attendance}/employees/{employeeId}/days/{DateText(row.NgayChamCong)}/adjust",
            new { checkInUtc, checkOutUtc, reason, row.RowVersion }, Guid.NewGuid().ToString());
        await ReadAsync<Day>(response);
    }

    public Task UpdateByAdminAsync(int maChamCong, ChamCongAdminUpdateDTO dto) =>
        Task.FromException(new InvalidOperationException("Tải lại danh sách trước khi sửa ngày công."));

    private static (DateTimeOffset CheckIn, DateTimeOffset? CheckOut, string Reason) Input(ChamCongAdminUpdateDTO dto)
    {
        if (dto.GioVao is not TimeSpan start) throw new InvalidOperationException("Nhập giờ vào.");
        var reason = dto.GhiChu?.Trim() ?? "";
        if (reason.Length < 10) throw new InvalidOperationException("Nhập lý do ít nhất 10 ký tự.");
        var date = DateTime.SpecifyKind(dto.NgayChamCong.Date, DateTimeKind.Unspecified);
        return (new DateTimeOffset(date + start, VietnamOffset),
            dto.GioRa is TimeSpan end ? new DateTimeOffset(date + end, VietnamOffset) : null, reason);
    }

    private static string DateText(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static ChamCongDTO View(Day day, int desktopId, Employee? employee) => new()
    {
        ApiEmployeeId = day.EmployeeId, RowVersion = day.RowVersion, MaNhanVien = desktopId,
        MaNV = employee?.EmployeeCode, TenNhanVien = employee?.FullName,
        TenPhongBan = employee?.DepartmentName, TenChucVu = employee?.PositionName,
        NgayChamCong = day.BusinessDate.ToDateTime(TimeOnly.MinValue),
        GioVao = day.CheckInUtc.ToOffset(VietnamOffset).TimeOfDay,
        GioRa = day.CheckOutUtc?.ToOffset(VietnamOffset).TimeOfDay,
        TongGioLam = day.CheckOutUtc is null ? null : decimal.Parse(day.EligibleMinutes, CultureInfo.InvariantCulture) / 60m,
        TrangThai = day.Status switch
        {
            "Corrected" => "Đã điều chỉnh",
            "CheckedIn" => "Đang trong ca",
            "MissingCheckout" or "Incomplete" => "Thiếu giờ ra",
            "Complete" when decimal.Parse(day.LateMinutes, CultureInfo.InvariantCulture) > 0 => "Đi muộn",
            "Complete" => "Bình thường",
            _ => day.Status
        }
    };

    private async Task<List<T>> PagesAsync<T>(string path)
    {
        var result = new List<T>();
        var separator = path.Contains('?') ? '&' : '?';
        for (int number = 1; ; number++)
        {
            using var response = await api.SendAsync(HttpMethod.Get, $"{path}{separator}page={number}&pageSize=100");
            var page = await ReadAsync<Page<T>>(response);
            result.AddRange(page.Items);
            if (page.Items.Length == 0 || result.Count >= page.TotalCount) return result;
        }
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response) where T : class
    {
        if (response.IsSuccessStatusCode)
            return await response.Content.ReadFromJsonAsync<T>() ?? throw new InvalidOperationException("API chấm công không trả dữ liệu.");
        var problem = await response.Content.ReadFromJsonAsync<Problem>();
        throw new InvalidOperationException(problem?.ErrorCode switch
        {
            "attendance.already_exists" => "Ngày công đã tồn tại. Tải lại danh sách để điều chỉnh.",
            "attendance.self_adjustment_forbidden" => "Bạn không có quyền thêm hoặc sửa công của chính mình.",
            "resource.conflict" => "Ngày công đã thay đổi. Tải lại danh sách trước khi lưu.",
            _ => problem?.Detail ?? "Không thể hoàn thành thao tác chấm công."
        });
    }
}
