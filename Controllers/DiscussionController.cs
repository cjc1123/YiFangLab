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
/// 实验讨论区：列表、单实验楼层、发帖和全站最新讨论。
/// 编辑、删除、Ajax 回复放在 CommentController，按模块分工。
/// </summary>
public class DiscussionController(AppDbContext db) : Controller
{
    private int? ViewerId => int.TryParse(
        User.FindFirstValue(ClaimTypes.NameIdentifier),
        NumberStyles.Integer,
        CultureInfo.InvariantCulture,
        out var id)
        ? id
        : null;

    private bool IsAdmin => User.IsInRole(nameof(UserRole.Admin));

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var experiments = await db.Experiments
            .AsNoTracking()
            .Where(item => item.Status == PublishStatus.Published)
            .OrderBy(item => item.SortOrder)
            .Take(4)
            .Select(item => new { item.Id, item.Title, item.Summary, item.Type })
            .ToListAsync(cancellationToken);

        var counts = await db.ExperimentComments
            .AsNoTracking()
            .Where(item => item.Status == ContentStatus.Visible)
            .GroupBy(item => item.ExperimentId)
            .Select(group => new { ExperimentId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.ExperimentId, item => item.Count, cancellationToken);

        var cards = experiments
            .Select(item => new DiscussionExperimentCard(
                item.Id,
                item.Title,
                item.Summary ?? "就这个实验的方法和数据观察聊一聊。",
                ExperimentLinks.Resolve(Url, item.Type),
                counts.GetValueOrDefault(item.Id)))
            .ToList();

        var latestRows = await CommentViewBuilder
            .Project(db, db.ExperimentComments.AsNoTracking().Where(item => item.Status == ContentStatus.Visible))
            .OrderByDescending(item => item.CreatedAt)
            .ThenByDescending(item => item.Id)
            .Take(6)
            .ToListAsync(cancellationToken);

        var latest = latestRows
            .Select(row => CommentViewBuilder.ToView(
                row,
                Url,
                ViewerId,
                IsAdmin,
                allowReply: false,
                showExperimentLink: true))
            .ToList();

        return View(new DiscussionIndexViewModel(cards, latest));
    }

    [HttpGet]
    public async Task<IActionResult> Experiment(int id, CancellationToken cancellationToken)
    {
        var model = await LoadExperimentPageAsync(id, new CommentComposeInput(), cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Post(int id, [Bind(Prefix = "")] CommentComposeInput compose, CancellationToken cancellationToken)
    {
        var experimentExists = await db.Experiments
            .AsNoTracking()
            .AnyAsync(item => item.Id == id, cancellationToken);

        if (!experimentExists)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            var invalidModel = await LoadExperimentPageAsync(id, compose, cancellationToken);
            return invalidModel is null ? NotFound() : View(nameof(Experiment), invalidModel);
        }

        var comment = new ExperimentComment
        {
            ExperimentId = id,
            AuthorId = ViewerId!.Value,
            ParentId = null,
            Body = compose.Body.Trim(),
            Status = ContentStatus.Visible,
            CreatedAt = DateTime.UtcNow
        };

        db.ExperimentComments.Add(comment);
        await db.SaveChangesAsync(cancellationToken);

        TempData["DiscussionFlash"] = "评论已发表。";
        var threadUrl = Url.Action(nameof(Experiment), new { id }) ?? $"/Discussion/Experiment/{id}";
        return Redirect($"{threadUrl}#comment-{comment.Id}");
    }

    [HttpGet]
    public async Task<IActionResult> Recent(CancellationToken cancellationToken)
    {
        var rows = await CommentViewBuilder
            .Project(db, db.ExperimentComments.AsNoTracking().Where(item => item.Status == ContentStatus.Visible))
            .OrderByDescending(item => item.CreatedAt)
            .ThenByDescending(item => item.Id)
            .Take(30)
            .ToListAsync(cancellationToken);

        var comments = rows
            .Select(row => CommentViewBuilder.ToView(
                row,
                Url,
                ViewerId,
                IsAdmin,
                allowReply: false,
                showExperimentLink: true))
            .ToList();

        return View(new DiscussionRecentViewModel(comments));
    }

    private async Task<DiscussionExperimentViewModel?> LoadExperimentPageAsync(
        int id,
        CommentComposeInput compose,
        CancellationToken cancellationToken)
    {
        var experiment = await db.Experiments
            .AsNoTracking()
            .Where(item => item.Id == id)
            .Select(item => new { item.Id, item.Title, item.Summary, item.Type })
            .FirstOrDefaultAsync(cancellationToken);

        if (experiment is null)
        {
            return null;
        }

        var rows = await CommentViewBuilder
            .Project(
                db,
                db.ExperimentComments
                    .AsNoTracking()
                    .Where(item => item.ExperimentId == id && item.Status == ContentStatus.Visible))
            .OrderBy(item => item.CreatedAt)
            .ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);

        var thread = CommentViewBuilder.BuildThread(
            rows,
            Url,
            ViewerId,
            IsAdmin,
            allowReply: ViewerId is not null,
            showExperimentLink: false);

        return new DiscussionExperimentViewModel(
            new DiscussionExperimentCard(
                experiment.Id,
                experiment.Title,
                experiment.Summary ?? "就这个实验的方法和数据观察聊一聊。",
                ExperimentLinks.Resolve(Url, experiment.Type),
                rows.Count),
            thread,
            rows.Count,
            ViewerId is not null,
            compose.Body);
    }
}
