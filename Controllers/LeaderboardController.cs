using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;

namespace YiFangLab.Controllers;

/// <summary>
/// 学习排行：最近 30 天完成记录数 Top 20、单实验 Top 10、我的排名。
/// 页面只显示昵称，不显示账号。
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
        var all = await LoadRankRowsAsync(since, experimentId: null, take: int.MaxValue, cancellationToken: cancellationToken);
        var mine = all.FirstOrDefault(item => item.UserId == userId);
        var top = all.Take(3).ToList();

        return View(new LeaderboardMyRankViewModel(
            mine?.Count ?? 0,
            mine?.Rank ?? 0,
            all.Count,
            mine is not null,
            top));
    }

    private async Task<IReadOnlyList<LeaderboardRow>> LoadRankRowsAsync(
        DateTime since,
        int? experimentId,
        int take,
        CancellationToken cancellationToken)
    {
        var query = from record in Db.ExperimentRecords.AsNoTracking()
                    join user in Db.Users.AsNoTracking()
                        on record.UserId equals user.Id
                    join profile in Db.UserProfiles.AsNoTracking()
                        on user.Id equals profile.UserId into profiles
                    from profile in profiles.DefaultIfEmpty()
                    where record.Status == RecordStatus.Completed && record.CreatedAt >= since
                    select new
                    {
                        record.UserId,
                        record.ExperimentId,
                        record.CreatedAt,
                        DisplayName = profile != null ? profile.DisplayName : null
                    };

        if (experimentId is int id)
        {
            query = query.Where(item => item.ExperimentId == id);
        }

        var raw = await query.ToListAsync(cancellationToken);

        var grouped = raw
            .GroupBy(item => item.UserId)
            .Select(group => new
            {
                UserId = group.Key,
                DisplayName = group
                    .Select(item => item.DisplayName)
                    .FirstOrDefault(name => !string.IsNullOrWhiteSpace(name)),
                Count = group.Count(),
                LastCompletedAt = group.Max(item => item.CreatedAt)
            })
            .OrderByDescending(item => item.Count)
            .ThenByDescending(item => item.LastCompletedAt)
            .Take(take)
            .ToList();

        return grouped
            .Select((item, index) => new LeaderboardRow(
                item.UserId,
                index + 1,
                string.IsNullOrWhiteSpace(item.DisplayName) ? "学习者" : item.DisplayName!,
                item.Count,
                ToLocal(item.LastCompletedAt)))
            .ToList();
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
}
