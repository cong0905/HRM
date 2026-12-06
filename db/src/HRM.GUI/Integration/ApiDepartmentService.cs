using System.Net;
using System.Net.Http.Json;
using HRM.BLL.Interfaces;
using HRM.BLL.Services;
using HRM.Common.DTOs;

namespace HRM.GUI.Integration;

internal sealed class ApiDepartmentService(HrmApiSession api, PhongBanService legacy) : IPhongBanService
{
    private sealed record Page(Department[] Items, int TotalCount);
    private sealed record Department(Guid Id, int? DesktopId, string Name, string? Description, string? Location,
        string? Status, string? Budget, Guid? ManagerId, string? ManagerName, DateOnly? FoundedOn, int EmployeeCount);

    private static PhongBanDTO View(Department department) => new()
    {
        MaPhongBan = department.DesktopId!.Value,
        TenPhongBan = department.Name,
        MoTaChucNang = department.Description,
        DiaDiemLamViec = department.Location,
        TrangThai = department.Status ?? "Hoạt động",
        TenTruongPhong = department.ManagerName,
        SoNhanVien = department.EmployeeCount
    };

    private async Task<List<Department>?> ListAsync(string? keyword = null)
    {
        if (!api.HasSession) return null;
        var result = new List<Department>();
        for (int page = 1; ; page++)
        {
            var path = $"/api/v1/departments?page={page}&pageSize=100&keyword={Uri.EscapeDataString(keyword ?? "")}";
            using var response = await api.SendAsync(HttpMethod.Get, path);
            if (response.StatusCode == HttpStatusCode.Forbidden) return null;
            response.EnsureSuccessStatusCode();
            var chunk = await response.Content.ReadFromJsonAsync<Page>() ?? throw new InvalidOperationException("Danh sách phòng ban trống.");
            result.AddRange(chunk.Items);
            if (chunk.Items.Length == 0 || result.Count >= chunk.TotalCount) return result;
        }
    }

    public async Task<List<PhongBanDTO>> GetAllAsync() =>
        (await ListAsync())?.Where(d => d.DesktopId.HasValue).Select(View).ToList() ?? await legacy.GetAllAsync();

    public async Task<List<PhongBanDTO>> SearchAsync(string keyword) =>
        (await ListAsync(keyword))?.Where(d => d.DesktopId.HasValue).Select(View).ToList() ?? await legacy.SearchAsync(keyword);

    public async Task<PhongBanDTO?> GetByIdAsync(int id) =>
        (await GetAllAsync()).FirstOrDefault(d => d.MaPhongBan == id);

    public Task CreateAsync(PhongBanDTO dto) => WriteAsync(dto, null);

    public async Task UpdateAsync(PhongBanDTO dto) => await WriteAsync(dto, await FindAsync(dto.MaPhongBan));

    private async Task WriteAsync(PhongBanDTO dto, Department? existing)
    {
        using var response = await api.SendAsync(existing is null ? HttpMethod.Post : HttpMethod.Put,
            existing is null ? "/api/v1/departments" : $"/api/v1/departments/{existing.Id}", new
            {
                Name = dto.TenPhongBan,
                ExpectedName = existing?.Name,
                Reason = "Quản lý phòng ban từ WinForms",
                Details = new
                {
                    Description = dto.MoTaChucNang, Location = dto.DiaDiemLamViec, Status = dto.TrangThai,
                    Budget = existing?.Budget, ManagerId = existing?.ManagerId, FoundedOn = existing?.FoundedOn
                }
            });
        response.EnsureSuccessStatusCode();
    }

    private async Task<Department> FindAsync(int id) =>
        (await ListAsync())?.FirstOrDefault(d => d.DesktopId == id)
        ?? throw new InvalidOperationException("Không tìm thấy phòng ban hoặc tài khoản thiếu quyền quản lý.");

    public async Task DeleteAsync(int id)
    {
        var department = await FindAsync(id);
        using var response = await api.SendAsync(HttpMethod.Delete, $"/api/v1/departments/{department.Id}",
            new { ExpectedName = department.Name, Reason = "Giải thể phòng ban từ WinForms" });
        response.EnsureSuccessStatusCode();
    }
}
