using Microsoft.AspNetCore.Mvc;
using ProjectHub.Web.Data;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Infrastructure;

public static class AuditLogExtensions
{
    public static void AddAuditLog(this AppDbContext db, ControllerBase controller, string action,
        string entityType, string entityId, string? details = null)
    {
        db.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(), ActorId = controller.User.GetUserId(), Action = action,
            EntityType = entityType, EntityId = entityId, Details = details ?? "",
            RemoteAddress = controller.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "",
            CreatedAt = DateTimeOffset.UtcNow
        });
    }
}
