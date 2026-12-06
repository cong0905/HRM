using System.Globalization;
using System.Net.Http.Json;
using HRM.Common.DTOs;

namespace HRM.GUI.Integration;

internal static class ApiWorkforceDashboard
{
    private sealed record Point(string Label, int Count);
    private sealed record Overview(int Employees, int Present, int OnLeave, int Late,
        string EmployeeGrowthPercent, string PresentPercent, int LeaveChange, int LateChange,
        Point[] Departments, Point[] Months);

    public static async Task<(DashboardSummaryDTO Summary, List<PhongBanThongKeDTO> Departments, List<TangTruongNhanSuDTO> Months)> LoadAsync(HrmApiSession api)
    {
        using var response = await api.SendAsync(HttpMethod.Get, "/api/v1/dashboard/workforce");
        response.EnsureSuccessStatusCode();
        var overview = await response.Content.ReadFromJsonAsync<Overview>()
            ?? throw new InvalidOperationException("API không trả về số liệu tổng quan.");
        var summary = new DashboardSummaryDTO
        {
            TongNhanVien = overview.Employees, DiLamHomNay = overview.Present,
            NghiPhepHomNay = overview.OnLeave, DiMuonHomNay = overview.Late,
            PhanTramTangNV = decimal.Parse(overview.EmployeeGrowthPercent, CultureInfo.InvariantCulture),
            PhanTramDiLam = decimal.Parse(overview.PresentPercent, CultureInfo.InvariantCulture),
            ChenhLechNghiPhep = overview.LeaveChange, ChenhLechDiMuon = overview.LateChange,
        };
        var total = overview.Departments.Sum(point => point.Count);
        var departments = overview.Departments.Select(point => new PhongBanThongKeDTO
        {
            TenPhongBan = point.Label,
            SoNhanVien = point.Count,
            PhanTram = total == 0 ? 0m : Math.Round(point.Count * 100m / total, 1)
        }).ToList();
        var months = overview.Months.Select(point => new TangTruongNhanSuDTO
        {
            TenThang = DateTime.TryParseExact(point.Label, "MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var month)
                ? $"Tháng {month.Month}" : point.Label,
            SoNhanVien = point.Count
        }).ToList();
        return (summary, departments, months);
    }
}
