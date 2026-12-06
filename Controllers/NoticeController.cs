using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;
using YiFangLab.Services;

namespace YiFangLab.Controllers;

/// <summary>
/// 站内公告：静态公告列表、详情与首页用的最新三条。
/// 公告正文来自 Models/NoticeCatalog.cs；「最近实验更新」从数据库读取。
/// </summary>
public class NoticeController(AppDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? category, CancellationToken cancellationToken)
    {
        var categories = NoticeCatalog.All
            .Select(item => item.Category)
            .Distinct()
            .ToList();

        if (!string.IsNullOrWhiteSpace(category) && !categories.Contains(category))
        {
            category = null;
        }

        var notices = NoticeCatalog.All
            .Where(item => category is null || item.Category == category)
            .OrderByDescending(item => item.IsPinned)
            .ThenByDescending(item => item.PublishedAt)
            .ToList();

        var updates = await LoadExperimentUpdatesAsync(cancellationToken);

        return View(new NoticeIndexViewModel(notices, categories, category, updates));
    }

    [HttpGet]
    public IActionResult Details(int id)
    {
        var notice = NoticeCatalog.Find(id);
        if (notice is null)
        {
            return NotFound();
        }

        var others = NoticeCatalog.All
            .Where(item => item.Id != id)
            .OrderByDescending(item => item.PublishedAt)
            .Take(3)
            .ToList();

        return View(new NoticeDetailsViewModel(notice, others));
    }

    [HttpGet]
    public IActionResult Latest() => PartialView("_Latest", NoticeCatalog.Recent(3));

    private async Task<IReadOnlyList<NoticeExperimentUpdate>> LoadExperimentUpdatesAsync(
        CancellationToken cancellationToken)
    {
        var experiments = await db.Experiments
            .AsNoTracking()
            .Where(item => item.Status == PublishStatus.Published)
            .OrderBy(item => item.SortOrder)
            .Select(item => new { item.Id, item.Title, item.Type, item.CreatedAt })
            .ToListAsync(cancellationToken);

        var recordLatest = await db.ExperimentRecords
            .AsNoTracking()
            .GroupBy(item => item.ExperimentId)
            .Select(group => new
            {
                ExperimentId = group.Key,
                Latest = group.Max(item => item.CreatedAt)
            })
            .ToDictionaryAsync(item => item.ExperimentId, item => item.Latest, cancellationToken);

        var noteLatest = await db.ExperimentNotes
            .AsNoTracking()
            .Where(item => item.Status == ContentStatus.Visible &&
                           item.Visibility == NoteVisibility.Public)
            .GroupBy(item => item.ExperimentId)
            .Select(group => new
            {
                ExperimentId = group.Key,
                Latest = group.Max(item => item.UpdatedAt)
            })
            .ToDictionaryAsync(item => item.ExperimentId, item => item.Latest, cancellationToken);

        var commentLatest = await db.ExperimentComments
            .AsNoTracking()
            .Where(item => item.Status == ContentStatus.Visible)
            .GroupBy(item => item.ExperimentId)
            .Select(group => new
            {
                ExperimentId = group.Key,
                Latest = group.Max(item => item.CreatedAt)
            })
            .ToDictionaryAsync(item => item.ExperimentId, item => item.Latest, cancellationToken);

        var updates = experiments
            .Select(experiment =>
            {
                var updated = experiment.CreatedAt;
                if (recordLatest.TryGetValue(experiment.Id, out var recordAt) && recordAt > updated)
                {
                    updated = recordAt;
                }

                if (noteLatest.TryGetValue(experiment.Id, out var noteAt) && noteAt > updated)
                {
                    updated = noteAt;
                }

                if (commentLatest.TryGetValue(experiment.Id, out var commentAt) && commentAt > updated)
                {
                    updated = commentAt;
                }

                return new NoticeExperimentUpdate(
                    experiment.Id,
                    experiment.Title,
                    RecordTypeLabels.For(experiment.Type),
                    ExperimentLinks.Resolve(Url, experiment.Type),
                    ToLocal(updated));
            })
            .OrderByDescending(item => item.UpdatedAt)
            .ToList();

        return updates;
    }

    private static DateTime ToLocal(DateTime value) => value.Kind switch
    {
        DateTimeKind.Local => value,
        DateTimeKind.Utc => value.ToLocalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc).ToLocalTime()
    };
}
