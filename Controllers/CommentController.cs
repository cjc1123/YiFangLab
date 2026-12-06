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
/// 评论管理：我的评论、编辑、软删除和 Ajax 回复。
/// 列表与发帖由 DiscussionController 负责，这里只处理单条评论的生命周期。
/// </summary>
public class CommentController(AppDbContext db) : Controller
{
    private int ViewerId => int.Parse(
        User.FindFirstValue(ClaimTypes.NameIdentifier)!,
        CultureInfo.InvariantCulture);

    private bool IsAdmin => User.IsInRole(nameof(UserRole.Admin));

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Mine(int? experimentId, CancellationToken cancellationToken)
    {
        var userId = ViewerId;

        var experiments = await db.Experiments
            .AsNoTracking()
            .Where(item => item.Status == PublishStatus.Published)
            .OrderBy(item => item.SortOrder)
            .Select(item => new CommentExperimentFilter(item.Id, item.Title))
            .ToListAsync(cancellationToken);

        var query = CommentViewBuilder.Project(
            db,
            db.ExperimentComments
                .AsNoTracking()
                .Where(item => item.AuthorId == userId && item.Status == ContentStatus.Visible));

        if (experimentId is not null)
        {
            query = query.Where(item => item.ExperimentId == experimentId.Value);
        }

        var rows = await query
            .OrderByDescending(item => item.CreatedAt)
            .ThenByDescending(item => item.Id)
            .ToListAsync(cancellationToken);

        var comments = rows
            .Select(row => CommentViewBuilder.ToView(
                row,
                Url,
                userId,
                IsAdmin,
                allowReply: false,
                showExperimentLink: true))
            .ToList();

        return View(new CommentMineViewModel(experiments, comments, experimentId));
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var userId = ViewerId;

        var row = await CommentViewBuilder
            .Project(
                db,
                db.ExperimentComments
                    .AsNoTracking()
                    .Where(item => item.Id == id && item.Status == ContentStatus.Visible))
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return NotFound();
        }

        if (row.AuthorId != userId)
        {
            return Forbid();
        }

        return View(new CommentEditViewModel
        {
            Id = row.Id,
            ExperimentTitle = row.ExperimentTitle,
            ExperimentUrl = ThreadUrl(row.ExperimentId),
            CreatedAt = row.CreatedAt,
            EditedAt = row.EditedAt,
            Body = row.Body
        });
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind(Prefix = "")] CommentComposeInput input, CancellationToken cancellationToken)
    {
        var userId = ViewerId;

        var comment = await db.ExperimentComments
            .FirstOrDefaultAsync(
                item => item.Id == id && item.Status == ContentStatus.Visible,
                cancellationToken);

        if (comment is null)
        {
            return NotFound();
        }

        if (comment.AuthorId != userId)
        {
            return Forbid();
        }

        if (!ModelState.IsValid)
        {
            return View(await LoadEditModelAsync(comment, input.Body, cancellationToken));
        }

        comment.Body = input.Body.Trim();
        comment.EditedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        TempData["CommentFlash"] = "评论已更新。";
        return Redirect($"{ThreadUrl(comment.ExperimentId)}#comment-{comment.Id}");
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, string? returnUrl, CancellationToken cancellationToken)
    {
        var userId = ViewerId;
        var isAdmin = IsAdmin;

        var comment = await db.ExperimentComments
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

        if (comment is null || comment.Status == ContentStatus.Hidden)
        {
            return NotFound();
        }

        if (!isAdmin && comment.AuthorId != userId)
        {
            return Forbid();
        }

        // 软删除：保留行，讨论串不再显示；管理员隐藏他人评论时补一条审计。
        comment.Status = ContentStatus.Hidden;

        if (isAdmin && comment.AuthorId != userId)
        {
            await AuditLogService.WriteAsync(
                db,
                userId,
                "隐藏评论",
                nameof(ExperimentComment),
                comment.Id,
                $"管理员隐藏了用户 {comment.AuthorId} 的评论。",
                cancellationToken);
        }
        else
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        TempData["CommentFlash"] = "评论已删除。";

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }

        return RedirectToAction(nameof(Mine));
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reply(int parentId, string? body, CancellationToken cancellationToken)
    {
        var text = body?.Trim() ?? string.Empty;

        if (text.Length == 0)
        {
            return BadRequest(new { ok = false, message = "回复内容不能为空。" });
        }

        if (text.Length > 2000)
        {
            return BadRequest(new { ok = false, message = "回复最多 2000 字。" });
        }

        var parent = await db.ExperimentComments
            .AsNoTracking()
            .Where(item => item.Id == parentId && item.Status == ContentStatus.Visible)
            .Select(item => new { item.Id, item.ExperimentId, item.ParentId })
            .FirstOrDefaultAsync(cancellationToken);

        if (parent is null)
        {
            return BadRequest(new { ok = false, message = "这条评论已被删除，无法回复。" });
        }

        // 回复只嵌一层：对回复再回复时，ParentId 指回顶层评论。
        var topLevelId = parent.ParentId ?? parent.Id;
        if (parent.ParentId is not null)
        {
            var topLevelVisible = await db.ExperimentComments
                .AsNoTracking()
                .AnyAsync(
                    item => item.Id == topLevelId && item.Status == ContentStatus.Visible,
                    cancellationToken);

            if (!topLevelVisible)
            {
                return BadRequest(new { ok = false, message = "这条讨论已被删除，无法回复。" });
            }
        }

        var userId = ViewerId;
        var profile = await db.UserProfiles
            .AsNoTracking()
            .Where(item => item.UserId == userId)
            .Select(item => new { item.DisplayName, item.AvatarUpdatedAt })
            .FirstOrDefaultAsync(cancellationToken);

        var displayName = profile?.DisplayName ?? User.Identity?.Name ?? "用户";
        var hasAvatar = profile?.AvatarUpdatedAt is not null;

        var reply = new ExperimentComment
        {
            ExperimentId = parent.ExperimentId,
            AuthorId = userId,
            ParentId = topLevelId,
            Body = text,
            Status = ContentStatus.Visible,
            CreatedAt = DateTime.UtcNow
        };

        db.ExperimentComments.Add(reply);
        await db.SaveChangesAsync(cancellationToken);

        return Json(new
        {
            ok = true,
            id = reply.Id,
            body = reply.Body,
            author = displayName,
            createdAt = reply.CreatedAt,
            createdAtText = reply.CreatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            avatarUrl = CommentViewBuilder.AvatarUrl(Url, userId, hasAvatar),
            parentId = topLevelId,
            editUrl = Url.Action(nameof(Edit), new { id = reply.Id }),
            deleteUrl = Url.Action(nameof(Delete), new { id = reply.Id })
        });
    }

    private string ThreadUrl(int experimentId) =>
        Url.Action("Experiment", "Discussion", new { id = experimentId })
        ?? $"/Discussion/Experiment/{experimentId}";

    private async Task<CommentEditViewModel> LoadEditModelAsync(
        ExperimentComment comment,
        string body,
        CancellationToken cancellationToken)
    {
        var title = await db.Experiments
            .AsNoTracking()
            .Where(item => item.Id == comment.ExperimentId)
            .Select(item => item.Title)
            .FirstOrDefaultAsync(cancellationToken);

        return new CommentEditViewModel
        {
            Id = comment.Id,
            ExperimentTitle = title ?? "实验讨论",
            ExperimentUrl = ThreadUrl(comment.ExperimentId),
            CreatedAt = comment.CreatedAt,
            EditedAt = comment.EditedAt,
            Body = body
        };
    }
}
