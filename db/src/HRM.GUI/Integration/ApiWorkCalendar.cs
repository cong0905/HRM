using System.Net.Http.Json;
using System.Text.Json;

namespace HRM.GUI.Integration;

internal sealed class ApiWorkCalendar(HrmApiSession api)
{
    internal sealed record BusinessTime(DateOnly BusinessDate);
    internal sealed record WorkBreak(TimeOnly Start, TimeOnly End);
    internal sealed record Definition(string FixtureId, string TimeZone, TimeOnly ShiftStart, TimeOnly ShiftEnd,
        WorkBreak[] Breaks, DayOfWeek[] WorkingDays, DateOnly[] Holidays);
    internal sealed record Draft(DateOnly EffectiveFrom, Definition Definition, string Reason);
    internal sealed record Version(Guid Id, DateOnly EffectiveFrom);
    private sealed record Problem(string? ErrorCode);
    internal sealed record Day(DateOnly Date, Definition Definition, decimal StandardMinutes)
    {
        public string Shift => StandardMinutes > 0 ? $"{Definition.ShiftStart:HH:mm} – {Definition.ShiftEnd:HH:mm}" : "—";
        public string Status => StandardMinutes > 0 ? "Ngày làm việc" : "Ngày nghỉ";
        public string Version => Definition.FixtureId;
    }
    internal sealed record Month(int StandardDays, decimal StandardMinutes, Day[] Days);

    internal Task<BusinessTime> TodayAsync() => ReadAsync<BusinessTime>("/api/v1/work-calendars/now");
    internal Task<Month> MonthAsync(int year, int month) => ReadAsync<Month>($"/api/v1/work-calendars/months/{year}/{month}");

    internal Task<Month> PreviewAsync(Draft draft) => ReadAsync<Month>("/api/v1/work-calendars/preview",
        new { draft.EffectiveFrom.Year, draft.EffectiveFrom.Month, draft.Definition });

    internal Task<Version> CreateAsync(Draft draft) => ReadAsync<Version>("/api/v1/work-calendars", draft);

    private async Task<T> ReadAsync<T>(string path, object? body = null)
    {
        using var response = await api.SendAsync(body is null ? HttpMethod.Get : HttpMethod.Post, path, body);
        if (!response.IsSuccessStatusCode)
        {
            Problem? problem = null;
            try { problem = await response.Content.ReadFromJsonAsync<Problem>(); }
            catch (Exception ex) when (ex is JsonException or NotSupportedException) { }
            var message = problem?.ErrorCode switch
            {
                "calendar.invalid_break" => "Giờ nghỉ phải nằm trong ca làm và các khoảng nghỉ không được trùng nhau.",
                "calendar.overnight_unsupported" => "Giờ kết thúc phải sau giờ bắt đầu trong cùng ngày.",
                "calendar.no_work_time" => "Ca làm cần có thời gian làm việc sau khi trừ giờ nghỉ.",
                "calendar.invalid_effective_date" => "Ngày hiệu lực nằm ngoài phạm vi hỗ trợ.",
                "calendar.duplicate_effective_date" => "Ngày này đã có phiên bản lịch. Hãy chọn ngày hiệu lực khác.",
                "calendar.closed_period" => "Ngày hiệu lực ảnh hưởng đến kỳ lương đã công bố hoặc khóa. Hãy chọn ngày sau kỳ đó.",
                "calendar.not_configured" => "Chưa có lịch áp dụng từ đầu tháng này.",
                _ when response.StatusCode == System.Net.HttpStatusCode.Forbidden => "Tài khoản chưa có quyền thực hiện thao tác này.",
                _ when response.StatusCode == System.Net.HttpStatusCode.Unauthorized => "Phiên đăng nhập đã hết. Vui lòng đăng nhập lại.",
                _ => "Máy chủ không xử lý được lịch làm việc. Hãy kiểm tra dữ liệu và thử lại."
            };
            throw new HttpRequestException(message, null, response.StatusCode);
        }
        return await response.Content.ReadFromJsonAsync<T>()
            ?? throw new InvalidOperationException("Máy chủ không trả dữ liệu lịch làm việc.");
    }
}
