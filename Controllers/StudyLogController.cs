using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;

namespace YiFangLab.Controllers;

/// <summary>
/// 学习轨迹：把实验记录、笔记和讨论按天聚合，提供热力图、连续学习与时间线。
/// 三类活动都来自当前登录用户自己的数据。
/// </summary>
public class StudyLogController(AppDbContext db) : AccountPageBase(db)
{
    private const int DefaultRangeDays = 30;

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Index(string? month, CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        var today = DateOnly.FromDateTime(DateTime.Now);

        DateOnly start;
        DateOnly endExclusive;
        string rangeLabel;
        string? selectedMonth;

        if (TryParseMonth(month, out var year, out var monthNumber))
        {
            start = new DateOnly(year, monthNumber, 1);
            endExclusive = start.AddMonths(1);
            rangeLabel = string.Create(CultureInfo.InvariantCulture, $"{year} 年 {monthNumber} 月");
            selectedMonth = start.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        }
        else
        {
            start = today.AddDays(-(DefaultRangeDays - 1));
            endExclusive = today.AddDays(1);
            rangeLabel = "最近 30 天";
            selectedMonth = null;
        }

        var activity = await LoadActivityAsync(userId, start, endExclusive, cancellationToken);
        var days = BuildHeatmap(start, endExclusive, activity);
        var recent = await LoadTimelineAsync(userId, null, 6, cancellationToken);

        var currentMonth = new DateOnly(today.Year, today.Month, 1);
        var baseMonth = selectedMonth is not null ? start : currentMonth;
        DateOnly? nextMonth = baseMonth < currentMonth ? baseMonth.AddMonths(1) : (DateOnly?)null;

        return View(new StudyLogIndexViewModel(
            rangeLabel,
            selectedMonth,
            currentMonth.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            baseMonth.AddMonths(-1).ToString("yyyy-MM", CultureInfo.InvariantCulture),
            nextMonth?.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            days,
            activity.RecordCount,
            activity.NoteCount,
            activity.CommentCount,
            recent));
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Streak(CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        var counts = await LoadAllActivityDatesAsync(userId, cancellationToken);
        var dates = counts.Keys.OrderBy(item => item).ToList();

        var today = DateOnly.FromDateTime(DateTime.Now);
        var cursor = dates.Contains(today) ? today : today.AddDays(-1);
        var currentStreak = 0;
        while (dates.Contains(cursor))
        {
            currentStreak++;
            cursor = cursor.AddDays(-1);
        }

        var longestStreak = 0;
        var run = 0;
        DateOnly? previous = null;
        foreach (var date in dates)
        {
            run = previous is not null && date == previous.Value.AddDays(1) ? run + 1 : 1;
            longestStreak = Math.Max(longestStreak, run);
            previous = date;
        }

        var monthCount = counts
            .Where(pair => pair.Key.Year == today.Year && pair.Key.Month == today.Month)
            .Sum(pair => pair.Value);

        return View(new StudyStreakViewModel(
            currentStreak,
            longestStreak,
            monthCount,
            dates.Count,
            dates.Count > 0 ? dates[^1] : null));
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Timeline(string? kind, CancellationToken cancellationToken)
    {
        var normalized = NormalizeKind(kind);
        var items = await LoadTimelineAsync(CurrentUserId, normalized, 50, cancellationToken);
        return View(new StudyTimelineViewModel(normalized, items));
    }

    private async Task<ActivitySet> LoadActivityAsync(
        int userId,
        DateOnly start,
        DateOnly endExclusive,
        CancellationToken cancellationToken)
    {
        var fromUtc = ToUtcStart(start);
        var toUtc = ToUtcStart(endExclusive);

        var recordStamps = await Db.ExperimentRecords
            .AsNoTracking()
            .Where(item => item.UserId == userId &&
                           item.CreatedAt >= fromUtc &&
                           item.CreatedAt < toUtc)
            .Select(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        var noteStamps = await Db.ExperimentNotes
            .AsNoTracking()
            .Where(item => item.AuthorId == userId &&
                           item.Status == ContentStatus.Visible &&
                           item.CreatedAt >= fromUtc &&
                           item.CreatedAt < toUtc)
            .Select(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        var commentStamps = await Db.ExperimentComments
            .AsNoTracking()
            .Where(item => item.AuthorId == userId &&
                           item.Status == ContentStatus.Visible &&
                           item.CreatedAt >= fromUtc &&
                           item.CreatedAt < toUtc)
            .Select(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        var set = new ActivitySet();
        AddDates(set.Records, recordStamps);
        AddDates(set.Notes, noteStamps);
        AddDates(set.Comments, commentStamps);
        return set;
    }

    private async Task<Dictionary<DateOnly, int>> LoadAllActivityDatesAsync(
        int userId,
        CancellationToken cancellationToken)
    {
        var recordStamps = await Db.ExperimentRecords
            .AsNoTracking()
            .Where(item => item.UserId == userId)
            .Select(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        var noteStamps = await Db.ExperimentNotes
            .AsNoTracking()
            .Where(item => item.AuthorId == userId && item.Status == ContentStatus.Visible)
            .Select(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        var commentStamps = await Db.ExperimentComments
            .AsNoTracking()
            .Where(item => item.AuthorId == userId && item.Status == ContentStatus.Visible)
            .Select(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        var counts = new Dictionary<DateOnly, int>();
        AddDates(counts, recordStamps);
        AddDates(counts, noteStamps);
        AddDates(counts, commentStamps);
        return counts;
    }

    private async Task<IReadOnlyList<StudyActivityItem>> LoadTimelineAsync(
        int userId,
        string? kind,
        int take,
        CancellationToken cancellationToken)
    {
        var includeRecords = kind is null or "record";
        var includeNotes = kind is null or "note";
        var includeComments = kind is null or "comment";
        var items = new List<StudyActivityItem>();

        if (includeRecords)
        {
            var rows = await (from record in Db.ExperimentRecords.AsNoTracking()
                              join experiment in Db.Experiments.AsNoTracking()
                                  on record.ExperimentId equals experiment.Id
                              where record.UserId == userId
                              orderby record.CreatedAt descending, record.Id descending
                              select new
                              {
                                  RecordId = record.Id,
                                  record.CreatedAt,
                                  ExperimentTitle = experiment.Title
                              })
                .Take(take)
                .ToListAsync(cancellationToken);

            items.AddRange(rows.Select(row => new StudyActivityItem(
                "record",
                "实验记录",
                "保存了一次实验记录",
                row.ExperimentTitle,
                ToLocal(row.CreatedAt),
                Url.Action("Details", "Record", new { id = row.RecordId }) ?? $"/Record/Details/{row.RecordId}")));
        }

        if (includeNotes)
        {
            var rows = await (from note in Db.ExperimentNotes.AsNoTracking()
                              join experiment in Db.Experiments.AsNoTracking()
                                  on note.ExperimentId equals experiment.Id
                              where note.AuthorId == userId && note.Status == ContentStatus.Visible
                              orderby note.CreatedAt descending, note.Id descending
                              select new
                              {
                                  note.Id,
                                  note.Title,
                                  note.CreatedAt,
                                  ExperimentTitle = experiment.Title
                              })
                .Take(take)
                .ToListAsync(cancellationToken);

            items.AddRange(rows.Select(row => new StudyActivityItem(
                "note",
                "学习笔记",
                $"写了笔记《{row.Title}》",
                row.ExperimentTitle,
                ToLocal(row.CreatedAt),
                Url.Action("Details", "Note", new { id = row.Id }) ?? $"/Note/Details/{row.Id}")));
        }

        if (includeComments)
        {
            var rows = await (from comment in Db.ExperimentComments.AsNoTracking()
                              join experiment in Db.Experiments.AsNoTracking()
                                  on comment.ExperimentId equals experiment.Id
                              where comment.AuthorId == userId && comment.Status == ContentStatus.Visible
                              orderby comment.CreatedAt descending, comment.Id descending
                              select new
                              {
                                  CommentId = comment.Id,
                                  comment.ExperimentId,
                                  comment.CreatedAt,
                                  ExperimentTitle = experiment.Title
                              })
                .Take(take)
                .ToListAsync(cancellationToken);

            items.AddRange(rows.Select(row => new StudyActivityItem(
                "comment",
                "讨论留言",
                "在讨论区发表了一条留言",
                row.ExperimentTitle,
                ToLocal(row.CreatedAt),
                $"/Discussion/Experiment/{row.ExperimentId}#comment-{row.CommentId}")));
        }

        return items
            .OrderByDescending(item => item.CreatedAt)
            .ThenBy(item => item.Kind, StringComparer.Ordinal)
            .Take(take)
            .ToList();
    }

    private static IReadOnlyList<StudyDayCell?> BuildHeatmap(
        DateOnly start,
        DateOnly endExclusive,
        ActivitySet activity)
    {
        var cells = new List<StudyDayCell?>();

        // 周一为第一列，月初之前补空格，保证同一列总是同一个星期几。
        var leading = ((int)start.DayOfWeek + 6) % 7;
        for (var index = 0; index < leading; index++)
        {
            cells.Add(null);
        }

        for (var day = start; day < endExclusive; day = day.AddDays(1))
        {
            var records = activity.Records.GetValueOrDefault(day);
            var notes = activity.Notes.GetValueOrDefault(day);
            var comments = activity.Comments.GetValueOrDefault(day);
            var total = records + notes + comments;
            var level = total switch
            {
                0 => 0,
                1 => 1,
                2 or 3 => 2,
                _ => 3
            };

            cells.Add(new StudyDayCell(day, records, notes, comments, total, level));
        }

        return cells;
    }

    private static void AddDates(Dictionary<DateOnly, int> target, IEnumerable<DateTime> stamps)
    {
        foreach (var stamp in stamps)
        {
            var day = DateOnly.FromDateTime(ToLocal(stamp));
            target[day] = target.GetValueOrDefault(day) + 1;
        }
    }

    private static bool TryParseMonth(string? value, out int year, out int month)
    {
        if (DateTime.TryParseExact(
                value,
                "yyyy-MM",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsed))
        {
            year = parsed.Year;
            month = parsed.Month;
            return true;
        }

        year = 0;
        month = 0;
        return false;
    }

    private static string? NormalizeKind(string? kind) => kind?.Trim().ToLowerInvariant() switch
    {
        "record" or "records" => "record",
        "note" or "notes" => "note",
        "comment" or "comments" => "comment",
        _ => null
    };

    /// <summary>数据库里的时间是 UTC，按服务器本地时区解释成日历日期。</summary>
    private static DateTime ToLocal(DateTime value) => value.Kind switch
    {
        DateTimeKind.Local => value,
        DateTimeKind.Utc => value.ToLocalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc).ToLocalTime()
    };

    private static DateTime ToUtcStart(DateOnly date)
    {
        var local = DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(local, TimeZoneInfo.Local);
    }

    private sealed class ActivitySet
    {
        public Dictionary<DateOnly, int> Records { get; } = new();

        public Dictionary<DateOnly, int> Notes { get; } = new();

        public Dictionary<DateOnly, int> Comments { get; } = new();

        public int RecordCount => Records.Values.Sum();

        public int NoteCount => Notes.Values.Sum();

        public int CommentCount => Comments.Values.Sum();
    }
}
