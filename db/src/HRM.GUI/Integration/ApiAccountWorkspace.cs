using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace HRM.GUI.Integration;

internal sealed class ApiAccountWorkspace(HrmApiSession session)
{
    internal sealed record Account(Guid Id, string Username, bool IsActive, string[] Roles, bool CanEnable = false)
    {
        public string StateLabel => IsActive ? "Hoạt động" : CanEnable ? "Đã khóa" : "Chưa hoạt động";
        public string RoleLabels => Roles.Length == 0 ? "—" : string.Join(", ", Roles.Select(RoleLabel));
    }
    internal sealed record Page(Account[] Items, long TotalCount);
    internal sealed record ScopeEmployee(Guid EmployeeId, string EmployeeCode, string FullName, bool IsAssigned)
    {
        public string StateLabel => IsAssigned ? "Đã cấp" : "Chưa cấp";
    }
    internal sealed record ScopePage(ScopeEmployee[] Items, long TotalCount);
    private sealed record Problem(string? ErrorCode);

    internal Task<HrmApiSession.AccountAccess> AccessAsync() => session.ReadAccessAsync();

    internal async Task<Page> ListAsync(int page, string username)
    {
        using var response = await SendAsync(HttpMethod.Get,
            $"/api/v1/accounts?page={page}&pageSize=20&username={Uri.EscapeDataString(username)}");
        return await response.Content.ReadFromJsonAsync<Page>()
            ?? throw new InvalidOperationException("Máy chủ không trả danh sách tài khoản.");
    }

    internal async Task AssignRolesAsync(Guid id, string[] roles, string reason)
    {
        using var response = await SendAsync(HttpMethod.Put, $"/api/v1/accounts/{id}/roles", new { roles, reason });
    }

    internal async Task DisableAsync(Guid id, string reason)
    {
        using var response = await SendAsync(HttpMethod.Post, $"/api/v1/accounts/{id}/disable", new { reason });
    }

    internal async Task EnableAsync(Guid id, string reason)
    {
        using var response = await SendAsync(HttpMethod.Post, $"/api/v1/accounts/{id}/enable", new { reason });
    }

    internal async Task<ScopePage> ListScopeAsync(Guid id, int page, string keyword, bool? assigned)
    {
        var filter = assigned.HasValue ? $"&assigned={assigned.Value.ToString().ToLowerInvariant()}" : "";
        using var response = await SendAsync(HttpMethod.Get,
            $"/api/v1/accounts/{id}/scope-employees?page={page}&pageSize=20&keyword={Uri.EscapeDataString(keyword)}{filter}");
        return await response.Content.ReadFromJsonAsync<ScopePage>()
            ?? throw new InvalidOperationException("Máy chủ không trả danh sách phạm vi.");
    }

    internal async Task AssignScopeAsync(Guid id, Guid[] employeeIds, string reason)
    {
        using var response = await SendAsync(HttpMethod.Post, $"/api/v1/accounts/{id}/scopes", new { employeeIds, reason });
    }

    internal async Task RevokeScopeAsync(Guid id, Guid employeeId, string reason)
    {
        using var response = await SendAsync(HttpMethod.Delete, $"/api/v1/accounts/{id}/scopes/{employeeId}", new { reason });
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body = null)
    {
        var response = await session.SendAsync(method, path, body);
        if (response.IsSuccessStatusCode) return response;
        using (response)
        {
            Problem? problem = null;
            try { problem = await response.Content.ReadFromJsonAsync<Problem>(); }
            catch (Exception ex) when (ex is JsonException or NotSupportedException) { }
            var message = problem?.ErrorCode switch
            {
                "accounts.cannot_modify_own_roles" => "Bạn không thể đổi vai trò của chính mình.",
                "accounts.cannot_disable_self" => "Bạn không thể khóa tài khoản đang đăng nhập.",
                "accounts.enable_not_available" => "Tài khoản này không đủ điều kiện mở khóa. Hãy kiểm tra trạng thái hồ sơ.",
                "accounts.user_not_found" => "Tài khoản không còn tồn tại. Hãy tải lại danh sách.",
                "accounts.invalid_role" => "Vai trò không hợp lệ.",
                "accounts.cannot_modify_own_scope" => "Bạn không thể tự thay đổi phạm vi quản lý.",
                "accounts.scope_not_found" => "Phạm vi đã được thu hồi. Hãy tải lại danh sách.",
                _ when response.StatusCode == HttpStatusCode.Forbidden => "Bạn không có quyền thực hiện thao tác này.",
                _ when response.StatusCode == HttpStatusCode.Unauthorized => "Phiên đăng nhập đã hết. Hãy đăng nhập lại.",
                _ => "Máy chủ từ chối thao tác tài khoản. Hãy tải lại và thử lại."
            };
            throw new HttpRequestException(message, null, response.StatusCode);
        }
    }

    internal static string RoleLabel(string role) => role switch
    {
        "Employee" => "Nhân viên",
        "HR" => "Nhân sự",
        "Payroll" => "Phụ trách lương",
        "SystemAdmin" => "Quản trị hệ thống",
        _ => role
    };
}
