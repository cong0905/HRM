using System.Net.Http.Json;
using HRM.BLL.Interfaces;

namespace HRM.GUI.Integration;

internal sealed class ApiAssistantService(HrmApiSession session) : IGeminiService
{
    private sealed record AssistantReply(string? Answer);
    private sealed record Problem(string? Detail);

    public async Task<string> GetResponseAsync(string userMessage, string systemInstruction = "")
    {
        using var response = await session.SendAsync(HttpMethod.Post, "/api/v1/assistant", new { question = userMessage });
        if (response.IsSuccessStatusCode)
        {
            var reply = await response.Content.ReadFromJsonAsync<AssistantReply>();
            return reply?.Answer ?? "Máy chủ chưa trả lời câu hỏi.";
        }

        if (response.Content.Headers.ContentType?.MediaType == "application/problem+json")
        {
            var problem = await response.Content.ReadFromJsonAsync<Problem>();
            if (!string.IsNullOrWhiteSpace(problem?.Detail)) return problem.Detail;
        }

        return response.StatusCode == System.Net.HttpStatusCode.Unauthorized
            ? "Phiên đã hết hạn. Vui lòng đăng nhập lại."
            : "Chưa nhận được câu trả lời. Bạn có thể thử lại.";
    }
}
