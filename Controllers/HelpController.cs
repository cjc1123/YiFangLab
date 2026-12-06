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
/// 帮助中心：静态问答与阅读页来自 HelpCatalog，已发布实验数、相关实验链接和
/// 学习自查清单的统计数字都从数据库读取。
/// </summary>
public class HelpController(AppDbContext db) : Controller
{
    private int? CurrentUserId => int.TryParse(
        User.FindFirstValue(ClaimTypes.NameIdentifier),
        NumberStyles.Integer,
        CultureInfo.InvariantCulture,
        out var id)
        ? id
        : null;

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var publishedCount = await CountPublishedExperimentsAsync(cancellationToken);

        return View(new HelpIndexViewModel(publishedCount, HelpCatalog.Topics, HelpCatalog.Faqs));
    }

    [HttpGet("~/Help/Topic/{slug}")]
    public async Task<IActionResult> Topic(string slug, CancellationToken cancellationToken)
    {
        var topic = HelpCatalog.FindTopic(slug);
        if (topic is null)
        {
            return NotFound();
        }

        var types = topic.RelatedTypes.ToArray();
        var related = await db.Experiments.AsNoTracking()
            .Where(item => item.Status == PublishStatus.Published && types.Contains(item.Type))
            .OrderBy(item => item.SortOrder)
            .Select(item => new { item.Title, item.Type })
            .ToListAsync(cancellationToken);

        var experiments = related
            .Select(item => new HelpExperimentLink(item.Title, ExperimentLinks.Resolve(Url, item.Type)))
            .ToList();

        var publishedCount = await CountPublishedExperimentsAsync(cancellationToken);

        return View(new HelpTopicViewModel(topic, experiments, publishedCount));
    }

    /// <summary>学习自查：按当前用户的记录、笔记、收藏和讨论数给出完成度。</summary>
    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Check(CancellationToken cancellationToken)
    {
        var userId = CurrentUserId!.Value;

        var publishedExperiments = await db.Experiments.AsNoTracking()
            .Where(item => item.Status == PublishStatus.Published)
            .Select(item => new { item.Id, item.Type })
            .ToListAsync(cancellationToken);

        var completedTypes = await (from record in db.ExperimentRecords.AsNoTracking()
                                    join experiment in db.Experiments.AsNoTracking()
                                        on record.ExperimentId equals experiment.Id
                                    where record.UserId == userId
                                        && record.Status == RecordStatus.Completed
                                        && experiment.Status == PublishStatus.Published
                                    select experiment.Type)
            .Distinct()
            .ToListAsync(cancellationToken);

        var recordCount = await db.ExperimentRecords.AsNoTracking()
            .CountAsync(
                item => item.UserId == userId && item.Status == RecordStatus.Completed,
                cancellationToken);

        var noteCount = await db.ExperimentNotes.AsNoTracking()
            .CountAsync(
                item => item.AuthorId == userId && item.Status == ContentStatus.Visible,
                cancellationToken);

        var bookmarkCount = await db.ExperimentBookmarks.AsNoTracking()
            .CountAsync(item => item.UserId == userId, cancellationToken);

        var commentCount = await db.ExperimentComments.AsNoTracking()
            .CountAsync(
                item => item.AuthorId == userId && item.Status == ContentStatus.Visible,
                cancellationToken);

        var items = new List<HelpCheckItem>
        {
            new(
                "records",
                "保存过实验记录",
                "在实验页拖动参数后点保存，记录会出现在「我的记录」。",
                recordCount > 0,
                Url.Action("Index", "Record") ?? "/Record"),
            new(
                "all-experiments",
                "四个实验都体验过",
                $"已体验 {completedTypes.Count} / {publishedExperiments.Count} 个已发布实验。",
                publishedExperiments.Count > 0 && completedTypes.Count >= publishedExperiments.Count,
                Url.Action("Index", "Lab") ?? "/Lab"),
            new(
                "notes",
                "写过一篇学习笔记",
                "公开笔记会出现在笔记列表，也能被搜索到。",
                noteCount > 0,
                Url.Action("Create", "Note") ?? "/Note/Create"),
            new(
                "bookmarks",
                "收藏过实验",
                "收藏后可以在个人空间快速回到实验。",
                bookmarkCount > 0,
                Url.Action("Index", "Bookmark") ?? "/Bookmark"),
            new(
                "discussion",
                "参与过一次讨论",
                "只讨论实验方法，不讨论诊疗。",
                commentCount > 0,
                Url.Action("Index", "Discussion") ?? "/Discussion")
        };

        var completed = items.Count(item => item.Done);
        var percent = (int)Math.Round(completed * 100d / items.Count, MidpointRounding.AwayFromZero);

        return View(new HelpCheckViewModel(
            percent,
            completed,
            items,
            recordCount,
            noteCount,
            bookmarkCount,
            commentCount,
            completedTypes.Count,
            publishedExperiments.Count));
    }

    private Task<int> CountPublishedExperimentsAsync(CancellationToken cancellationToken) =>
        db.Experiments.AsNoTracking()
            .CountAsync(item => item.Status == PublishStatus.Published, cancellationToken);
}
