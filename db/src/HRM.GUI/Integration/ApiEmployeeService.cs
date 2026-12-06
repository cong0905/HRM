using System.Globalization;
using System.Net.Http.Json;
using HRM.BLL.Interfaces;
using HRM.BLL.Services;
using HRM.Common.DTOs;

namespace HRM.GUI.Integration;

internal sealed class ApiEmployeeService(HrmApiSession api, NhanVienService legacy) : INhanVienService
{
    private sealed record CatalogPage(CatalogItem[] Items, int TotalCount);
    private sealed record CatalogItem(Guid Id, int? DesktopId);
    private sealed record Profile(Guid Id, string EmployeeCode, string? RowVersion, decimal? CurrentMonthlyBase,
        string FullName, string? CitizenId, string? Phone, string? Address, string? Email,
        DateOnly? DateOfBirth, string? Gender, string? MaritalStatus);
    private sealed record Created(Profile Profile);
    private sealed record ProfilePage(Profile[] Items, long TotalCount);

    public async Task<List<NhanVienDTO>> GetAllAsync() => await ApplyScopeAsync(await legacy.GetAllAsync());
    public async Task<NhanVienDTO?> GetByIdAsync(int id)
    {
        if (!api.HasSession) return null;
        var employee = await legacy.GetByIdAsync(id);
        if (employee?.MaNV is not { Length: > 0 } code) return null;
        var profile = await FindScopedProfileAsync(code);
        if (profile is null)
        {
            using var response = await api.SendAsync(HttpMethod.Get, "/api/v1/me/profile");
            if (response.StatusCode is System.Net.HttpStatusCode.NotFound or System.Net.HttpStatusCode.Forbidden) return null;
            response.EnsureSuccessStatusCode();
            profile = await response.Content.ReadFromJsonAsync<Profile>();
            if (!string.Equals(code, profile?.EmployeeCode, StringComparison.OrdinalIgnoreCase)) return null;
        }
        ApplyProfile(employee, profile!);
        return employee;
    }
    public async Task<List<NhanVienDTO>> SearchAsync(string keyword) => await ApplyScopeAsync(await legacy.SearchAsync(keyword));
    public async Task<List<NhanVienDTO>> FilterAsync(string? keyword, int? maPhongBan, string? trangThai, string? gioiTinh) =>
        await ApplyScopeAsync(await legacy.FilterAsync(keyword, maPhongBan, trangThai, gioiTinh));

    private async Task<List<NhanVienDTO>> ApplyScopeAsync(List<NhanVienDTO> employees)
    {
        if (!api.HasSession || employees.Count == 0) return [];
        var remaining = employees.Where(employee => !string.IsNullOrEmpty(employee.MaNV))
            .Select(employee => employee.MaNV!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (remaining.Count == 0) return [];
        var visible = new Dictionary<string, Profile>(StringComparer.OrdinalIgnoreCase);
        await foreach (var profile in ScopedProfilesAsync())
        {
            if (remaining.Remove(profile.EmployeeCode)) visible.Add(profile.EmployeeCode, profile);
            if (remaining.Count == 0) break;
        }
        var result = new List<NhanVienDTO>();
        foreach (var employee in employees)
        {
            if (employee.MaNV is null || !visible.TryGetValue(employee.MaNV, out var profile)) continue;
            ApplyProfile(employee, profile);
            result.Add(employee);
        }
        return result;
    }

    private static void ApplyProfile(NhanVienDTO employee, Profile profile)
    {
        employee.HoTen = profile.FullName;
        employee.RowVersion = profile.RowVersion;
        employee.MucLuongHieuLuc = profile.CurrentMonthlyBase;
        employee.MucLuong = profile.CurrentMonthlyBase ?? 0;
        employee.CCCD = profile.CitizenId;
        employee.SoDienThoai = profile.Phone;
        employee.DiaChi = profile.Address;
        employee.Email = profile.Email;
        employee.NgaySinh = profile.DateOfBirth?.ToDateTime(TimeOnly.MinValue) ?? default;
        employee.GioiTinh = profile.Gender;
        employee.TinhTrangHonNhan = profile.MaritalStatus;
    }

    private async IAsyncEnumerable<Profile> ScopedProfilesAsync(string? keyword = null)
    {
        var filter = keyword is null ? "" : $"&keyword={Uri.EscapeDataString(keyword)}";
        const int pageSize = 100;
        for (var page = 1; ; page++)
        {
            using var response = await api.SendAsync(HttpMethod.Get, $"/api/v1/employees?page={page}&pageSize={pageSize}{filter}");
            if (response.StatusCode == System.Net.HttpStatusCode.Forbidden) yield break;
            response.EnsureSuccessStatusCode();
            var result = await response.Content.ReadFromJsonAsync<ProfilePage>()
                ?? throw new InvalidOperationException("Không tải được danh sách nhân viên theo quyền truy cập.");
            foreach (var profile in result.Items) yield return profile;
            if (result.Items.Length == 0 || page * (long)pageSize >= result.TotalCount) yield break;
        }
    }
    public async Task UpdateAsync(int id, NhanVienCreateDTO dto)
    {
        if (!api.HasSession) throw new InvalidOperationException("Đăng nhập quản trị để sửa hồ sơ.");
        var current = await legacy.GetByIdAsync(id) ?? throw new InvalidOperationException("Không tìm thấy nhân viên.");
        var profile = await FindProfileAsync(current);
        if (string.IsNullOrEmpty(dto.RowVersion)) throw new InvalidOperationException("Mở lại hồ sơ trước khi lưu.");

        var changes = new Dictionary<string, object?> { ["rowVersion"] = dto.RowVersion, ["reason"] = "Sửa hồ sơ từ WinForms" };
        SetChanged(changes, "fullName", current.HoTen, dto.HoTen);
        SetChanged(changes, "dateOfBirth", DateOnly.FromDateTime(current.NgaySinh), DateOnly.FromDateTime(dto.NgaySinh));
        SetChanged(changes, "hireDate", DateOnly.FromDateTime(current.NgayVaoLam), DateOnly.FromDateTime(dto.NgayVaoLam));
        SetChanged(changes, "gender", current.GioiTinh, dto.GioiTinh);
        SetChanged(changes, "citizenId", current.CCCD, dto.CCCD);
        SetChanged(changes, "email", current.Email, dto.Email);
        SetChanged(changes, "phone", current.SoDienThoai, dto.SoDienThoai);
        SetChanged(changes, "address", current.DiaChi, dto.DiaChi);
        SetChanged(changes, "maritalStatus", current.TinhTrangHonNhan, dto.TinhTrangHonNhan);
        if (dto.MaPhongBan != current.MaPhongBan) changes["departmentId"] = await FindCatalogIdAsync("departments", dto.MaPhongBan);
        if (dto.MaChucVu != current.MaChucVu) changes["positionId"] = await FindCatalogIdAsync("positions", dto.MaChucVu);
        if (dto.TrangThai != current.TrangThai)
            changes["employmentStatus"] = dto.TrangThai switch
            {
                "Đang làm việc" => "DangLamViec",
                "Đình chỉ" => "DinhChi",
                _ => throw new InvalidOperationException("Dùng thao tác Nghỉ việc riêng để kết thúc hồ sơ.")
            };
        if (changes.Count == 2) return;

        using var response = await api.SendAsync(HttpMethod.Patch, $"/api/v1/employees/{profile.Id}", changes);
        await EnsureEmployeeUpdateSucceededAsync(response);
    }

    private static void SetChanged<T>(Dictionary<string, object?> changes, string field, T previous, T next)
    {
        if (previous is string || next is string)
        {
            if (string.Equals(previous?.ToString()?.Trim() ?? "", next?.ToString()?.Trim() ?? "", StringComparison.Ordinal)) return;
        }
        else if (EqualityComparer<T>.Default.Equals(previous, next)) return;
        changes[field] = next;
    }

    private sealed record Problem(string? ErrorCode, string? Detail);

    private static async Task EnsureEmployeeUpdateSucceededAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode) return;
        var problem = await response.Content.ReadFromJsonAsync<Problem>();
        throw new InvalidOperationException(problem?.ErrorCode switch
        {
            "resource.conflict" => "Hồ sơ đã thay đổi. Hãy mở lại hồ sơ trước khi lưu.",
            "payroll.salary_closed_period" => "Kỳ lương hiện tại đã chốt. Dùng nghiệp vụ Lương để nhập mức lương có hiệu lực kỳ sau.",
            _ => problem?.Detail ?? "Không lưu được hồ sơ. Kiểm tra dữ liệu và quyền truy cập."
        });
    }

    public Task<NhanVienDTO> CreateAsync(NhanVienCreateDTO dto) => CreateAsync(dto, null);

    internal async Task<NhanVienDTO> CreateAsync(NhanVienCreateDTO dto, (Guid Id, string Version)? candidate)
    {
        if (!api.HasSession) throw new InvalidOperationException("Đăng nhập lại dưới vai trò quản trị để tạo hồ sơ qua API.");
        var department = await FindCatalogIdAsync("departments", dto.MaPhongBan);
        var position = await FindCatalogIdAsync("positions", dto.MaChucVu);
        using var response = await api.SendAsync(HttpMethod.Post, "/api/v1/employees", new
        {
            FullName = dto.HoTen,
            CitizenId = dto.CCCD,
            dto.Email,
            Phone = dto.SoDienThoai,
            Address = dto.DiaChi,
            DateOfBirth = DateOnly.FromDateTime(dto.NgaySinh),
            Gender = dto.GioiTinh,
            HireDate = DateOnly.FromDateTime(dto.NgayVaoLam),
            MaritalStatus = dto.TinhTrangHonNhan,
            DepartmentId = department,
            PositionId = position,
            Reason = candidate.HasValue ? "Chuyển ứng viên thành nhân viên từ WinForms" : "Tạo hồ sơ từ WinForms",
            InitialMonthlyBase = dto.MucLuong.ToString(CultureInfo.InvariantCulture),
            CandidateId = candidate?.Id,
            CandidateRowVersion = candidate?.Version
        });
        await EnsureEmployeeUpdateSucceededAsync(response);
        var result = await response.Content.ReadFromJsonAsync<Created>() ?? throw new InvalidOperationException("API không trả về hồ sơ đã tạo.");
        return (await legacy.SearchAsync(result.Profile.EmployeeCode)).Single(row => row.MaNV == result.Profile.EmployeeCode);
    }

    public async Task DeleteAsync(int id)
    {
        if (!api.HasSession) throw new InvalidOperationException("Đăng nhập lại dưới vai trò quản trị để cho nhân viên nghỉ việc qua API.");
        var employee = await legacy.GetByIdAsync(id) ?? throw new InvalidOperationException("Không tìm thấy nhân viên.");
        var profile = await FindProfileAsync(employee);
        var today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).DateTime);
        using var response = await api.SendAsync(HttpMethod.Post, $"/api/v1/employees/{profile.Id}/offboard",
            new { TerminationDate = today, Reason = "Cho nhân viên nghỉ việc từ WinForms", profile.RowVersion });
        response.EnsureSuccessStatusCode();
    }

    private async Task<Profile> FindProfileAsync(NhanVienDTO employee) =>
        await FindScopedProfileAsync(employee.MaNV)
            ?? throw new InvalidOperationException("Không tìm thấy hồ sơ trong phạm vi truy cập.");

    private async Task<Profile?> FindScopedProfileAsync(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        await foreach (var profile in ScopedProfilesAsync(code))
            if (string.Equals(profile.EmployeeCode, code, StringComparison.OrdinalIgnoreCase)) return profile;
        return null;
    }

    private async Task<Guid?> FindCatalogIdAsync(string catalog, int? desktopId)
    {
        if (desktopId is null) return null;
        for (var page = 1; ; page++)
        {
            using var response = await api.SendAsync(HttpMethod.Get, $"/api/v1/{catalog}?page={page}&pageSize=100");
            response.EnsureSuccessStatusCode();
            var items = await response.Content.ReadFromJsonAsync<CatalogPage>() ?? throw new InvalidOperationException("Không tải được danh mục.");
            var found = items.Items.SingleOrDefault(item => item.DesktopId == desktopId);
            if (found is not null) return found.Id;
            if (items.Items.Length == 0 || page * 100 >= items.TotalCount)
                throw new InvalidOperationException("Danh mục chưa liên kết với API.");
        }
    }
}
