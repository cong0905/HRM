using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography.X509Certificates;

namespace HRM.GUI.Integration;

public sealed class HrmApiSession : IDisposable
{
    private sealed record Tokens(string AccessToken, string RefreshToken, long ExpiresIn);
    internal sealed record AccountAccess(Guid Id, string[] Roles, string[] Permissions)
    {
        internal bool Can(string permission) => Permissions.Contains(permission, StringComparer.Ordinal);
    }
    private sealed record EmployeeProfile(Guid UserId, string EmployeeCode, string FullName);
    private sealed record Delivery(string Message);
    internal sealed record DesktopIdentity(string EmployeeCode, string FullName, string DesktopRole, bool CanManageAccounts,
        bool CanReadDepartments, bool CanManageDepartments, bool CanReadEmployees, bool CanManageEmployees,
        bool CanReadOwnPayroll, bool CanReadTeamPayroll, bool CanReadOwnAttendance, bool CanReadTeamAttendance, bool CanManageAttendance,
        bool CanManageAttendanceNetworks, bool CanReadCalendar, bool CanManageCalendar, bool CanReadOwnPerformance,
        bool CanManagePerformance, bool CanManageRecruitment, bool CanReadOwnLeave, bool CanReadTeamLeave,
        bool CanApproveLeave, bool CanCreateOwnLeave, bool CanCancelOwnLeave);
    private readonly HttpClient? _client;
    private readonly SemaphoreSlim _gate = new(1);
    private volatile Tokens? _tokens;
    private DateTimeOffset _refreshAt;

    public bool Enabled => _client is not null;
    public bool HasSession => _tokens is not null;
    internal event EventHandler? SessionInvalidated;

    public HrmApiSession(string? origin, string? pinnedCertificatePath)
    {
        if (string.IsNullOrWhiteSpace(origin)) return;
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var address) || address.Scheme != Uri.UriSchemeHttps ||
            address.AbsolutePath != "/" || !string.IsNullOrEmpty(address.UserInfo + address.Query + address.Fragment))
            throw new InvalidOperationException("HrmApi:Origin phải là địa chỉ HTTPS của API.");

        var handler = new HttpClientHandler { AllowAutoRedirect = false };
        if (!string.IsNullOrWhiteSpace(pinnedCertificatePath))
        {
            using var certificate = X509Certificate2.CreateFromPem(File.ReadAllText(pinnedCertificatePath));
            var hash = certificate.GetCertHashString(System.Security.Cryptography.HashAlgorithmName.SHA256);
            handler.ServerCertificateCustomValidationCallback = (_, received, _, errors) =>
                received is not null &&
                (errors & (System.Net.Security.SslPolicyErrors.RemoteCertificateNameMismatch |
                    System.Net.Security.SslPolicyErrors.RemoteCertificateNotAvailable)) == 0 &&
                received.NotBefore.ToUniversalTime() <= DateTime.UtcNow && received.NotAfter.ToUniversalTime() >= DateTime.UtcNow &&
                string.Equals(hash, received.GetCertHashString(System.Security.Cryptography.HashAlgorithmName.SHA256), StringComparison.OrdinalIgnoreCase);
        }

        _client = new HttpClient(handler) { BaseAddress = address, Timeout = TimeSpan.FromSeconds(12) };
    }

    public async Task<bool> SignInAsync(string username, string password)
    {
        if (_client is null) return true;
        await _gate.WaitAsync();
        try
        {
            _tokens = null;
            using var response = await _client.PostAsJsonAsync("/api/v1/auth/mobile/login", new { username, password });
            if (response.StatusCode == HttpStatusCode.Unauthorized) return false;
            await SetTokensAsync(response);
            return true;
        }
        finally { _gate.Release(); }
    }

    private async Task SetTokensAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        _tokens = await response.Content.ReadFromJsonAsync<Tokens>() ?? throw new InvalidOperationException("API không trả về phiên đăng nhập.");
        _refreshAt = DateTimeOffset.UtcNow.AddSeconds(Math.Max(0, _tokens.ExpiresIn - 45));
    }

    internal async Task<DesktopIdentity?> ReadDesktopIdentityAsync()
    {
        using var profileResponse = await SendAsync(HttpMethod.Get, "/api/v1/me/profile");
        if (profileResponse.StatusCode == HttpStatusCode.NotFound) return null;
        profileResponse.EnsureSuccessStatusCode();
        var profile = await profileResponse.Content.ReadFromJsonAsync<EmployeeProfile>();
        var access = await ReadAccessAsync();
        if (profile is null || profile.UserId != access.Id || string.IsNullOrWhiteSpace(profile.EmployeeCode))
            return null;

        var role = access.Can("desktop.admin_access")
            ? "Admin" : access.Roles.Contains("HR", StringComparer.Ordinal) ? "HR" : "Nhân viên";
        return new(profile.EmployeeCode, profile.FullName, role, access.Can("accounts.manage"),
            access.Can("departments.read"), access.Can("departments.manage"),
            access.Can("employees.read"), access.Can("employees.manage"), access.Can("payroll.read_own"), access.Can("payroll.read_all"),
            access.Can("attendance.read_own"), access.Can("attendance.read_all"), access.Can("attendance.manage"),
            access.Can("attendance.networks_manage"), access.Can("calendar.read"), access.Can("calendar.manage"),
            access.Can("performance.read_own"), access.Can("performance.manage"), access.Can("recruitment.manage"),
            access.Can("leaves.read_own"), access.Can("leaves.read_all"),
            access.Can("leaves.approve"), access.Can("leaves.create_own"), access.Can("leaves.cancel_own"));
    }

    internal async Task<AccountAccess> ReadAccessAsync()
    {
        using var response = await SendAsync(HttpMethod.Get, "/api/v1/access/me");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<AccountAccess>()
            ?? throw new InvalidOperationException("Máy chủ không trả quyền tài khoản.");
    }

    internal async Task<bool> ChangePasswordAsync(string currentPassword, string newPassword)
    {
        using var response = await SendAsync(HttpMethod.Post, "/api/v1/auth/change-password", new { currentPassword, newPassword });
        if (response.StatusCode == HttpStatusCode.BadRequest) return false;
        response.EnsureSuccessStatusCode();
        return true;
    }

    internal async Task<string> RequestPasswordResetAsync(string email)
    {
        if (_client is null) throw new InvalidOperationException("Chưa cấu hình máy chủ tài khoản.");
        using var response = await _client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<Delivery>())?.Message ?? "Yêu cầu đã được tiếp nhận.";
    }

    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body = null, string? idempotencyKey = null)
    {
        if (_client is null) throw new InvalidOperationException("Chưa cấu hình API dùng chung.");
        Tokens sentTokens;
        var invalidated = false;
        await _gate.WaitAsync();
        try
        {
            if (_tokens is null) throw new InvalidOperationException("Đăng nhập lại để truy cập API.");
            if (DateTimeOffset.UtcNow >= _refreshAt)
            {
                using var response = await _client.PostAsJsonAsync("/api/v1/auth/mobile/refresh", new { _tokens.RefreshToken });
                if (response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    _tokens = null;
                    invalidated = true;
                }
                await SetTokensAsync(response);
            }
            sentTokens = _tokens!;
        }
        finally
        {
            _gate.Release();
            if (invalidated) SessionInvalidated?.Invoke(this, EventArgs.Empty);
        }

        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sentTokens.AccessToken);
        if (idempotencyKey is not null) request.Headers.Add("Idempotency-Key", idempotencyKey);
        if (body is not null) request.Content = JsonContent.Create(body);
        var result = await _client.SendAsync(request);
        if (result.StatusCode == HttpStatusCode.Unauthorized)
        {
            await _gate.WaitAsync();
            try
            {
                // An earlier request must not clear a newly opened or refreshed session.
                if (ReferenceEquals(_tokens, sentTokens))
                {
                    _tokens = null;
                    invalidated = true;
                }
            }
            finally { _gate.Release(); }
            if (invalidated) SessionInvalidated?.Invoke(this, EventArgs.Empty);
        }
        return result;
    }

    public async Task SignOutAsync()
    {
        await _gate.WaitAsync();
        try
        {
            var tokens = _tokens;
            _tokens = null;
            if (_client is null || tokens is null) return;
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
            using var response = await _client.SendAsync(request);
            if (response.StatusCode != HttpStatusCode.Unauthorized) response.EnsureSuccessStatusCode();
        }
        finally { _gate.Release(); }
    }

    public void Dispose()
    {
        _client?.Dispose();
        _gate.Dispose();
    }
}
