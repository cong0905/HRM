using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json;
using HRM.Next.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HRM.Next.Api.Controllers;

public sealed record AssistantQuestion([Required, StringLength(2000)] string Question);
public sealed record AssistantAnswer(string Answer);

[Authorize, ApiController, Route("api/v1/assistant")]
public sealed class AssistantController(HrmDbContext db, TimeProvider clock, IConfiguration config, IHttpClientFactory clients) : ControllerBase
{
    // CookieCsrfMiddleware validates web session cookies. Native clients authenticate with bearer tokens.
    [HttpPost]
    public async Task<ActionResult<AssistantAnswer>> Ask(AssistantQuestion request, CancellationToken token)
    {
        var question = request.Question.Trim();
        var year = clock.GetUtcNow().AddHours(7).Year;
        if (question.Contains("phép", StringComparison.OrdinalIgnoreCase) &&
            new[] { "còn", "bao nhiêu", "số dư" }.Any(word => question.Contains(word, StringComparison.OrdinalIgnoreCase)))
        {
            var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var remaining = await (from balance in db.LeaveBalances
                                   join employee in db.EmployeeProfiles on balance.EmployeeId equals employee.Id
                                   where employee.UserId == userId && balance.Year == year
                                   select (decimal?)(balance.AllocatedDays - balance.UsedDays)).SingleOrDefaultAsync(token);
            return new AssistantAnswer(remaining.HasValue
                ? $"Bạn còn {remaining:0.##} ngày phép trong năm {year}."
                : $"Chưa có quỹ phép năm {year} cho tài khoản của bạn.");
        }

        var key = config["Gemini:ApiKey"];
        if (string.IsNullOrWhiteSpace(key))
            return Problem(statusCode: 503, detail: "Máy chủ chưa cấu hình Gemini. Bạn vẫn có thể hỏi số ngày phép còn lại.");
        using var message = new HttpRequestMessage(HttpMethod.Post,
            "https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash-lite:generateContent");
        message.Headers.Add("x-goog-api-key", key);
        message.Content = JsonContent.Create(new {
            systemInstruction = new { parts = new[] { new { text = "Bạn là trợ lý HRM. Trả lời bằng tiếng Việt. Chỉ hướng dẫn nghiệp vụ, không suy đoán dữ liệu cá nhân." } } },
            contents = new[] { new { parts = new[] { new { text = question } } } }
        });
        using var client = clients.CreateClient();
        using var response = await client.SendAsync(message, token);
        if (!response.IsSuccessStatusCode) return Problem(statusCode: 502, detail: "Gemini tạm thời chưa thể trả lời.");
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(token), cancellationToken: token);
        if (json.RootElement.TryGetProperty("candidates", out var candidates) && candidates.GetArrayLength() > 0 &&
            candidates[0].TryGetProperty("content", out var content) && content.TryGetProperty("parts", out var parts))
        {
            var answer = string.Concat(parts.EnumerateArray().Where(p => p.TryGetProperty("text", out _)).Select(p => p.GetProperty("text").GetString()));
            if (!string.IsNullOrWhiteSpace(answer)) return new AssistantAnswer(answer);
        }
        return Problem(statusCode: 502, detail: "Gemini chưa trả về câu trả lời.");
    }
}
