using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;

namespace YiFangLab.Controllers;

/// <summary>
/// 学习排行：最近 30 天完成记录数 Top 20、单实验 Top 10、我的排名。
/// 页面只显示昵称，不显示账号。
/// 分组、计数、取最近完成时间都在 SQL 端完成，昵称再单独查一次；
/// 「我的排名」不再把整张记录表读进内存，只查总人数、我自己的聚合行、比我靠前的人数和前三名。
/// </summary>
public class LeaderboardController : AccountPageBase
{
    public LeaderboardController(AppDbContext db) : base(db)
    {
    }

    private const int BoardDays = 30;

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var since = DateTime.UtcNow.AddDays(-BoardDays);
        var rows = await LoadRankRowsAsync(since, experimentId: null, take: 20, cancellationToken: cancellationToken);
        var experiments = await LoadExperimentOptionsAsync(since, cancellationToken);

        return View(new LeaderboardIndexViewModel("最近 30 天", rows, experiments));
    }

    [HttpGet]
    public async Task<IActionResult> ByExperiment(ExperimentType type, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(typeof(ExperimentType), type))
        {
            type = ExperimentType.LinearFit;
        }

        var experiment = await Db.Experiments
            .AsNoTracking()
            .Where(item => item.Type == type)
            .Select(item => new { item.Id, item.Title })
            .FirstOrDefaultAsync(cancellationToken);

        if (experiment is null)
        {
            return NotFound();
        }

        var since = DateTime.UtcNow.AddDays(-BoardDays);
        var rows = await LoadRankRowsAsync(since, experimentId: experiment.Id, take: 10, cancellationToken: cancellationToken);
        var experiments = await LoadExperimentOptionsAsync(since, cancellationToken);

        return View(new LeaderboardByExperimentViewModel(type, experiment.Title, rows, experiments));
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> MyRank(CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        var since = DateTime.UtcNow.AddDays(-BoardDays);
        var grouped = BuildRankQuery(since, experimentId: null);

        var participants = await grouped.CountAsync(cancellationToken);
        var mine = await grouped.FirstOrDefaultAsync(item => item.UserId == userId, cancellationToken);

        // 名次 = 排在我前面的人数 + 1。并列时按「谁的记录先出现」定先后，与列表里的顺序一致。
        var rank = 0;
        if (mine is not null)
        {
            var myCount = mine.Count;
            var myLast = mine.LastCompletedAt;
            var myFirst = mine.FirstRecordId;

            rank = 1 + await grouped.CountAsync(
                item => item.Count > myCount
                        || (item.Count == myCount && item.LastCompletedAt > myLast)
                        || (item.Count == myCount && item.LastCompletedAt == myLast && item.FirstRecordId < myFirst),
                cancellationToken);
        }

        var top = await LoadRowsAsync(
            grouped
                .OrderByDescending(item => item.Count)
                .ThenByDescending(item => item.LastCompletedAt)
                .ThenBy(item => item.FirstRecordId)
                .Take(3),
            cancellationToken);

        return View(new LeaderboardMyRankViewModel(
            mine?.Count ?? 0,
            rank,
            participants,
            mine is not null,
            top));
    }

    private async Task<IReadOnlyList<LeaderboardRow>> LoadRankRowsAsync(
        DateTime since,
        int? experimentId,
        int take,
        CancellationToken cancellationToken)
    {
        var ordered = BuildRankQuery(since, experimentId)
            .OrderByDescending(item => item.Count)
            .ThenByDescending(item => item.LastCompletedAt)
            .ThenBy(item => item.FirstRecordId)
            .Take(take);

        return await LoadRowsAsync(ordered, cancellationToken);
    }

    /// <summary>把聚合结果补上昵称并编名次；昵称为空时回落到「学习者」。</summary>
    private async Task<IReadOnlyList<LeaderboardRow>> LoadRowsAsync(
        IQueryable<RankAggregate> aggregates,
        CancellationToken cancellationToken)
    {
        var rows = await aggregates.ToListAsync(cancellationToken);
        var userIds = rows.Select(item => item.UserId).ToList();

        var names = await Db.UserProfiles
            .AsNoTracking()
            .Where(profile => userIds.Contains(profile.UserId))
            .Select(profile => new { profile.UserId, profile.DisplayName })
            .ToDictionaryAsync(item => item.UserId, item => item.DisplayName, cancellationToken);

        return rows
            .Select((item, index) =>
            {
                var displayName = names.GetValueOrDefault(item.UserId);
                return new LeaderboardRow(
                    item.UserId,
                    index + 1,
                    string.IsNullOrWhiteSpace(displayName) ? "学习者" : displayName!,
                    item.Count,
                    ToLocal(item.LastCompletedAt));
            })
            .ToList();
    }

    /// <summary>按用户聚合：完成数、最近完成时间，以及最早一条记录的编号（并列时用来定先后）。</summary>
    private IQueryable<RankAggregate> BuildRankQuery(DateTime since, int? experimentId)
    {
        var query = from record in Db.ExperimentRecords.AsNoTracking()
                    join user in Db.Users.AsNoTracking()
                        on record.UserId equals user.Id
                    where record.Status == RecordStatus.Completed && record.CreatedAt >= since
                    select new { record.Id, record.UserId, record.ExperimentId, record.CreatedAt };

        if (experimentId is int id)
        {
            query = query.Where(item => item.ExperimentId == id);
        }

        return query
            .GroupBy(item => item.UserId)
            .Select(group => new RankAggregate
            {
                UserId = group.Key,
                Count = group.Count(),
                LastCompletedAt = group.Max(item => item.CreatedAt),
                FirstRecordId = group.Min(item => item.Id)
            });
    }

    private async Task<IReadOnlyList<LeaderboardExperimentOption>> LoadExperimentOptionsAsync(
        DateTime since,
        CancellationToken cancellationToken)
    {
        var experiments = await Db.Experiments
            .AsNoTracking()
            .Where(item => item.Status == PublishStatus.Published)
            .OrderBy(item => item.SortOrder)
            .Select(item => new { item.Id, item.Title, item.Type })
            .ToListAsync(cancellationToken);

        var counts = await Db.ExperimentRecords
            .AsNoTracking()
            .Where(item => item.Status == RecordStatus.Completed && item.CreatedAt >= since)
            .GroupBy(item => item.ExperimentId)
            .Select(group => new { ExperimentId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.ExperimentId, item => item.Count, cancellationToken);

        return experiments
            .Select(item => new LeaderboardExperimentOption(
                item.Type,
                item.Title,
                counts.GetValueOrDefault(item.Id)))
            .ToList();
    }

    private static DateTime ToLocal(DateTime value) => value.Kind switch
    {
        DateTimeKind.Local => value,
        DateTimeKind.Utc => value.ToLocalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc).ToLocalTime()
    };

    private sealed class RankAggregate
    {
        public int UserId { get; set; }

        public int Count { get; set; }

        public DateTime LastCompletedAt { get; set; }

        public int FirstRecordId { get; set; }
    }
}