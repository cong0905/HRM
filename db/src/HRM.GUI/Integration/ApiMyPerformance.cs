using System.Net.Http.Json;

namespace HRM.GUI.Integration;

internal sealed class ApiMyPerformance(HrmApiSession api)
{
    internal sealed record Review(string PeriodName, DateOnly StartDate, DateOnly EndDate, DateOnly? ReviewedOn,
        decimal? KpiScore, decimal? DeadlineScore, decimal? AttendanceScore, decimal? TotalScore, string? CompletionStatus)
    {
        public string PeriodDates => $"{StartDate:dd/MM/yyyy} – {EndDate:dd/MM/yyyy}";
    }
    internal sealed record Result(Review[] Items, long TotalCount);

    internal async Task<Result> ReadAsync(int page, int pageSize)
    {
        using var response = await api.SendAsync(HttpMethod.Get, $"/api/v1/me/performance?page={page}&pageSize={pageSize}");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<Result>()
            ?? throw new InvalidOperationException("Máy chủ không trả dữ liệu hiệu suất.");
    }
}
