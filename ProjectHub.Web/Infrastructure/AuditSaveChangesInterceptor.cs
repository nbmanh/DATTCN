using System.Security.Claims;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using ProjectHub.Web.Data;
using ProjectHub.Web.Models.Entities;

namespace ProjectHub.Web.Infrastructure;

public sealed class AuditSaveChangesInterceptor(
    IHttpContextAccessor httpContextAccessor,
    ILogger<AuditSaveChangesInterceptor> logger) : SaveChangesInterceptor
{
    private static readonly HashSet<string> SensitiveFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "PasswordHash", "SecurityStamp", "ConcurrencyStamp", "PhoneNumber", "Email"
    };

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        AddAuditRows(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        AddAuditRows(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void AddAuditRows(DbContext? context)
    {
        if (context is not AppDbContext db) return;

        var http = httpContextAccessor.HttpContext;
        var actorId = Guid.TryParse(http?.User.FindFirstValue(ClaimTypes.NameIdentifier), out var parsedActor)
            ? parsedActor : (Guid?)null;
        var descriptor = http?.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
        var area = http?.Request.RouteValues.TryGetValue("area", out var routeArea) == true
            ? routeArea?.ToString() : null;
        var actionName = descriptor is null
            ? "Tác vụ hệ thống"
            : string.Join("/", new[] { area, descriptor.ControllerName, descriptor.ActionName }
                .Where(value => !string.IsNullOrWhiteSpace(value)));
        var action = $"{http?.Request.Method ?? "SYSTEM"} {actionName}";
        if (action.Length > 100) action = action[..100];
        var now = DateTimeOffset.UtcNow;

        var changedEntries = db.ChangeTracker.Entries()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Where(entry => entry.Entity is not AuditLog)
            .ToArray();

        foreach (var entry in changedEntries)
        {
            try
            {
                var fields = entry.State switch
                {
                    EntityState.Added => entry.Properties.Where(property => !property.Metadata.IsPrimaryKey()),
                    EntityState.Deleted => entry.Properties.Where(property => property.Metadata.IsPrimaryKey()),
                    _ => entry.Properties.Where(property => property.IsModified && !property.Metadata.IsPrimaryKey())
                };
                var changedFields = string.Join(",", fields.Select(property => property.Metadata.Name)
                    .Where(name => !SensitiveFields.Contains(name)).OrderBy(name => name, StringComparer.Ordinal));
                var key = string.Join("/", entry.Properties.Where(property => property.Metadata.IsPrimaryKey())
                    .Select(property => property.CurrentValue?.ToString() ?? ""));
                if (string.IsNullOrWhiteSpace(key)) key = "(bản ghi mới)";
                var entityType = entry.Metadata.ClrType.Name;
                if (entityType.Length > 100) entityType = entityType[..100];

                db.AuditLogs.Add(new AuditLog
                {
                    Id = Guid.NewGuid(), ActorId = actorId, Action = action,
                    EntityType = entityType, EntityId = key,
                    Details = $"{entry.State}; trường={changedFields}",
                    RemoteAddress = http?.Connection.RemoteIpAddress?.ToString() ?? "",
                    CreatedAt = now
                });
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not prepare audit entry for {EntityType}", entry.Metadata.ClrType.Name);
            }
        }
    }
}
