using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;
using YiFangLab.Services;

namespace YiFangLab.Controllers;

/// <summary>
/// 站点洞察：总量、逐实验完成情况、平均用时、近 7 天趋势，以及数据集被实验引用的情况。
/// 数字全部由服务端聚合，不接受前端传入。
/// </summary>
public class InsightsController(AppDbContext db) : Controller
{
    private static readonly int[] AllowedRanges = [7, 30, 90];

    [HttpGet]
    public async Task<IActionResult> Index(int? days, CancellationToken cancellationToken)
    {
        var rangeDays = NormalizeDays(days);
        var since = DateTime.UtcNow.AddDays(-rangeDays);

        var userCount = await db.Users.AsNoTracking().CountAsync(cancellationToken);

        var experimentRows = await db.Experiments
            .AsNoTracking()
            .OrderBy(item => item.SortOrder)
            .Select(item => new { item.Id, item.Title, item.Type, item.Status, item.SortOrder })
            .ToListAsync(cancellationToken);
        var experiments = experimentRows
            .Select(item => new ExperimentBrief(
                item.Id, item.SortOrder, item.Title, item.Type, item.Status))
            .ToList();

        var rawRecords = await db.ExperimentRecords
            .AsNoTracking()
            .Where(item => item.Status == RecordStatus.Completed && item.CreatedAt >= since)
            .Select(item => new
            {
                item.ExperimentId,
                item.UserId,
                item.DurationSeconds,
                item.CreatedAt
            })
            .ToListAsync(cancellationToken);
        var records = rawRecords
            .Select(item => new RecordActivity(
                item.ExperimentId, item.UserId, item.DurationSeconds, item.CreatedAt))
            .ToList();

        var noteCounts = await db.ExperimentNotes
            .AsNoTracking()
            .Where(item => item.Status == ContentStatus.Visible &&
                           item.Visibility == NoteVisibility.Public &&
                           item.CreatedAt >= since)
            .GroupBy(item => item.ExperimentId)
            .Select(group => new { ExperimentId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.ExperimentId, item => item.Count, cancellationToken);

        var commentCounts = await db.ExperimentComments
            .AsNoTracking()
            .Where(item => item.Status == ContentStatus.Visible && item.CreatedAt >= since)
            .GroupBy(item => item.ExperimentId)
            .Select(group => new { ExperimentId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.ExperimentId, item => item.Count, cancellationToken);

        var rows = BuildExperimentRows(experiments, records, noteCounts, commentCounts);

        return View(new InsightsIndexViewModel(
            rangeDays,
            userCount,
            experiments.Count(item => item.Status == PublishStatus.Published),
            records.Count,
            records.Select(item => item.UserId).Distinct().Count(),
            noteCounts.Values.Sum(),
            commentCounts.Values.Sum(),
            SummarizeDurations(records.Select(item => item.DurationSeconds)).Text,
            BuildTrend(records.Select(item => item.CreatedAt)),
            rows.OrderByDescending(item => item.Records).ThenBy(item => item.SortOrder).ToList()));
    }

    [HttpGet]
    public async Task<IActionResult> Experiments(string? sort, string? dir, CancellationToken cancellationToken)
    {
        var key = NormalizeExperimentSort(sort);
        var ascending = ResolveAscending(dir, key, defaultAscendingKey: "order");

        var experimentRows = await db.Experiments
            .AsNoTracking()
            .OrderBy(item => item.SortOrder)
            .Select(item => new { item.Id, item.Title, item.Type, item.Status, item.SortOrder })
            .ToListAsync(cancellationToken);
        var experiments = experimentRows
            .Select(item => new ExperimentBrief(
                item.Id, item.SortOrder, item.Title, item.Type, item.Status))
            .ToList();

        var rawRecords = await db.ExperimentRecords
            .AsNoTracking()
            .Where(item => item.Status == RecordStatus.Completed)
            .Select(item => new
            {
                item.ExperimentId,
                item.UserId,
                item.DurationSeconds,
                item.CreatedAt
            })
            .ToListAsync(cancellationToken);
        var records = rawRecords
            .Select(item => new RecordActivity(
                item.ExperimentId, item.UserId, item.DurationSeconds, item.CreatedAt))
            .ToList();

        var noteCounts = await db.ExperimentNotes
            .AsNoTracking()
            .Where(item => item.Status == ContentStatus.Visible &&
                           item.Visibility == NoteVisibility.Public)
            .GroupBy(item => item.ExperimentId)
            .Select(group => new { ExperimentId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.ExperimentId, item => item.Count, cancellationToken);

        var commentCounts = await db.ExperimentComments
            .AsNoTracking()
            .Where(item => item.Status == ContentStatus.Visible)
            .GroupBy(item => item.ExperimentId)
            .Select(group => new { ExperimentId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.ExperimentId, item => item.Count, cancellationToken);

        var rows = BuildExperimentRows(experiments, records, noteCounts, commentCounts);
        var ordered = SortExperimentRows(rows, key, ascending);

        return View(new InsightsExperimentsViewModel(key, ascending, ordered));
    }

    [HttpGet]
    public async Task<IActionResult> Datasets(string? sort, string? dir, CancellationToken cancellationToken)
    {
        var key = NormalizeDatasetSort(sort);
        var ascending = ResolveAscending(dir, key, defaultAscendingKey: "name");

        var datasetRows = await db.Datasets
            .AsNoTracking()
            .OrderBy(item => item.Name)
            .Select(item => new
            {
                item.Id,
                item.Name,
                item.Version,
                item.Category,
                item.Status,
                item.RecordCount
            })
            .ToListAsync(cancellationToken);

        var experimentRows = await db.Experiments
            .AsNoTracking()
            .OrderBy(item => item.SortOrder)
            .Select(item => new { item.Id, item.Title, item.DatasetId })
            .ToListAsync(cancellationToken);

        var recordCounts = await db.ExperimentRecords
            .AsNoTracking()
            .Where(item => item.Status == RecordStatus.Completed)
            .GroupBy(item => item.ExperimentId)
            .Select(group => new { ExperimentId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.ExperimentId, item => item.Count, cancellationToken);

        var sourceCounts = await db.DataSources
            .AsNoTracking()
            .GroupBy(item => item.DatasetId)
            .Select(group => new { DatasetId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.DatasetId, item => item.Count, cancellationToken);

        var rows = datasetRows
            .Select(dataset =>
            {
                var linked = experimentRows
                    .Where(item => item.DatasetId == dataset.Id)
                    .ToList();

                return new InsightDatasetRow(
                    dataset.Id,
                    dataset.Name,
                    dataset.Version,
                    dataset.Category == DatasetCategory.RealData ? "真实数据" : "教学数据",
                    dataset.Status == PublishStatus.Published ? "已发布" : "草稿",
                    dataset.RecordCount,
                    linked.Count,
                    linked.Count == 0 ? "—" : string.Join("、", linked.Select(item => item.Title)),
                    linked.Sum(item => recordCounts.GetValueOrDefault(item.Id)),
                    sourceCounts.GetValueOrDefault(dataset.Id));
            })
            .ToList();

        var ordered = SortDatasetRows(rows, key, ascending);
        return View(new InsightsDatasetsViewModel(key, ascending, ordered));
    }

    private IReadOnlyList<InsightExperimentRow> BuildExperimentRows(
        IReadOnlyList<ExperimentBrief> experiments,
        IReadOnlyList<RecordActivity> records,
        IReadOnlyDictionary<int, int> noteCounts,
        IReadOnlyDictionary<int, int> commentCounts)
    {
        return experiments
            .Select(experiment =>
            {
                var own = records.Where(item => item.ExperimentId == experiment.Id).ToList();
                var duration = SummarizeDurations(own.Select(item => item.DurationSeconds));

                return new InsightExperimentRow(
                    experiment.Id,
                    experiment.SortOrder,
                    experiment.Title,
                    RecordTypeLabels.For(experiment.Type),
                    experiment.Status == PublishStatus.Published ? "已发布" : "草稿",
                    ExperimentLinks.Resolve(Url, experiment.Type),
                    own.Count,
                    own.Select(item => item.UserId).Distinct().Count(),
                    duration.AverageSeconds,
                    duration.Text,
                    noteCounts.GetValueOrDefault(experiment.Id),
                    commentCounts.GetValueOrDefault(experiment.Id));
            })
            .ToList();
    }

    private static IReadOnlyList<InsightExperimentRow> SortExperimentRows(
        IReadOnlyList<InsightExperimentRow> rows,
        string key,
        bool ascending)
    {
        IOrderedEnumerable<InsightExperimentRow> ordered;

        switch (key)
        {
            case "title":
                ordered = ascending
                    ? rows.OrderBy(item => item.Title)
                    : rows.OrderByDescending(item => item.Title);
                break;
            case "records":
                ordered = ascending
                    ? rows.OrderBy(item => item.Records)
                    : rows.OrderByDescending(item => item.Records);
                break;
            case "participants":
                ordered = ascending
                    ? rows.OrderBy(item => item.Participants)
                    : rows.OrderByDescending(item => item.Participants);
                break;
            case "average":
                ordered = ascending
                    ? rows.OrderBy(item => item.AverageSeconds)
                    : rows.OrderByDescending(item => item.AverageSeconds);
                break;
            case "notes":
                ordered = ascending
                    ? rows.OrderBy(item => item.Notes)
                    : rows.OrderByDescending(item => item.Notes);
                break;
            case "comments":
                ordered = ascending
                    ? rows.OrderBy(item => item.Comments)
                    : rows.OrderByDescending(item => item.Comments);
                break;
            default:
                ordered = ascending
                    ? rows.OrderBy(item => item.SortOrder)
                    : rows.OrderByDescending(item => item.SortOrder);
                break;
        }

        return ordered.ToList();
    }

    private static IReadOnlyList<InsightDatasetRow> SortDatasetRows(
        IReadOnlyList<InsightDatasetRow> rows,
        string key,
        bool ascending)
    {
        IOrderedEnumerable<InsightDatasetRow> ordered;

        switch (key)
        {
            case "samples":
                ordered = ascending
                    ? rows.OrderBy(item => item.SampleCount)
                    : rows.OrderByDescending(item => item.SampleCount);
                break;
            case "experiments":
                ordered = ascending
                    ? rows.OrderBy(item => item.ExperimentCount)
                    : rows.OrderByDescending(item => item.ExperimentCount);
                break;
            case "records":
                ordered = ascending
                    ? rows.OrderBy(item => item.RecordCount)
                    : rows.OrderByDescending(item => item.RecordCount);
                break;
            default:
                ordered = ascending
                    ? rows.OrderBy(item => item.Name)
                    : rows.OrderByDescending(item => item.Name);
                break;
        }

        return ordered.ToList();
    }

    private static IReadOnlyList<InsightTrendDay> BuildTrend(IEnumerable<DateTime> stamps)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var days = Enumerable.Range(0, 7)
            .Select(offset => today.AddDays(-6 + offset))
            .ToList();

        var counts = days.ToDictionary(day => day, _ => 0);
        foreach (var stamp in stamps)
        {
            var day = DateOnly.FromDateTime(ToLocal(stamp));
            if (counts.ContainsKey(day))
            {
                counts[day]++;
            }
        }

        var max = counts.Values.DefaultIfEmpty(0).Max();
        return days
            .Select(day => new InsightTrendDay(
                day,
                counts[day],
                max == 0 ? 0 : (int)Math.Round(counts[day] * 100.0 / max)))
            .ToList();
    }

    private static (double AverageSeconds, string Text) SummarizeDurations(IEnumerable<int> durations)
    {
        var values = durations.Where(item => item > 0).ToList();
        if (values.Count == 0)
        {
            return (0, "—");
        }

        var average = values.Average();
        return (average, FormattableString.Invariant($"{average / 60.0:0.0} 分钟"));
    }

    private static int NormalizeDays(int? days) =>
        days is int value && AllowedRanges.Contains(value) ? value : 30;

    private static string NormalizeExperimentSort(string? sort) =>
        sort?.Trim().ToLowerInvariant() switch
        {
            "title" => "title",
            "records" => "records",
            "participants" => "participants",
            "average" => "average",
            "notes" => "notes",
            "comments" => "comments",
            _ => "order"
        };

    private static string NormalizeDatasetSort(string? sort) =>
        sort?.Trim().ToLowerInvariant() switch
        {
            "samples" => "samples",
            "experiments" => "experiments",
            "records" => "records",
            _ => "name"
        };

    private static bool ResolveAscending(string? dir, string key, string defaultAscendingKey)
    {
        if (string.Equals(dir, "asc", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (string.Equals(dir, "desc", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return string.Equals(key, defaultAscendingKey, StringComparison.Ordinal);
    }

    private static DateTime ToLocal(DateTime value) => value.Kind switch
    {
        DateTimeKind.Local => value,
        DateTimeKind.Utc => value.ToLocalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc).ToLocalTime()
    };

    private sealed record ExperimentBrief(
        int Id,
        int SortOrder,
        string Title,
        ExperimentType Type,
        PublishStatus Status);

    private sealed record RecordActivity(
        int ExperimentId,
        int UserId,
        int DurationSeconds,
        DateTime CreatedAt);
}
