using Microsoft.AspNetCore.Mvc.Controllers;
using ProjectHub.Web.Data;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Infrastructure;

public sealed class AuditLogMiddleware(RequestDelegate next, ILogger<AuditLogMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context, IServiceScopeFactory scopes)
    {
        await next(context);
        if (context.Request.Method is "GET" or "HEAD" or "OPTIONS"
            || context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>() is not null
            || context.Request.Path.StartsWithSegments("/lib")
            || context.Request.Path.StartsWithSegments("/css")
            || context.Request.Path.StartsWithSegments("/js")) return;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var action = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
            var area = context.Request.RouteValues.TryGetValue("area", out var routeArea) ? routeArea?.ToString() : null;
            var routeName = action is null
                ? context.Request.Path.Value ?? "HTTP"
                : string.Join("/", new[] { area, action.ControllerName, action.ActionName }.Where(value => !string.IsNullOrWhiteSpace(value)));
            var entityId = context.Request.RouteValues.TryGetValue("id", out var routeId)
                ? routeId?.ToString()
                : context.Request.Query["id"].FirstOrDefault();
            if (string.IsNullOrWhiteSpace(entityId) && context.Request.HasFormContentType
                && !context.Request.ContentType!.StartsWith("multipart/", StringComparison.OrdinalIgnoreCase))
            {
                var form = await context.Request.ReadFormAsync(CancellationToken.None);
                entityId = new[] { "id", "assignmentId", "runId", "teamId", "placementId", "semesterId", "topicId", "studentId", "submissionId", "evaluationId", "companyId", "opportunityId" }
                    .Select(key => form[key].FirstOrDefault())
                    .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
            }
            entityId ??= context.Request.Path.Value ?? "";

            db.AuditLogs.Add(new AuditLog
            {
                Id = Guid.NewGuid(),
                ActorId = Guid.TryParse(context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var id) ? id : null,
                Action = $"{context.Request.Method} {routeName}",
                EntityType = action?.ControllerName ?? "HTTP",
                EntityId = entityId,
                Details = $"Status={context.Response.StatusCode}",
                RemoteAddress = context.Connection.RemoteIpAddress?.ToString() ?? "",
                CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        }
        catch (Exception ex) { logger.LogWarning(ex, "Could not write audit event for {Path}", context.Request.Path); }
    }
}
