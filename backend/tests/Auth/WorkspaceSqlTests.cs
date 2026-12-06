using System.Net;
using System.Net.Http.Json;
using HRM.Next.Api.Auth;
using HRM.Next.Application.Authorization;
using Xunit;

namespace HRM.Next.Tests.Integration;

public sealed partial class FoundationSqlTests
{
    [Theory]
    [InlineData(HrmRoles.Employee, "/calendar", "/api/v1/work-calendars/now", HttpStatusCode.OK)]
    [InlineData(HrmRoles.SystemAdmin, "/audit", "/api/v1/audit-events", HttpStatusCode.OK)]
    [InlineData(HrmRoles.Employee, "/audit", "/api/v1/audit-events", HttpStatusCode.Forbidden)]
    [InlineData(HrmRoles.Employee, "/payroll/desktop-archive", "/api/v1/payroll/desktop-archive", HttpStatusCode.OK)]
    [InlineData(HrmRoles.Payroll, "/payroll/desktop-archive", "/api/v1/payroll/desktop-archive", HttpStatusCode.OK)]
    [InlineData(HrmRoles.SystemAdmin, "/payroll/desktop-archive", "/api/v1/payroll/desktop-archive", HttpStatusCode.Forbidden)]
    [InlineData(HrmRoles.Payroll, "/leave", "/api/v1/leave-requests", HttpStatusCode.OK)]
    public async Task WorkspaceShortcutsRetainPermissions(string role, string path, string resource, HttpStatusCode expected)
    {
        await using var harness = new AuthHarness(sql.ConnectionString);
        var user = await CreateUserWithRolesAsync(harness, "workspace-shortcut", role);
        using var mobile = await BearerClientAsync(harness, user);
        using var issue = await mobile.PostAsJsonAsync("/api/v1/auth/workspace/issue", new { path });
        Assert.Equal(HttpStatusCode.OK, issue.StatusCode);
        var ticket = await issue.Content.ReadFromJsonAsync<WorkspaceCode>();
        Assert.NotNull(ticket);

        using var webView = harness.Client();
        using var exchange = WorkspaceExchange(ticket.Code);
        using var redirect = await webView.SendAsync(exchange);
        Assert.Equal(HttpStatusCode.Redirect, redirect.StatusCode);
        Assert.Equal(path, redirect.Headers.Location?.OriginalString);

        using var data = await webView.GetAsync(resource);
        Assert.Equal(expected, data.StatusCode);

        using var replayRequest = WorkspaceExchange(ticket.Code);
        using var replay = await webView.SendAsync(replayRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
    }

    private static HttpRequestMessage WorkspaceExchange(string code)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/workspace/exchange");
        request.Headers.Add("X-Hrm-Workspace-Code", code);
        return request;
    }
}
