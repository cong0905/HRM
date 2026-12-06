using System.Globalization;
using System.Net.Http.Json;
using HRM.BLL.Interfaces;
using HRM.Common.Constants;
using HRM.Common.DTOs;

namespace HRM.GUI.Integration;

internal sealed class ApiLeaveService(HrmApiSession api) : IDonNghiPhepService
{
    private sealed record CatalogType(string Code, string Label, bool Paid);
    private sealed record Page<T>(T[] Items, int TotalCount);
    private sealed record Employee(Guid Id, string EmployeeCode, string FullName, string? DepartmentName, string? PositionName);
    private sealed record Balance(int Year, string AllocatedDays, string UsedDays, string RemainingDays);
    private sealed record CalendarMonth(CalendarDay[] Days);
    private sealed record CalendarDay(DateOnly Date,
        [property: System.Text.Json.Serialization.JsonNumberHandling(System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString)]
        decimal StandardMinutes);
    private sealed record Leave(Guid Id, Guid EmployeeId, DateOnly StartDate, DateOnly EndDate, string Reason, string Status,
        DateTimeOffset CreatedAtUtc, string WorkingDays, string? RowVersion, string LeaveTypeCode, Guid? ApproverId,
        string? DecisionReason, string? CancellationReason);

    private static readonly string[] TypeCodes = ["Annual", "Sick", "Unpaid", "Personal", "Maternity"];

    public async Task<List<LoaiNghiPhepDTO>> GetLoaiNghiPhepAsync() =>
        (await GetAsync<CatalogType[]>("/api/v1/leave-requests/types"))
        .Select(type => new LoaiNghiPhepDTO
        {
            MaLoaiPhep = Array.IndexOf(TypeCodes, type.Code) + 1,
            TenLoaiPhep = type.Label,
            CoLuong = type.Paid,
        }).Where(type => type.MaLoaiPhep > 0).ToList();

    public async Task<SoNgayPhepDTO> GetSoNgayPhepAsync(int maNhanVien, int nam) =>
        await GetOwnLeaveBalanceAsync(nam) ?? new SoNgayPhepDTO { Nam = nam };

    public async Task<SoNgayPhepDTO?> GetOwnLeaveBalanceAsync(int year)
    {
        var balance = (await GetAsync<Balance[]>($"/api/v1/me/leave-balances?year={year}")).SingleOrDefault();
        return balance is null ? null : ViewBalance(balance);
    }

    public bool SupportsLeaveGrant => true;
    public async Task<bool> CanReadOwnLeaveAsync() => (await api.ReadAccessAsync()).Can("leaves.read_own");

    public async Task<List<NgayLichNghiPhepDTO>> GetLeaveCalendarAsync(int year, int month) =>
        (await GetAsync<CalendarMonth>($"/api/v1/work-calendars/months/{year}/{month}")).Days
        .Select(day => new NgayLichNghiPhepDTO(day.Date, day.StandardMinutes > 0)).ToList();

    public async Task<List<NhanVienCapPhepDTO>> GetNhanVienCapPhepAsync() =>
        (await PagesAsync<Employee>("/api/v1/employees"))
        .Select(row => new NhanVienCapPhepDTO(row.Id, row.EmployeeCode, row.FullName))
        .OrderBy(row => row.HoTen, StringComparer.CurrentCultureIgnoreCase).ToList();

    public async Task<SoNgayPhepDTO?> GetQuyPhepNhanVienAsync(Guid employeeId, int year)
    {
        var balance = (await GetAsync<Balance[]>($"/api/v1/leave-balances?employeeId={employeeId:D}&year={year}")).SingleOrDefault();
        return balance is null ? null : ViewBalance(balance);
    }

    public async Task CapQuyPhepAsync(Guid employeeId, int year, decimal days, string reason, string key)
    {
        using var response = await api.SendAsync(HttpMethod.Post, "/api/v1/leave-balances/grant",
            new { EmployeeId = employeeId, Year = year, Days = days.ToString(CultureInfo.InvariantCulture), Reason = reason }, key);
        await EnsureAsync(response);
    }

    private static SoNgayPhepDTO ViewBalance(Balance balance) => new()
        {
            Nam = balance.Year,
            TongSoNgayPhep = ToDecimal(balance.AllocatedDays),
            SoNgayDaSuDung = ToDecimal(balance.UsedDays),
            SoNgayConLai = ToDecimal(balance.RemainingDays),
        };

    public async Task<List<DonNghiPhepDTO>> GetByNhanVienAsync(int maNhanVien)
    {
        var types = await GetAsync<CatalogType[]>("/api/v1/leave-requests/types");
        return (await PagesAsync<Leave>("/api/v1/me/leave-requests"))
            .Select(leave => View(leave, types, null, null, maNhanVien)).ToList();
    }

    public Task<List<DonNghiPhepDTO>> GetPendingAsync() => TeamAsync(true, null, null, null);

    public Task<List<DonNghiPhepDTO>> GetAllTraCuuAsync(string? keyword, DateTime? tuNgay, DateTime? denNgay) =>
        TeamAsync(false, keyword, tuNgay, denNgay);

    private async Task<List<DonNghiPhepDTO>> TeamAsync(bool pending, string? keyword, DateTime? from, DateTime? to)
    {
        var employees = (await PagesAsync<Employee>("/api/v1/employees")).ToDictionary(employee => employee.Id);
        var types = await GetAsync<CatalogType[]>("/api/v1/leave-requests/types");
        var filters = new List<string>();
        if (pending) filters.Add("status=Pending");
        if (from.HasValue) filters.Add("from=" + from.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        if (to.HasValue) filters.Add("to=" + to.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        if (!string.IsNullOrWhiteSpace(keyword)) filters.Add("keyword=" + Uri.EscapeDataString(keyword.Trim()));
        var rows = await PagesAsync<Leave>("/api/v1/leave-requests" + (filters.Count == 0 ? "" : "?" + string.Join('&', filters)));
        return rows.Select(leave => View(leave, types, employees.GetValueOrDefault(leave.EmployeeId),
                leave.ApproverId is Guid approver ? employees.GetValueOrDefault(approver) : null, 0))
            .ToList();
    }

    private static DonNghiPhepDTO View(Leave leave, CatalogType[] types, Employee? employee, Employee? approver, int desktopEmployee)
    {
        return new DonNghiPhepDTO
        {
            ApiId = leave.Id, RowVersion = leave.RowVersion, MaNhanVien = desktopEmployee,
            MaNV = employee?.EmployeeCode, TenNhanVien = employee?.FullName, TenPhongBan = employee?.DepartmentName,
            TenChucVu = employee?.PositionName, TenNguoiDuyet = approver?.FullName,
            TenLoaiPhep = types.FirstOrDefault(type => type.Code == leave.LeaveTypeCode)?.Label,
            NgayBatDau = leave.StartDate.ToDateTime(TimeOnly.MinValue),
            NgayKetThuc = leave.EndDate.ToDateTime(TimeOnly.MinValue),
            NgayTao = leave.CreatedAtUtc.ToOffset(TimeSpan.FromHours(7)).DateTime,
            SoNgayNghi = decimal.Parse(leave.WorkingDays, CultureInfo.InvariantCulture), LyDo = leave.Reason,
            PhanHoi = leave.CancellationReason ?? leave.DecisionReason,
            TrangThai = leave.Status switch
            {
                "Pending" => DonNghiPhepTrangThai.ChoDuyet,
                "Approved" => DonNghiPhepTrangThai.DaDuyet,
                "Rejected" => DonNghiPhepTrangThai.TuChoi,
                "Cancelled" => DonNghiPhepTrangThai.DaHuy,
                _ => leave.Status
            }
        };
    }

    public async Task CreateAsync(int maNhanVien, int maLoaiPhep, DateTime ngayBatDau, DateTime ngayKetThuc, string lyDo)
    {
        if (maLoaiPhep < 1 || maLoaiPhep > TypeCodes.Length) throw new InvalidOperationException("Loại nghỉ phép không hợp lệ.");
        using var response = await api.SendAsync(HttpMethod.Post, "/api/v1/leave-requests", new
        {
            StartDate = DateOnly.FromDateTime(ngayBatDau), EndDate = DateOnly.FromDateTime(ngayKetThuc),
            Reason = lyDo, LeaveTypeCode = TypeCodes[maLoaiPhep - 1]
        }, Guid.NewGuid().ToString());
        await EnsureAsync(response);
    }

    public Task ApproveAsync(DonNghiPhepDTO don, int nguoiDuyet) => DecideAsync(don, "approve", "Duyệt từ WinForms");
    public Task ApproveAsync(DonNghiPhepDTO don, int nguoiDuyet, string lyDo) => DecideAsync(don, "approve", lyDo);
    public Task RejectAsync(DonNghiPhepDTO don, int nguoiDuyet, string lyDo) => DecideAsync(don, "reject", lyDo);
    public Task CancelAsync(DonNghiPhepDTO don, int maNhanVien, string lyDo) => DecideAsync(don, "cancel", lyDo);
    public Task ApproveAsync(int maDonPhep, int nguoiDuyet) => MissingApiId();
    public Task RejectAsync(int maDonPhep, int nguoiDuyet, string lyDoTuChoi) => MissingApiId();
    public Task CancelAsync(int maDonPhep, int maNhanVienChuDon, string lyDoHuy) => MissingApiId();

    private static Task MissingApiId() => Task.FromException(new InvalidOperationException("Tải lại danh sách để lấy phiên bản đơn nghỉ phép."));

    private async Task DecideAsync(DonNghiPhepDTO leave, string operation, string reason)
    {
        if (leave.ApiId is not Guid id || string.IsNullOrWhiteSpace(leave.RowVersion))
        {
            await MissingApiId();
            return;
        }
        using var response = await api.SendAsync(HttpMethod.Post, $"/api/v1/leave-requests/{id}/{operation}",
            new { Reason = reason, leave.RowVersion }, Guid.NewGuid().ToString());
        await EnsureAsync(response);
    }

    private async Task<List<T>> PagesAsync<T>(string path)
    {
        var result = new List<T>();
        var separator = path.Contains('?') ? '&' : '?';
        for (int number = 1; ; number++)
        {
            var page = await GetAsync<Page<T>>($"{path}{separator}page={number}&pageSize=100");
            result.AddRange(page.Items);
            if (page.Items.Length == 0 || result.Count >= page.TotalCount) return result;
        }
    }

    private async Task<T> GetAsync<T>(string path) where T : class
    {
        using var response = await api.SendAsync(HttpMethod.Get, path);
        await EnsureAsync(response);
        return await response.Content.ReadFromJsonAsync<T>() ?? throw new InvalidOperationException("API nghỉ phép không trả dữ liệu.");
    }

    private sealed record Problem(string? ErrorCode, string? Detail);
    private static async Task EnsureAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode) return;
        var detail = await response.Content.ReadFromJsonAsync<Problem>();
        throw new InvalidOperationException(detail?.ErrorCode switch
        {
            "leave.insufficient_balance" => "Quỹ phép năm còn lại không đủ.",
            "leave.already_granted" => "Nhân viên đã được cấp quỹ cho năm này.",
            "leave.stale_version" => "Đơn đã thay đổi. Tải lại danh sách trước khi xử lý.",
            _ => detail?.Detail ?? "Không thể hoàn thành thao tác nghỉ phép qua API."
        });
    }

    private static decimal ToDecimal(string? value) => value is null ? 0m
        : decimal.Parse(value, CultureInfo.InvariantCulture);
}
