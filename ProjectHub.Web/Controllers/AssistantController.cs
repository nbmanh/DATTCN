using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectHub.Web.Data;
using ProjectHub.Web.Infrastructure;
using ProjectHub.Web.Models.Entities;
using ProjectHub.Web.Services;
using ProjectHub.Web.ViewModels;

namespace ProjectHub.Web.Controllers;

[Authorize]
[Route("assistant")]
public sealed class AssistantController(ProjectHubChatService chat, AppDbContext db) : Controller
{
    private static readonly ConcurrentDictionary<Guid, DateTimeOffset> LastRequests = new();

    // ── helpers ───────────────────────────────────────────────────────────────

    private bool TryThrottle(out IActionResult? result)
    {
        var userId = User.GetUserId();
        var now = DateTimeOffset.UtcNow;
        if (LastRequests.TryGetValue(userId, out var last) && now - last < TimeSpan.FromSeconds(3))
        {
            result = StatusCode(StatusCodes.Status429TooManyRequests,
                new { error = "Bạn gửi hơi nhanh. Chờ một chút rồi thử lại." });
            return true;
        }
        LastRequests[userId] = now;
        result = null;
        return false;
    }

    private string CurrentRole() => string.Join(", ", new[]
    {
        User.IsInRole("Student")                                                         ? "Sinh viên"  : null,
        User.IsInRole("Lecturer")                                                        ? "Giảng viên" : null,
        User.IsInRole("EnterpriseMentor")                                                ? "Doanh nghiệp" : null,
        User.IsInRole("Admin") || User.IsInRole("TrainingManager")
            || User.IsInRole("DepartmentHead")                                           ? "Quản lý"    : null
    }.Where(v => v is not null));

    private static IActionResult HandleAiError(Exception ex) => ex switch
    {
        InvalidOperationException => new ObjectResult(new { error = ex.Message })
            { StatusCode = StatusCodes.Status503ServiceUnavailable },
        HttpRequestException => new ObjectResult(
            new { error = "Không kết nối được trợ lý AI. Kiểm tra mạng rồi thử lại." })
            { StatusCode = StatusCodes.Status503ServiceUnavailable },
        JsonException => new ObjectResult(
            new { error = "Trợ lý AI chưa trả lời được. Thử lại sau." })
            { StatusCode = StatusCodes.Status503ServiceUnavailable },
        _ => new ObjectResult(new { error = "Lỗi không xác định. Thử lại sau." })
            { StatusCode = StatusCodes.Status500InternalServerError }
    };

    // ── endpoints ─────────────────────────────────────────────────────────────

    /// <summary>Hội thoại chung: hướng dẫn quy trình, giải đáp thắc mắc.</summary>
    [HttpPost("chat"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Chat([FromBody] AssistantChatRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid || request.Messages.Count == 0 || request.Messages[^1].Role != "user")
            return BadRequest(new { error = "Tin nhắn chưa hợp lệ. Hãy nhập câu hỏi rồi gửi lại." });

        if (TryThrottle(out var throttled)) return throttled!;

        try
        {
            var reply = await chat.ReplyAsync(CurrentRole(), request.Messages, ct);
            return Ok(new { reply });
        }
        catch (Exception ex) { return HandleAiError(ex); }
    }

    /// <summary>
    /// Gợi ý đề tài phù hợp: lấy hồ sơ sinh viên + danh sách đề tài thực từ DB rồi gọi AI.
    /// Chỉ dành cho role Student.
    /// </summary>
    [HttpPost("suggest-topics"), ValidateAntiForgeryToken]
    [Authorize(Roles = "Student")]
    public async Task<IActionResult> SuggestTopics([FromBody] SuggestTopicsRequest request, CancellationToken ct)
    {
        if (TryThrottle(out var throttled)) return throttled!;

        var studentId = User.GetUserId();

        // Lấy hồ sơ sinh viên
        var studentUser = await db.Users.AsNoTracking()
            .Include(u => u.StudentProfile)
            .FirstOrDefaultAsync(u => u.Id == studentId, ct);

        if (studentUser is null)
            return NotFound(new { error = "Không tìm thấy hồ sơ sinh viên." });

        var studentCtx = new StudentContextInfo(
            studentUser.FullName,
            studentUser.Major,
            studentUser.Skills,
            studentUser.Interests,
            studentUser.GPA,
            studentUser.CompletedCredits);

        // Lấy đề tài đang mở, còn chỗ nhận nhóm, thuộc kỳ học hoạt động
        var topics = await db.Topics.AsNoTracking()
            .Include(t => t.Lecturer)
            .Include(t => t.Semester)
            .Where(t => t.Status == TopicStatus.Open
                     && t.CurrentTeams < t.MaxTeams
                     && t.Semester.IsActive)
            .OrderBy(t => t.Field)
            .ThenBy(t => t.Title)
            .Take(30) // giới hạn để tránh vượt token
            .ToListAsync(ct);

        var topicCtxList = topics.Select(t => new TopicContextInfo(
            t.Title,
            t.Field,
            t.Technologies,
            t.Objectives.Length > 200 ? t.Objectives[..200] + "…" : t.Objectives,
            t.Lecturer.FullName,
            t.MaxTeams - t.CurrentTeams
        )).ToList();

        try
        {
            var reply = await chat.SuggestTopicsAsync(studentCtx, topicCtxList, request.AdditionalRequest, ct);
            return Ok(new { reply, topicCount = topicCtxList.Count });
        }
        catch (Exception ex) { return HandleAiError(ex); }
    }

    /// <summary>Giải thích và tư vấn một đề tài cụ thể dựa trên hồ sơ sinh viên.</summary>
    [HttpPost("explain-topic"), ValidateAntiForgeryToken]
    [Authorize(Roles = "Student")]
    public async Task<IActionResult> ExplainTopic([FromBody] ExplainTopicRequest request, CancellationToken ct)
    {
        if (TryThrottle(out var throttled)) return throttled!;

        var studentId = User.GetUserId();

        var studentUser = await db.Users.AsNoTracking()
            .Include(u => u.StudentProfile)
            .FirstOrDefaultAsync(u => u.Id == studentId, ct);

        var topic = await db.Topics.AsNoTracking()
            .Include(t => t.Lecturer)
            .FirstOrDefaultAsync(t => t.Id == request.TopicId, ct);

        if (topic is null)
            return NotFound(new { error = "Không tìm thấy đề tài." });

        var studentCtx = new StudentContextInfo(
            studentUser?.FullName ?? "Sinh viên",
            studentUser?.Major ?? "",
            studentUser?.Skills ?? "",
            studentUser?.Interests ?? "",
            studentUser?.GPA,
            studentUser?.CompletedCredits);

        var topicCtx = new TopicContextInfo(
            topic.Title, topic.Field, topic.Technologies, topic.Objectives,
            topic.Lecturer.FullName, topic.MaxTeams - topic.CurrentTeams);

        try
        {
            var reply = await chat.ExplainTopicAsync(topicCtx, studentCtx, ct);
            return Ok(new { reply });
        }
        catch (Exception ex) { return HandleAiError(ex); }
    }
}
