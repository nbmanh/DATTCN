using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Services;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Controllers;

[Authorize]
[Route("assistant")]
public sealed class AssistantController(ProjectHubChatService chat) : Controller
{
    private static readonly ConcurrentDictionary<Guid, DateTimeOffset> LastRequests = new();

    [HttpPost("chat"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Chat([FromBody] AssistantChatRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid || request.Messages.Count == 0 || request.Messages[^1].Role != "user")
            return BadRequest(new { error = "Tin nhắn chưa hợp lệ. Hãy nhập câu hỏi rồi gửi lại." });

        var userId = User.GetUserId();
        var now = DateTimeOffset.UtcNow;
        if (LastRequests.TryGetValue(userId, out var last) && now - last < TimeSpan.FromSeconds(3))
            return StatusCode(StatusCodes.Status429TooManyRequests, new { error = "Bạn gửi hơi nhanh. Chờ một chút rồi thử lại." });
        LastRequests[userId] = now;

        var role = string.Join(", ", new[]
        {
            User.IsInRole("Student") ? "Sinh viên" : null,
            User.IsInRole("Lecturer") ? "Giảng viên" : null,
            User.IsInRole("EnterpriseMentor") ? "Doanh nghiệp" : null,
            User.IsInRole("Admin") || User.IsInRole("TrainingManager") || User.IsInRole("DepartmentHead") ? "Quản lý" : null
        }.Where(value => value is not null));

        try
        {
            var reply = await chat.ReplyAsync(role, request.Messages, ct);
            return Ok(new { reply });
        }
        catch (InvalidOperationException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = ex.Message });
        }
        catch (HttpRequestException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "Không kết nối được trợ lý AI. Kiểm tra mạng rồi thử lại." });
        }
        catch (JsonException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "Trợ lý AI chưa trả lời được. Thử lại sau." });
        }
    }
}
