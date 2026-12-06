using System.Globalization;
using System.Text.Json;
using HRM.BLL.Interfaces;
using HRM.Common.DTOs;

namespace HRM.GUI.Integration;

internal sealed class ApiPerformanceService(HrmApiSession session, INhanVienService employees) : IHieuSuatService
{
    private const string Periods = "/api/v1/performance/periods";
    private const string Reviews = "/api/v1/performance/reviews";
    private readonly ApiRecruitment _api = new(session, "hiệu suất");
    private readonly Dictionary<Guid, int> _periodKeys = [];
    private readonly Dictionary<int, JsonElement> _periods = [];
    private readonly Dictionary<Guid, int> _reviewKeys = [];
    private readonly Dictionary<int, JsonElement> _reviews = [];
    private readonly Dictionary<Guid, int> _lookupEmployeeKeys = [];

    internal bool CanReadProjectedSalary { get; private set; }

    internal async Task<List<NhanVienDTO>> GetEmployeePickerAsync() =>
        (await ReadRosterAsync()).Select(row => row.Windows).ToList();

    public async Task<List<KyDanhGiaDTO>> GetKyDanhGiaAsync() =>
        (await _api.AllAsync(Periods)).Select(MapPeriod).ToList();

    public async Task<KyDanhGiaDTO> CreateKyDanhGiaAsync(KyDanhGiaDTO dto) =>
        MapPeriod(await _api.SaveAndReadAsync(Periods, null, PeriodBody(dto)));

    public async Task UpdateKyDanhGiaAsync(int maKyDanhGia, KyDanhGiaDTO dto) =>
        MapPeriod(await _api.SaveAndReadAsync(Periods, Require(_periods, maKyDanhGia), PeriodBody(dto)));

    public async Task DeleteKyDanhGiaAsync(int maKyDanhGia)
    {
        await _api.RemoveAsync(Periods, Require(_periods, maKyDanhGia));
        _periods.Remove(maKyDanhGia);
    }

    public Task<List<HieuSuatDTO>> GetAllAsync() => ReadReviewsAsync(null, null);

    public Task<List<HieuSuatDTO>> GetByNhanVienAsync(int maNhanVien) => ReadReviewsAsync(null, maNhanVien);

    public Task<List<HieuSuatDTO>> GetByKyDanhGiaAsync(int maKyDanhGia) => ReadReviewsAsync(maKyDanhGia, null);

    public async Task<HieuSuatDTO> CreateAsync(HieuSuatDTO dto)
    {
        var employee = await ResolveEmployeeAsync(dto.MaNhanVien);
        var period = Require(_periods, dto.MaKyDanhGia);
        var saved = await _api.SaveAndReadAsync(Reviews, null, ReviewBody(dto, employee.Id, period.GetProperty("id").GetGuid()));
        return MapReview(saved, employee.Windows, MapPeriod(period));
    }

    public async Task<HieuSuatDTO> CreateOrUpdateAsync(HieuSuatDTO dto)
    {
        var employee = await ResolveEmployeeAsync(dto.MaNhanVien);
        var period = Require(_periods, dto.MaKyDanhGia);
        var periodId = period.GetProperty("id").GetGuid();
        var reviews = await _api.AllAsync($"{Reviews}?periodId={periodId}");
        JsonElement? current = reviews.Where(row => row.GetProperty("employeeId").GetGuid() == employee.Id)
            .Select(row => (JsonElement?)row).SingleOrDefault();
        var saved = await _api.SaveAndReadAsync(Reviews, current, ReviewBody(dto, employee.Id, periodId));
        return MapReview(saved, employee.Windows, MapPeriod(period));
    }

    public async Task UpdateAsync(int maHieuSuat, HieuSuatDTO dto)
    {
        var current = Require(_reviews, maHieuSuat);
        var employee = await ResolveEmployeeAsync(dto.MaNhanVien);
        var period = Require(_periods, dto.MaKyDanhGia);
        var saved = await _api.SaveAndReadAsync(Reviews, current, ReviewBody(dto, employee.Id, period.GetProperty("id").GetGuid()));
        MapReview(saved, employee.Windows, MapPeriod(period));
    }

    public async Task DeleteAsync(int maHieuSuat)
    {
        await _api.RemoveAsync(Reviews, Require(_reviews, maHieuSuat));
        _reviews.Remove(maHieuSuat);
    }

    private async Task<List<HieuSuatDTO>> ReadReviewsAsync(int? periodKey, int? employeeKey)
    {
        var periods = await GetKyDanhGiaAsync();
        var roster = await ReadRosterAsync();
        var selected = periodKey is { } key ? Require(_periods, key) : (JsonElement?)null;
        var url = selected is { } period ? $"{Reviews}?periodId={period.GetProperty("id").GetGuid()}" : Reviews;
        var byPeriod = periods.ToDictionary(row => Require(_periods, row.MaKyDanhGia).GetProperty("id").GetGuid());
        var byEmployee = roster.ToDictionary(row => row.Id, row => row.Windows);
        var results = (await _api.AllAsync(url)).Select(row => MapReview(row,
            byEmployee.GetValueOrDefault(row.GetProperty("employeeId").GetGuid()),
            byPeriod.GetValueOrDefault(row.GetProperty("reviewPeriodId").GetGuid()))).ToList();
        if (employeeKey is { } employeeId)
            return results.Where(row => row.MaNhanVien == employeeId).OrderByDescending(row => row.NgayDanhGia).ToList();

        if (periodKey.HasValue || results.Count == 0)
        {
            var target = periodKey.HasValue ? periods.FirstOrDefault(row => row.MaKyDanhGia == periodKey) : periods.FirstOrDefault();
            var reviewed = results.Select(row => row.MaNhanVien).ToHashSet();
            results.AddRange(roster.Select(row => row.Windows).Where(row => !reviewed.Contains(row.MaNhanVien))
                .Select(row => new HieuSuatDTO
                {
                    MaNhanVien = row.MaNhanVien, TenNhanVien = row.HoTen, MaKyDanhGia = target?.MaKyDanhGia ?? 0,
                    TenKyDanhGia = target?.TenKyDanhGia, NgayDanhGia = DateTime.Today, LuongDuKien = row.MucLuongHieuLuc ?? row.MucLuong
                }));
        }

        return periodKey.HasValue ? results.OrderBy(row => row.TenNhanVien).ToList() :
            results.OrderByDescending(row => row.NgayDanhGia).ThenBy(row => row.TenNhanVien).ToList();
    }

    private async Task<(Guid Id, NhanVienDTO Windows)> ResolveEmployeeAsync(int key)
    {
        foreach (var row in await ReadRosterAsync())
            if (row.Windows.MaNhanVien == key) return row;
        throw new InvalidOperationException("Không tìm thấy nhân viên trong danh sách dùng chung.");
    }

    private async Task<List<(Guid Id, NhanVienDTO Windows)>> ReadRosterAsync()
    {
        var access = await session.ReadAccessAsync();
        CanReadProjectedSalary = access.Can("employees.read") && access.Can("payroll.read_all");
        var visibleEmployees = access.Can("employees.read") ? await employees.GetAllAsync() : [];
        var windows = visibleEmployees.Where(row => !string.IsNullOrEmpty(row.MaNV))
            .ToDictionary(row => row.MaNV!, StringComparer.OrdinalIgnoreCase);
        var results = new List<(Guid Id, NhanVienDTO Windows)>();
        foreach (var row in await _api.AllAsync(ApiRecruitment.Employees))
        {
            if (row.GetProperty("employeeCode").GetString() is not { Length: > 0 } code) continue;
            var id = row.GetProperty("id").GetGuid();
            if (!windows.TryGetValue(code, out var employee))
            {
                if (!_lookupEmployeeKeys.TryGetValue(id, out var key))
                {
                    key = -1 - _lookupEmployeeKeys.Count;
                    _lookupEmployeeKeys.Add(id, key);
                }
                var label = ApiRecruitment.Text(row, "label") ?? code;
                var suffix = " · " + code;
                var name = label.EndsWith(suffix, StringComparison.Ordinal) ? label[..^suffix.Length] : label;
                employee = new NhanVienDTO { MaNhanVien = key, MaNV = code, HoTen = name };
            }
            results.Add((id, employee));
        }
        return results;
    }

    private KyDanhGiaDTO MapPeriod(JsonElement row) => new()
    {
        MaKyDanhGia = Track(row, _periodKeys, _periods),
        TenKyDanhGia = ApiRecruitment.Text(row, "name") ?? "",
        NgayBatDau = ReadDate(row, "startDate"), NgayKetThuc = ReadDate(row, "endDate"),
        TrangThai = row.GetProperty("isClosed").GetBoolean() ? "Đã khóa" : "Mở"
    };

    private HieuSuatDTO MapReview(JsonElement row, NhanVienDTO? employee, KyDanhGiaDTO? period)
    {
        var attendanceRate = ReadDecimal(row, "attendanceRate");
        var bonus = ReadDecimal(row, "performanceBonusRate");
        var projected = Math.Round((employee?.MucLuongHieuLuc ?? employee?.MucLuong ?? 0m) *
            Math.Clamp((attendanceRate ?? 0m) / 100m, 0m, 1m) * (1m + (bonus ?? 0m)), 0, MidpointRounding.AwayFromZero);
        return new HieuSuatDTO
        {
            MaHieuSuat = Track(row, _reviewKeys, _reviews),
            MaNhanVien = employee?.MaNhanVien ?? 0, TenNhanVien = employee?.HoTen,
            MaKyDanhGia = period?.MaKyDanhGia ?? 0, TenKyDanhGia = period?.TenKyDanhGia,
            DiemKPI = ReadDecimal(row, "kpiScore"), TyLeHoanThanhDeadline = ReadDecimal(row, "deadlineScore"),
            DiemChuyenCan = ReadDecimal(row, "attendanceScore"), TyLeDiLam = attendanceRate,
            TyLeGioLam = ReadDecimal(row, "hoursRate"), TyLeDungGio = ReadDecimal(row, "punctualityRate"),
            SoGioLamViec = ReadDecimal(row, "hoursWorked"), NgayDanhGia = ReadDate(row, "reviewedOn"),
            NhanXetCuaQuanLy = ApiRecruitment.Text(row, "notes"), DiemHieuSuatTong = ReadDecimal(row, "totalScore") ?? 0m,
            TrangThaiHoanThanh = ApiRecruitment.Text(row, "completionStatus") ?? "Chưa đánh giá",
            HeSoLuongHieuSuat = bonus ?? 0m, LuongDuKien = projected
        };
    }

    private static int Track(JsonElement row, Dictionary<Guid, int> keys, Dictionary<int, JsonElement> rows)
    {
        var id = row.GetProperty("id").GetGuid();
        if (!keys.TryGetValue(id, out var key))
        {
            key = keys.Count + 1;
            keys.Add(id, key);
        }
        rows[key] = row;
        return key;
    }

    private static JsonElement Require(Dictionary<int, JsonElement> rows, int key) =>
        rows.TryGetValue(key, out var row) ? row : throw new InvalidOperationException("Hãy tải lại và chọn bản ghi hợp lệ.");

    private static DateTime ReadDate(JsonElement row, string name) =>
        DateOnly.TryParseExact(ApiRecruitment.Text(row, name), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date.ToDateTime(TimeOnly.MinValue) : default;

    private static decimal? ReadDecimal(JsonElement row, string name) =>
        decimal.TryParse(ApiRecruitment.Text(row, name), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var value) ? value : null;

    private static Dictionary<string, object?> PeriodBody(KyDanhGiaDTO dto) => new()
    {
        ["name"] = dto.TenKyDanhGia, ["startDate"] = DateOnly.FromDateTime(dto.NgayBatDau),
        ["endDate"] = DateOnly.FromDateTime(dto.NgayKetThuc), ["isClosed"] = dto.TrangThai == "Đã khóa"
    };

    private static Dictionary<string, object?> ReviewBody(HieuSuatDTO dto, Guid employeeId, Guid periodId) => new()
    {
        ["employeeId"] = employeeId, ["reviewPeriodId"] = periodId,
        ["kpiScore"] = dto.DiemKPI?.ToString(CultureInfo.InvariantCulture),
        ["deadlineScore"] = dto.TyLeHoanThanhDeadline?.ToString(CultureInfo.InvariantCulture), ["notes"] = dto.NhanXetCuaQuanLy,
        ["reviewedOn"] = dto.NgayDanhGia == default ? null : DateOnly.FromDateTime(dto.NgayDanhGia),
        ["useAttendance"] = true
    };
}
