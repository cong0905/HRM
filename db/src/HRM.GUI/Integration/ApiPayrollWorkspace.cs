using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Globalization;

namespace HRM.GUI.Integration;

internal sealed class ApiPayrollWorkspace(HrmApiSession session)
{
    private const string Periods = "/api/v1/payroll-periods";
    private const string Archive = "/api/v1/payroll/desktop-archive";
    internal sealed record Access(Guid Id, string[] Permissions)
    {
        public bool Can(string action) => Permissions.Contains("payroll." + action, StringComparer.Ordinal);
    }

    internal sealed record Period(Guid Id, string PeriodCode, string Status, string RowVersion,
        int RunVersion, Guid? CalculatedBy);
    internal sealed record Slip(Guid Id, Guid EmployeeId, decimal Amount, string Status,
        DateTimeOffset? PublishedAtUtc, string? PeriodCode = null)
    {
        public DateTime? PublishedLocal => PublishedAtUtc?.LocalDateTime;
        public string StateLabel => Status switch { "Locked" => "Đã khóa", "Published" => "Đã công bố", _ => Status };
    }
    internal sealed record Line(string Code, decimal Amount);
    internal sealed record Calculation(decimal Gross, decimal Net, string[] BlockingReasons, Line[] Lines);
    internal sealed record Snapshot(Guid EmployeeId, Calculation Output);
    internal sealed record Batch(Snapshot[] Snapshots);
    internal sealed record Detail(string PeriodCode, string PeriodStatus, DateTimeOffset? PublishedAtUtc, Calculation Calculation, string Notice);
    internal sealed record Employee(Guid Id, string FullName, string EmployeeCode);
    internal sealed record Adjustment(Guid Id, Guid EmployeeId, string Kind, decimal Amount,
        string Reason, DateTimeOffset? VoidedAtUtc, string? VoidReason, string RowVersion);
    internal sealed record SalaryRate(DateOnly EffectiveFrom, DateOnly? EffectiveTo, decimal MonthlyBase, string Reason);
    internal sealed record ArchiveRow(int Id, string EmployeeCode, string EmployeeName, int Month, int Year,
        decimal BaseSalary, int WorkDays, decimal OvertimeHours, decimal OvertimePay, decimal Allowances,
        decimal Bonus, decimal Penalty, decimal SocialInsurance, decimal HealthInsurance, decimal UnemploymentInsurance,
        decimal IncomeTax, decimal? Gross, decimal? Deductions, decimal? Net, DateTime CalculatedAt, string Status)
    {
        public string Period => $"{Month:D2}/{Year:D4}";
    }
    internal sealed record ArchiveFilter(int? Year, int? Month, string Search)
    {
        internal string Query => $"year={Year}&month={Month}&search={Uri.EscapeDataString(Search)}";
    }
    internal sealed record Page<T>(T[] Items, long TotalCount);
    private sealed record Problem(string? ErrorCode, string? Detail);

    internal Task<Access> AccessAsync() => ReadAsync<Access>(HttpMethod.Get, "/api/v1/access/me");

    internal Task<List<Period>> PeriodsAsync() => ReadAllAsync<Period>(Periods);

    internal Task<Page<ArchiveRow>> ArchiveAsync(ArchiveFilter filter, int page, int pageSize) =>
        ReadAsync<Page<ArchiveRow>>(HttpMethod.Get, $"{Archive}?{filter.Query}&page={page}&pageSize={pageSize}");

    internal async Task<byte[]> ExportArchiveAsync(ArchiveFilter filter)
    {
        using var response = await SendAsync(HttpMethod.Get, $"{Archive}/export?{filter.Query}");
        return await response.Content.ReadAsByteArrayAsync();
    }

    internal async Task<Period?> FindAsync(int year, int month)
    {
        var periods = await ReadAllAsync<Period>($"{Periods}?year={year}");
        return periods.SingleOrDefault(period => period.PeriodCode == $"{year:D4}-{month:D2}");
    }

    internal Task<Batch> SnapshotAsync(Period period) =>
        ReadAsync<Batch>(HttpMethod.Get, $"{Periods}/{period.Id}/snapshots?version={period.RunVersion}");

    internal Task<List<Slip>> PeriodSlipsAsync(Guid id) => ReadAllAsync<Slip>($"{Periods}/{id}/items");

    internal Task<List<Slip>> OwnSlipsAsync() => ReadAllAsync<Slip>("/api/v1/me/payslips");

    internal async Task<Slip?> LatestOwnSlipAsync()
    {
        var page = await ReadAsync<Page<Slip>>(HttpMethod.Get, "/api/v1/me/payslips?page=1&pageSize=1");
        return page.Items.FirstOrDefault();
    }

    internal Task<Detail> OwnDetailAsync(Guid id) =>
        ReadAsync<Detail>(HttpMethod.Get, $"/api/v1/me/payslips/{id}");

    internal Task<Period> PeriodAsync(Guid id) => ReadAsync<Period>(HttpMethod.Get, $"{Periods}/{id}");

    internal Task<List<Employee>> ListEmployeesAsync() => ReadAllAsync<Employee>("/api/v1/employees");

    internal Task<SalaryRate[]> SalaryHistoryAsync(Guid employeeId) =>
        ReadAsync<SalaryRate[]>(HttpMethod.Get, $"/api/v1/employees/{employeeId}/salary-history");

    internal Task<SalaryRate> AppendSalaryAsync(Guid employeeId, DateOnly effectiveFrom, decimal monthlyBase, string reason, string key) =>
        ReadAsync<SalaryRate>(HttpMethod.Post, $"/api/v1/employees/{employeeId}/salary-history",
            new { effectiveFrom, monthlyBase = monthlyBase.ToString(CultureInfo.InvariantCulture), reason }, key);

    internal Task<Adjustment[]> AdjustmentsAsync(Guid periodId) =>
        ReadAsync<Adjustment[]>(HttpMethod.Get, $"{Periods}/{periodId}/adjustments");

    internal Task<Adjustment> AddAdjustmentAsync(Guid periodId, Guid employeeId, string kind, decimal amount, string reason, string key) =>
        ReadAsync<Adjustment>(HttpMethod.Post, $"{Periods}/{periodId}/adjustments",
            new { employeeId, kind, amount = amount.ToString(CultureInfo.InvariantCulture), reason }, key);

    internal Task<Adjustment> VoidAdjustmentAsync(Adjustment adjustment, string reason, string key) =>
        ReadAsync<Adjustment>(HttpMethod.Post, $"/api/v1/payroll-adjustments/{adjustment.Id}/void",
            new { reason, adjustment.RowVersion }, key);

    internal async Task<Dictionary<Guid, Employee>> EmployeesAsync(IEnumerable<Guid> ids)
    {
        var names = new Dictionary<Guid, Employee>();
        foreach (var employeeIds in ids.Distinct().Chunk(100))
        {
            var people = await ReadAsync<Employee[]>(HttpMethod.Post, "/api/v1/employees/bulk", new { employeeIds });
            foreach (var employee in people) names[employee.Id] = employee;
        }
        return names;
    }

    internal Task<Period> CreateAsync(int year, int month, string reason, string key) =>
        ReadAsync<Period>(HttpMethod.Post, Periods, new { year, month, reason }, key);

    internal async Task ExecuteAsync(Period period, string operation, string reason, string key)
    {
        using var response = await SendAsync(HttpMethod.Post, $"{Periods}/{period.Id}/workflow/{operation}",
            new { reason, period.RowVersion, period.RunVersion }, key);
    }

    internal async Task<byte[]> ExportAsync(Guid id)
    {
        using var response = await SendAsync(HttpMethod.Get, $"{Periods}/{id}/export?maxRows=1000");
        return await response.Content.ReadAsByteArrayAsync();
    }

    private async Task<List<T>> ReadAllAsync<T>(string path)
    {
        var items = new List<T>();
        var separator = path.Contains('?') ? "&" : "?";
        for (var page = 1; ; page++)
        {
            var data = await ReadAsync<Page<T>>(HttpMethod.Get, $"{path}{separator}page={page}&pageSize=100");
            items.AddRange(data.Items);
            if (data.Items.Length == 0 || page * 100L >= data.TotalCount) return items;
        }
    }

    private async Task<T> ReadAsync<T>(HttpMethod method, string path, object? body = null, string? key = null)
    {
        using var response = await SendAsync(method, path, body, key);
        return await response.Content.ReadFromJsonAsync<T>()
            ?? throw new InvalidOperationException("Máy chủ không trả dữ liệu bảng lương.");
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body = null, string? key = null)
    {
        var response = await session.SendAsync(method, path, body, key);
        if (response.IsSuccessStatusCode) return response;
        using (response)
        {
            Problem? problem = null;
            try { problem = await response.Content.ReadFromJsonAsync<Problem>(); }
            catch (Exception ex) when (ex is JsonException or NotSupportedException) { }
            var message = problem?.ErrorCode switch
            {
                "payroll.version_conflict" => "Kỳ lương vừa thay đổi. Hãy tải lại trước khi tiếp tục.",
                "payroll.period_exists" => "Kỳ lương này đã tồn tại. Hãy tải lại để xem.",
                "payroll.inputs_changed" => "Dữ liệu công, phép hoặc lương đã thay đổi. Cần tính lại kỳ lương.",
                "payroll.calculation_blocked" => "Có dòng lương cần xử lý trước khi duyệt hoặc công bố.",
                "payroll.period_immutable" => "Kỳ lương đã công bố hoặc khóa. Chỉ có thể tra cứu.",
                "payroll.adjustment_conflict" => "Khoản điều chỉnh đã thay đổi hoặc đã bị hủy. Hãy tải lại danh sách.",
                "payroll.employee_outside_period" => "Nhân viên không có thời gian làm việc hợp lệ trong kỳ đã chọn.",
                "payroll.salary_closed_period" => "Ngày hiệu lực ảnh hưởng đến kỳ lương đã công bố hoặc khóa. Hãy chọn ngày sau kỳ đó.",
                "payroll.salary_effective_order" => "Ngày hiệu lực phải sau ngày bắt đầu của mức lương gần nhất.",
                _ when response.StatusCode == HttpStatusCode.Forbidden => "Tài khoản không có quyền thực hiện thao tác này.",
                _ when response.StatusCode == HttpStatusCode.Unauthorized => "Phiên đăng nhập đã hết. Vui lòng đăng nhập lại.",
                _ => problem?.Detail ?? $"Máy chủ trả lỗi {(int)response.StatusCode}."
            };
            throw new HttpRequestException(message, null, response.StatusCode);
        }
    }
}
