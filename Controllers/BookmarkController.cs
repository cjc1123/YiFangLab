using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;
using YiFangLab.Services;

namespace YiFangLab.Controllers;

/// <summary>
/// 实验收藏：个人收藏列表、Ajax 收藏切换、收藏状态查询和取消收藏。
/// 收藏按钮由实验页的 ExperimentActions 组件调用，数据写入 ExperimentBookmarks。
/// </summary>
public class BookmarkController(AppDbContext db) : AccountPageBase(db)
{
    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        var rows = await (from bookmark in Db.ExperimentBookmarks.AsNoTracking()
                          join experiment in Db.Experiments.AsNoTracking()
                              on bookmark.ExperimentId equals experiment.Id
                          where bookmark.UserId == userId
                          orderby bookmark.CreatedAt descending
                          select new
                          {
                              experiment.Id,
                              experiment.Title,
                              experiment.Summary,
                              experiment.Type,
                              bookmark.CreatedAt
                          })
            .ToListAsync(cancellationToken);

        var bookmarks = rows
            .Select(item => new BookmarkCardItem(
                item.Id,
                item.Title,
                item.Summary,
                item.CreatedAt,
                ExperimentLinks.Resolve(Url, item.Type)))
            .ToList();

        return View(bookmarks);
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Toggle(int experimentId, CancellationToken cancellationToken)
    {
        if (experimentId <= 0)
        {
            return BadRequest(new { ok = false, message = "没有找到这个实验。" });
        }

        var experimentExists = await Db.Experiments
            .AsNoTracking()
            .AnyAsync(item => item.Id == experimentId, cancellationToken);

        if (!experimentExists)
        {
            return BadRequest(new { ok = false, message = "没有找到这个实验。" });
        }

        var userId = CurrentUserId;
        var bookmark = await Db.ExperimentBookmarks
            .FirstOrDefaultAsync(
                item => item.ExperimentId == experimentId && item.UserId == userId,
                cancellationToken);

        // 有则删、无则加。
        var bookmarked = bookmark is null;
        if (bookmark is null)
        {
            Db.ExperimentBookmarks.Add(new ExperimentBookmark
            {
                ExperimentId = experimentId,
                UserId = userId,
                CreatedAt = DateTime.UtcNow
            });
        }
        else
        {
            Db.ExperimentBookmarks.Remove(bookmark);
        }

        try
        {
            await Db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (DbConflict.IsConcurrencyOrUnique(exception))
        {
            // 复合主键（实验 + 用户）上并发撞车：另一个请求已经写入或删掉了同一行。
            // 丢掉本次改动，按库里的真实状态回给前端，不让按钮点下去变成 500。
            Db.ChangeTracker.Clear();
            bookmarked = await Db.ExperimentBookmarks
                .AsNoTracking()
                .AnyAsync(
                    item => item.ExperimentId == experimentId && item.UserId == userId,
                    cancellationToken);
        }

        var count = await Db.ExperimentBookmarks
            .AsNoTracking()
            .CountAsync(item => item.UserId == userId, cancellationToken);

        return Json(new { ok = true, bookmarked, count });
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Status(int experimentId, CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        var bookmarked = experimentId > 0 && await Db.ExperimentBookmarks
            .AsNoTracking()
            .AnyAsync(
                item => item.ExperimentId == experimentId && item.UserId == userId,
                cancellationToken);

        return Json(new { ok = true, bookmarked });
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(
        int? experimentId,
        string? experimentUrl,
        string? returnUrl,
        CancellationToken cancellationToken)
    {
        var resolvedId = experimentId is > 0
            ? experimentId
            : await ResolveExperimentIdAsync(experimentUrl, cancellationToken);

        var userId = CurrentUserId;
        var bookmark = resolvedId is int id
            ? await Db.ExperimentBookmarks
                .FirstOrDefaultAsync(
                    item => item.ExperimentId == id && item.UserId == userId,
                    cancellationToken)
            : null;

        if (bookmark is null)
        {
            TempData["BookmarkFlash"] = "这条收藏已经不在了，刷新页面就能看到最新列表。";
        }
        else
        {
            Db.ExperimentBookmarks.Remove(bookmark);
            await Db.SaveChangesAsync(cancellationToken);
            TempData["BookmarkFlash"] = "已取消收藏。";
        }

        if (Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl!);
        }

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// 个人空间的收藏列表只带收藏时的实验地址，这里从地址末段反查实验编号，
    /// 让旧页面上的「取消收藏」表单也能走同一个 Remove。
    /// </summary>
    private async Task<int?> ResolveExperimentIdAsync(string? experimentUrl, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(experimentUrl))
        {
            return null;
        }

        var path = experimentUrl.Split('?', '#')[0].TrimEnd('/');
        var segment = path[(path.LastIndexOf('/') + 1)..].ToLowerInvariant();

        var type = segment switch
        {
            "linearfit" => ExperimentType.LinearFit,
            "traintest" => ExperimentType.TrainTestSplit,
            "decisiontree" => ExperimentType.DecisionTreeSingleFeature,
            "treedepth" => ExperimentType.DecisionTreeTwoFeatures,
            _ => (ExperimentType?)null
        };

        if (type is null)
        {
            return null;
        }

        return await Db.Experiments
            .AsNoTracking()
            .Where(item => item.Type == type.Value)
            .Select(item => (int?)item.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
