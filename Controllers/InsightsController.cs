using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;
using YiFangLab.Services;

namespace YiFangLab.Controllers;

/// <summary>
/// 站点洞察：总量、逐实验完成情况、平均用时、近 7 天趋势，以及数据集被实验引用的情况。
/// 数字全部由服务端聚合，不接受前端传入。
/// 记录数、参与人数、平均用时都在 SQL 端按实验分组算好，不再把整张完成记录表读进内存；
/// 趋势只取最近几天的完成时间。
/// </summary>
public class InsightsController(AppDbContext db) : Controller
{
    private static readonly int[] AllowedRanges = [7, 30, 90];

    /// <summary>趋势只画最近 7 个本地自然日；多取一天余量，避免时区把最早一天切掉。</summary>
    private const int TrendLookbackDays = 8;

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

        var records = db.ExperimentRecords
            .AsNoTracking()
            .Where(item => item.Status == RecordStatus.Completed && item.CreatedAt >= since);

        var recordCount = await records.CountAsync(cancellationToken);
        var participantCount = await records
            .Select(item => item.UserId)
            .Distinct()
            .CountAsync(cancellationToken);

        double? overallAverage = null;
        if (recordCount > 0)
        {
            overallAverage = await records.AverageAsync(
                item => item.DurationSeconds > 0 ? (double?)item.DurationSeconds : null,
                cancellationToken);
        }

        var recordStats = await LoadRecordStatsAsync(records, cancellationToken);

        var trendSince = DateTime.UtcNow.AddDays(-TrendLookbackDays);
        var trendStamps = await db.ExperimentRecords
            .AsNoTracking()
            .Where(item => item.Status == RecordStatus.Completed && item.CreatedAt >= trendSince)
            .Select(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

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

        var rows = BuildExperimentRows(experiments, recordStats, noteCounts, commentCounts);

        return View(new InsightsIndexViewModel(
            rangeDays,
            userCount,
            experiments.Count(item => item.Status == PublishStatus.Published),
            recordCount,
            participantCount,
            noteCounts.Values.Sum(),
            commentCounts.Values.Sum(),
            SummarizeDuration(overallAverage).Text,
            BuildTrend(trendStamps),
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

        var records = db.ExperimentRecords
            .AsNoTracking()
            .Where(item => item.Status == RecordStatus.Completed);

        var recordStats = await LoadRecordStatsAsync(records, cancellationToken);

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

        var rows = BuildExperimentRows(experiments, recordStats, noteCounts, commentCounts);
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

    /// <summary>按实验聚合：完成数、参与人数（去重）、平均用时（只算大于 0 的用时）。</summary>
    private static async Task<IReadOnlyDictionary<int, RecordStats>> LoadRecordStatsAsync(
        IQueryable<ExperimentRecord> records,
        CancellationToken cancellationToken)
    {
        var rows = await records
            .GroupBy(item => item.ExperimentId)
            .Select(group => new
            {
                ExperimentId = group.Key,
                Records = group.Count(),
                Participants = group.Select(item => item.UserId).Distinct().Count(),
                AverageSeconds = group.Average(
                    item => item.DurationSeconds > 0 ? (double?)item.DurationSeconds : null)
            })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(
            item => item.ExperimentId,
            item => new RecordStats(item.Records, item.Participants, item.AverageSeconds));
    }

    private IReadOnlyList<InsightExperimentRow> BuildExperimentRows(
        IReadOnlyList<ExperimentBrief> experiments,
        IReadOnlyDictionary<int, RecordStats> recordStats,
        IReadOnlyDictionary<int, int> noteCounts,
        IReadOnlyDictionary<int, int> commentCounts)
    {
        return experiments
            .Select(experiment =>
            {
                recordStats.TryGetValue(experiment.Id, out var own);
                var duration = SummarizeDuration(own?.AverageSeconds);

                return new InsightExperimentRow(
                    experiment.Id,
                    experiment.SortOrder,
                    experiment.Title,
                    RecordTypeLabels.For(experiment.Type),
                    experiment.Status == PublishStatus.Published ? "已发布" : "草稿",
                    ExperimentLinks.Resolve(Url, experiment.Type),
                    own?.Records ?? 0,
                    own?.Participants ?? 0,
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

    /// <summary>用时汇总：没有任何大于 0 的用时时显示「—」，否则按分钟保留一位小数。</summary>
    private static (double AverageSeconds, string Text) SummarizeDuration(double? average)
    {
        if (average is not double value)
        {
            return (0, "—");
        }

        return (value, FormattableString.Invariant($"{value / 60.0:0.0} 分钟"));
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

    private sealed record RecordStats(
        int Records,
        int Participants,
        double? AverageSeconds);
}
