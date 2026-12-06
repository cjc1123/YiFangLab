using System.Globalization;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;

namespace YiFangLab.Controllers;

/// <summary>
/// 后台审计日志：分页查看后台敏感操作，按操作者和动作筛选，并导出 UTF-8 BOM 的 CSV。
/// 审计写入由各自的业务控制器调用 Services/AuditLogService，本控制器只读。
/// </summary>
[Authorize(Roles = "Admin")]
public class AuditLogController(AppDbContext db) : Controller
{
    private const int PageSize = 20;

    [HttpGet]
    public async Task<IActionResult> Index(
        string? actor,
        string? operation,
        int page = 1,
        CancellationToken cancellationToken = default)
    {
        var actorIds = await ResolveActorIdsAsync(actor, cancellationToken);
        var query = BuildQuery(actorIds, operation);

        var total = await query.CountAsync(cancellationToken);
        var pageCount = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        var currentPage = Math.Clamp(page, 1, pageCount);

        var logs = await LoadRowsAsync(
            query,
            (currentPage - 1) * PageSize,
            PageSize,
            cancellationToken);

        var operations = await db.AuditLogEntries
            .AsNoTracking()
            .Select(entry => entry.Action)
            .Distinct()
            .OrderBy(action => action)
            .ToListAsync(cancellationToken);

        return View(new AuditLogIndexViewModel(
            logs,
            operations,
            Trimmed(actor),
            Trimmed(operation),
            currentPage,
            pageCount,
            total,
            PageSize));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var entry = await db.AuditLogEntries
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (entry is null)
        {
            return NotFound();
        }

        var actor = await LoadActorInfoAsync(entry.ActorId, cancellationToken);

        return View(new AuditLogDetailsViewModel(
            entry.Id,
            actor.DisplayName,
            actor.Account,
            entry.Action,
            entry.TargetType,
            TargetTypeLabel(entry.TargetType),
            entry.TargetId,
            entry.Detail,
            entry.CreatedAt));
    }

    [HttpGet]
    public async Task<IActionResult> Export(
        string? actor,
        string? operation,
        CancellationToken cancellationToken)
    {
        var actorIds = await ResolveActorIdsAsync(actor, cancellationToken);
        var query = BuildQuery(actorIds, operation);

        var entries = await query
            .OrderByDescending(entry => entry.CreatedAt)
            .ThenByDescending(entry => entry.Id)
            .ToListAsync(cancellationToken);

        var actorIdsToLoad = entries
            .Where(entry => entry.ActorId.HasValue)
            .Select(entry => entry.ActorId!.Value)
            .Distinct()
            .ToList();

        var accounts = await db.Users
            .AsNoTracking()
            .Where(user => actorIdsToLoad.Contains(user.Id))
            .Select(user => new { user.Id, user.Account })
            .ToDictionaryAsync(item => item.Id, item => item.Account, cancellationToken);

        var displayNames = await db.UserProfiles
            .AsNoTracking()
            .Where(profile => actorIdsToLoad.Contains(profile.UserId))
            .Select(profile => new { profile.UserId, profile.DisplayName })
            .ToDictionaryAsync(item => item.UserId, item => item.DisplayName, cancellationToken);

        var builder = new StringBuilder();
        builder.Append("时间,操作者,账号,动作,对象类型,对象ID,详情\r\n");

        foreach (var entry in entries)
        {
            var account = entry.ActorId is { } actorId
                ? accounts.GetValueOrDefault(actorId)
                : null;
            var displayName = entry.ActorId is { } nameId
                ? displayNames.GetValueOrDefault(nameId) ?? account ?? "已删除账号"
                : "系统";

            builder.Append(Csv(entry.CreatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)))
                .Append(',')
                .Append(Csv(displayName))
                .Append(',')
                .Append(Csv(account))
                .Append(',')
                .Append(Csv(entry.Action))
                .Append(',')
                .Append(Csv(entry.TargetType))
                .Append(',')
                .Append(Csv(entry.TargetId?.ToString(CultureInfo.InvariantCulture)))
                .Append(',')
                .Append(Csv(entry.Detail))
                .Append("\r\n");
        }

        // UTF-8 BOM：Excel 打开中文 CSV 时靠它判断编码。
        var payload = Encoding.UTF8.GetPreamble()
            .Concat(Encoding.UTF8.GetBytes(builder.ToString()))
            .ToArray();

        var fileName = $"audit-log-{DateTime.Now:yyyyMMdd-HHmm}.csv";
        return File(payload, "text/csv; charset=utf-8", fileName);
    }

    /// <summary>按账号或昵称模糊查找操作者；返回 null 表示没有这个筛选条件。</summary>
    private async Task<int[]?> ResolveActorIdsAsync(string? actor, CancellationToken cancellationToken)
    {
        var term = Trimmed(actor);
        if (term is null)
        {
            return null;
        }

        var pattern = $"%{EscapeLike(term)}%";
        var ids = await db.Users
            .AsNoTracking()
            .Where(user =>
                EF.Functions.Like(user.Account, pattern) ||
                db.UserProfiles.Any(profile =>
                    profile.UserId == user.Id && EF.Functions.Like(profile.DisplayName, pattern)))
            .Select(user => user.Id)
            .ToArrayAsync(cancellationToken);

        return ids;
    }

    private IQueryable<AuditLogEntry> BuildQuery(int[]? actorIds, string? operation)
    {
        IQueryable<AuditLogEntry> query = db.AuditLogEntries.AsNoTracking();

        var action = Trimmed(operation);
        if (action is not null)
        {
            query = query.Where(entry => entry.Action == action);
        }

        if (actorIds is not null)
        {
            query = query.Where(entry => entry.ActorId != null && actorIds.Contains(entry.ActorId.Value));
        }

        return query;
    }

    private async Task<List<AuditLogRow>> LoadRowsAsync(
        IQueryable<AuditLogEntry> query,
        int skip,
        int take,
        CancellationToken cancellationToken)
    {
        var entries = await query
            .OrderByDescending(entry => entry.CreatedAt)
            .ThenByDescending(entry => entry.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

        var actorIds = entries
            .Where(entry => entry.ActorId.HasValue)
            .Select(entry => entry.ActorId!.Value)
            .Distinct()
            .ToList();

        var accounts = await db.Users
            .AsNoTracking()
            .Where(user => actorIds.Contains(user.Id))
            .Select(user => new { user.Id, user.Account })
            .ToDictionaryAsync(item => item.Id, item => item.Account, cancellationToken);

        var displayNames = await db.UserProfiles
            .AsNoTracking()
            .Where(profile => actorIds.Contains(profile.UserId))
            .Select(profile => new { profile.UserId, profile.DisplayName })
            .ToDictionaryAsync(item => item.UserId, item => item.DisplayName, cancellationToken);

        var rows = new List<AuditLogRow>(entries.Count);
        foreach (var entry in entries)
        {
            var displayName = "系统";
            string? account = null;

            if (entry.ActorId is { } actorId)
            {
                account = accounts.GetValueOrDefault(actorId);
                displayName = displayNames.GetValueOrDefault(actorId) ?? account ?? "已删除账号";
            }

            rows.Add(new AuditLogRow(
                entry.Id,
                displayName,
                account,
                entry.Action,
                entry.TargetType,
                TargetTypeLabel(entry.TargetType),
                entry.TargetId,
                Summarize(entry.Detail),
                entry.CreatedAt));
        }

        return rows;
    }

    private async Task<(string DisplayName, string? Account)> LoadActorInfoAsync(
        int? actorId,
        CancellationToken cancellationToken)
    {
        if (actorId is not { } id)
        {
            return ("系统", null);
        }

        var account = await db.Users
            .AsNoTracking()
            .Where(user => user.Id == id)
            .Select(user => user.Account)
            .FirstOrDefaultAsync(cancellationToken);

        var displayName = await db.UserProfiles
            .AsNoTracking()
            .Where(profile => profile.UserId == id)
            .Select(profile => profile.DisplayName)
            .FirstOrDefaultAsync(cancellationToken);

        return (displayName ?? account ?? "已删除账号", account);
    }

    private static string? Trimmed(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>把 TargetType 的实体名翻成中文，未知类型原样显示。</summary>
    private static string TargetTypeLabel(string targetType) => targetType switch
    {
        "Dataset" => "数据集",
        "ImportBatch" => "导入批次",
        "AppUser" => "用户",
        "User" => "用户",
        "Experiment" => "实验",
        "ExperimentRecord" => "实验记录",
        "FeedbackEntry" => "反馈",
        _ => targetType
    };

    private static string EscapeLike(string value) =>
        value.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");

    private static string Summarize(string? detail)
    {
        if (string.IsNullOrWhiteSpace(detail))
        {
            return "—";
        }

        var flat = detail.ReplaceLineEndings(" ").Trim();
        return flat.Length <= 40 ? flat : flat[..40] + "…";
    }

    private static string Csv(string? value) =>
        "\"" + (value ?? string.Empty).Replace("\"", "\"\"") + "\"";
}
