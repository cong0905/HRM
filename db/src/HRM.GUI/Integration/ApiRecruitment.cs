using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace HRM.GUI.Integration;

internal sealed class ApiRecruitment(HrmApiSession session, string module = "tuyển dụng")
{
    internal const string Jobs = "/api/v1/recruitment/jobs";
    internal const string Candidates = "/api/v1/recruitment/candidates";
    internal const string Interviews = "/api/v1/recruitment/interviews";
    internal const string Departments = "/api/v1/departments";
    internal const string Employees = "/api/v1/personnel-lookups/employees";
    internal sealed record Page(JsonElement[] Items, long TotalCount);
    private sealed record Problem(string? Detail, string? Title, Dictionary<string, string[]>? Errors);

    internal async Task<Page> ListAsync(string path, int page, int pageSize, string search = "")
    {
        using var response = await SendAsync(HttpMethod.Get,
            $"{path}{(path.Contains('?') ? '&' : '?')}page={page}&pageSize={pageSize}&search={Uri.EscapeDataString(search)}");
        return await response.Content.ReadFromJsonAsync<Page>()
            ?? throw new InvalidOperationException("Máy chủ không trả danh sách.");
    }

    internal async Task SaveAsync(string path, JsonElement? previous, Dictionary<string, object?> body)
    {
        using var response = await SendWriteAsync(path, previous, body);
    }

    internal async Task<JsonElement> SaveAndReadAsync(string path, JsonElement? previous, Dictionary<string, object?> body)
    {
        using var response = await SendWriteAsync(path, previous, body);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private Task<HttpResponseMessage> SendWriteAsync(string path, JsonElement? previous, Dictionary<string, object?> body)
    {
        if (previous is { } row)
        {
            body["rowVersion"] = Text(row, "rowVersion");
            return SendAsync(HttpMethod.Put, $"{path}/{Text(row, "id")}", body);
        }
        return SendAsync(HttpMethod.Post, path, body);
    }

    internal async Task RemoveAsync(string path, JsonElement row)
    {
        var version = Uri.EscapeDataString(Text(row, "rowVersion") ?? "");
        using var response = await SendAsync(HttpMethod.Delete, $"{path}/{Text(row, "id")}?rowVersion={version}");
    }

    internal async Task<List<JsonElement>> AllAsync(string path)
    {
        var items = new List<JsonElement>();
        for (var page = 1; ; page++)
        {
            var response = await ListAsync(path, page, 100);
            items.AddRange(response.Items);
            if (response.Items.Length == 0 || items.Count >= response.TotalCount) return items;
        }
    }

    internal static string? Text(JsonElement item, string property)
    {
        if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty(property, out var value) ||
            value.ValueKind == JsonValueKind.Null) return null;
        return value.ToString();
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
            var message = response.StatusCode switch
            {
                HttpStatusCode.Unauthorized => "Phiên đã hết hạn. Vui lòng đăng nhập lại.",
                HttpStatusCode.Forbidden => $"Bạn không có quyền quản lý {module}.",
                HttpStatusCode.NotFound => "Bản ghi không còn tồn tại. Hãy tải lại.",
                HttpStatusCode.BadRequest when problem?.Errors?.Values.FirstOrDefault()?.FirstOrDefault() is { } validation => validation,
                _ => problem?.Detail ?? problem?.Title ?? $"Không thực hiện được thao tác {module}."
            };
            throw new HttpRequestException(message, null, response.StatusCode);
        }
    }
}
