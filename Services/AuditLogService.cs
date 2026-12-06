using YiFangLab.Data;
using YiFangLab.Models;

namespace YiFangLab.Services;

/// <summary>
/// 后台敏感操作的审计日志写入。调用方传入数据库上下文，便于和业务写入共享事务。
/// </summary>
public static class AuditLogService
{
    public static async Task WriteAsync(
        AppDbContext db,
        int? actorId,
        string action,
        string targetType,
        int? targetId,
        string detail,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetType);

        db.AuditLogEntries.Add(new AuditLogEntry
        {
            ActorId = actorId,
            Action = Truncate(action, 50),
            TargetType = Truncate(targetType, 50),
            TargetId = targetId,
            Detail = Truncate(detail ?? string.Empty, 2000),
            CreatedAt = DateTime.UtcNow
        });

        await db.SaveChangesAsync(cancellationToken);
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
