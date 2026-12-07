using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;
using YiFangLab.Services;

namespace YiFangLab.Controllers;

/// <summary>
/// 用户管理后台：按账号搜索用户、查看资料与记录/评论量，
/// 停用或启用账号、切换学生/管理员角色；敏感操作写审计日志，且禁止操作当前管理员自己。
/// </summary>
[Authorize(Roles = "Admin")]
public class AdminUserController(AppDbContext db) : Controller
{
    private int? CurrentUserId => int.TryParse(
        User.FindFirstValue(ClaimTypes.NameIdentifier),
        NumberStyles.Integer,
        CultureInfo.InvariantCulture,
        out var id)
        ? id
        : null;

    [HttpGet]
    public async Task<IActionResult> Index(string? q, CancellationToken cancellationToken)
    {
        var term = string.IsNullOrWhiteSpace(q) ? null : q!.Trim();

        var query = db.Users
            .AsNoTracking()
            .Include(item => item.Profile)
            .AsQueryable();

        if (term is not null)
        {
            var keyword = term;
            query = query.Where(item =>
                item.Account.Contains(keyword)
                || (item.Profile != null && item.Profile.DisplayName.Contains(keyword)));
        }

        var users = await query
            .OrderByDescending(item => item.CreatedAt)
            .ThenBy(item => item.Account)
            .ToListAsync(cancellationToken);

        var viewerId = CurrentUserId;
        var rows = users
            .Select(item => new AdminUserRow(
                item.Id,
                item.Account,
                item.Profile?.DisplayName ?? item.Account,
                item.Role,
                item.Status,
                item.CreatedAt,
                item.Id == viewerId))
            .ToList();

        return View(new AdminUserIndexViewModel(term, rows));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var user = await db.Users
            .AsNoTracking()
            .Include(item => item.Profile)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

        if (user is null)
        {
            return NotFound();
        }

        var model = new AdminUserDetailsViewModel
        {
            Id = user.Id,
            Account = user.Account,
            DisplayName = user.Profile?.DisplayName ?? user.Account,
            Role = user.Role,
            Status = user.Status,
            CreatedAt = user.CreatedAt,
            College = user.Profile?.College,
            Major = user.Profile?.Major,
            Grade = user.Profile?.Grade,
            Bio = user.Profile?.Bio,
            RecordCount = await db.ExperimentRecords.AsNoTracking()
                .CountAsync(item => item.UserId == id, cancellationToken),
            CommentCount = await db.ExperimentComments.AsNoTracking()
                .CountAsync(item => item.AuthorId == id, cancellationToken),
            NoteCount = await db.ExperimentNotes.AsNoTracking()
                .CountAsync(item => item.AuthorId == id, cancellationToken),
            BookmarkCount = await db.ExperimentBookmarks.AsNoTracking()
                .CountAsync(item => item.UserId == id, cancellationToken),
            IsSelf = user.Id == CurrentUserId
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(int id, CancellationToken cancellationToken)
    {
        var user = await db.Users.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (user is null)
        {
            return NotFound();
        }

        if (user.Id == CurrentUserId)
        {
            TempData["AdminUserError"] = "不能停用当前登录的管理员自己。";
            return RedirectToAction(nameof(Details), new { id });
        }

        var previousStatus = user.Status;
        user.Status = previousStatus == AccountStatus.Active
            ? AccountStatus.Disabled
            : AccountStatus.Active;

        var action = user.Status == AccountStatus.Disabled ? "停用用户" : "启用用户";
        await AuditLogService.WriteAsync(
            db,
            CurrentUserId,
            action,
            "AppUser",
            user.Id,
            $"账号 {user.Account} 的状态由{StatusLabel(previousStatus)}改为{StatusLabel(user.Status)}。",
            cancellationToken);

        TempData["AdminUserFlash"] = $"{action}成功：{user.Account} 现在是{StatusLabel(user.Status)}。";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetRole(int id, string? role, CancellationToken cancellationToken)
    {
        var user = await db.Users.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (user is null)
        {
            return NotFound();
        }

        if (user.Id == CurrentUserId)
        {
            TempData["AdminUserError"] = "不能修改当前登录的管理员自己的角色。";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (!Enum.TryParse<UserRole>(role, ignoreCase: false, out var parsedRole)
            || !Enum.IsDefined(parsedRole))
        {
            TempData["AdminUserError"] = "请选择有效的角色。";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (user.Role == parsedRole)
        {
            TempData["AdminUserFlash"] = "角色没有变化。";
            return RedirectToAction(nameof(Details), new { id });
        }

        var previousRole = user.Role;
        user.Role = parsedRole;

        await AuditLogService.WriteAsync(
            db,
            CurrentUserId,
            "修改用户角色",
            "AppUser",
            user.Id,
            $"账号 {user.Account} 的角色由{RoleLabel(previousRole)}改为{RoleLabel(parsedRole)}。",
            cancellationToken);

        TempData["AdminUserFlash"] = $"角色已更新：{user.Account} 现在是{RoleLabel(parsedRole)}。";
        return RedirectToAction(nameof(Details), new { id });
    }

    private static string RoleLabel(UserRole role) => role == UserRole.Admin ? "管理员" : "学生";

    private static string StatusLabel(AccountStatus status) => status == AccountStatus.Active ? "正常" : "已停用";
}
