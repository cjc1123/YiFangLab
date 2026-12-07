using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;

namespace YiFangLab.Controllers;

/// <summary>
/// 管理后台首页：汇总用户、数据集、实验、记录、评论、笔记和反馈的计数，
/// 提供数据库健康检查与最近审计入口，让管理员一屏看清站点状态。
/// </summary>
[Authorize(Roles = "Admin")]
public class AdminDashboardController(AppDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var userCount = await db.Users.AsNoTracking().CountAsync(cancellationToken);
        var datasetCount = await db.Datasets.AsNoTracking().CountAsync(cancellationToken);
        var experimentCount = await db.Experiments.AsNoTracking().CountAsync(cancellationToken);
        var recordCount = await db.ExperimentRecords.AsNoTracking().CountAsync(cancellationToken);
        var commentCount = await db.ExperimentComments.AsNoTracking().CountAsync(cancellationToken);
        var noteCount = await db.ExperimentNotes.AsNoTracking().CountAsync(cancellationToken);
        var feedbackCount = await db.FeedbackEntries.AsNoTracking().CountAsync(cancellationToken);

        var stats = new List<AdminStatCard>
        {
            new("注册用户", userCount, Url.Action("Index", "AdminUser")),
            new("数据集", datasetCount, Url.Action("Index", "AdminDataset")),
            new("实验", experimentCount, Url.Action("Index", "AdminExperiment")),
            new("实验记录", recordCount, null),
            new("评论", commentCount, null),
            new("学习笔记", noteCount, null),
            new("意见反馈", feedbackCount, null)
        };

        var recent = await LoadRecentAuditAsync(8, cancellationToken);
        return View(new AdminDashboardViewModel(stats, recent, DateTime.UtcNow));
    }

    [HttpGet]
    public async Task<IActionResult> Health(CancellationToken cancellationToken)
    {
        var canConnect = await db.Database.CanConnectAsync(cancellationToken);
        var databaseName = string.Empty;
        var pendingMigrations = new List<string>();
        var appliedMigrationCount = 0;

        if (canConnect)
        {
            databaseName = db.Database.GetDbConnection().Database;
            pendingMigrations = (await db.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();
            appliedMigrationCount = (await db.Database.GetAppliedMigrationsAsync(cancellationToken)).Count();
        }

        var tables = new List<AdminTableRow>();
        if (canConnect)
        {
            tables.Add(new AdminTableRow("Users", "用户", await db.Users.AsNoTracking().CountAsync(cancellationToken)));
            tables.Add(new AdminTableRow("UserProfiles", "用户资料", await db.UserProfiles.AsNoTracking().CountAsync(cancellationToken)));
            tables.Add(new AdminTableRow("Datasets", "数据集", await db.Datasets.AsNoTracking().CountAsync(cancellationToken)));
            tables.Add(new AdminTableRow("DataSources", "数据来源", await db.DataSources.AsNoTracking().CountAsync(cancellationToken)));
            tables.Add(new AdminTableRow("ImportBatches", "导入批次", await db.ImportBatches.AsNoTracking().CountAsync(cancellationToken)));
            tables.Add(new AdminTableRow("Experiments", "实验", await db.Experiments.AsNoTracking().CountAsync(cancellationToken)));
            tables.Add(new AdminTableRow("ExperimentRecords", "实验记录", await db.ExperimentRecords.AsNoTracking().CountAsync(cancellationToken)));
            tables.Add(new AdminTableRow("RecordPoints", "记录数据点", await db.RecordPoints.AsNoTracking().CountAsync(cancellationToken)));
            tables.Add(new AdminTableRow("ExperimentNotes", "学习笔记", await db.ExperimentNotes.AsNoTracking().CountAsync(cancellationToken)));
            tables.Add(new AdminTableRow("ExperimentComments", "评论", await db.ExperimentComments.AsNoTracking().CountAsync(cancellationToken)));
            tables.Add(new AdminTableRow("ExperimentBookmarks", "收藏", await db.ExperimentBookmarks.AsNoTracking().CountAsync(cancellationToken)));
            tables.Add(new AdminTableRow("QuizAttempts", "知识小测记录", await db.QuizAttempts.AsNoTracking().CountAsync(cancellationToken)));
            tables.Add(new AdminTableRow("FeedbackEntries", "意见反馈", await db.FeedbackEntries.AsNoTracking().CountAsync(cancellationToken)));
            tables.Add(new AdminTableRow("AuditLogEntries", "审计日志", await db.AuditLogEntries.AsNoTracking().CountAsync(cancellationToken)));
        }

        return View(new AdminHealthViewModel(
            canConnect,
            databaseName,
            pendingMigrations,
            appliedMigrationCount,
            tables));
    }

    [HttpGet]
    public async Task<IActionResult> Recent(CancellationToken cancellationToken)
    {
        var entries = await LoadRecentAuditAsync(20, cancellationToken);
        return View(new AdminRecentAuditViewModel(entries));
    }

    /// <summary>读取最近的审计日志，并把操作者编号换成昵称（找不到时显示账号或「系统」）。</summary>
    private async Task<IReadOnlyList<AdminAuditItem>> LoadRecentAuditAsync(
        int take,
        CancellationToken cancellationToken)
    {
        var entries = await db.AuditLogEntries
            .AsNoTracking()
            .OrderByDescending(item => item.CreatedAt)
            .ThenByDescending(item => item.Id)
            .Take(take)
            .ToListAsync(cancellationToken);

        if (entries.Count == 0)
        {
            return Array.Empty<AdminAuditItem>();
        }

        var actorIds = entries
            .Where(item => item.ActorId is not null)
            .Select(item => item.ActorId!.Value)
            .Distinct()
            .ToList();

        var actors = new Dictionary<int, string>();
        if (actorIds.Count > 0)
        {
            actors = await (from user in db.Users.AsNoTracking()
                            join profile in db.UserProfiles.AsNoTracking()
                                on user.Id equals profile.UserId into profiles
                            from profile in profiles.DefaultIfEmpty()
                            where actorIds.Contains(user.Id)
                            select new
                            {
                                user.Id,
                                Name = profile != null ? profile.DisplayName : user.Account
                            })
                .ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
        }

        return entries
            .Select(item => new AdminAuditItem(
                item.Id,
                item.Action,
                item.TargetType,
                item.TargetId,
                item.Detail,
                item.ActorId is int actorId ? actors.GetValueOrDefault(actorId, "系统") : "系统",
                item.CreatedAt))
            .ToList();
    }
}
