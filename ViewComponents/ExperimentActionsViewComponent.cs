using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;

namespace YiFangLab.ViewComponents;

public sealed record ExperimentActionsModel(
    int ExperimentId,
    string Title,
    bool IsAuthenticated,
    bool Bookmarked,
    int CommentCount);

/// <summary>
/// 实验页统一的操作条：收藏、写笔记、去讨论。
/// 收藏状态与讨论数在这里查库，页面不需要重复查询。
/// </summary>
public sealed class ExperimentActionsViewComponent(AppDbContext db) : ViewComponent
{
    public async Task<IViewComponentResult?> InvokeAsync(ExperimentType type)
    {
        var cancellationToken = HttpContext?.RequestAborted ?? CancellationToken.None;

        var experiment = await db.Experiments
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Type == type, cancellationToken);

        if (experiment is null)
        {
            return null;
        }

        int? userId = null;
        var identifier = UserClaimsPrincipal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (int.TryParse(identifier, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            userId = parsed;
        }

        var bookmarked = false;
        var commentCount = await db.ExperimentComments
            .AsNoTracking()
            .CountAsync(
                item => item.ExperimentId == experiment.Id && item.Status == ContentStatus.Visible,
                cancellationToken);

        if (userId is not null)
        {
            bookmarked = await db.ExperimentBookmarks
                .AsNoTracking()
                .AnyAsync(
                    item => item.ExperimentId == experiment.Id && item.UserId == userId.Value,
                    cancellationToken);
        }

        return View(new ExperimentActionsModel(
            experiment.Id,
            experiment.Title,
            userId is not null,
            bookmarked,
            commentCount));
    }
}
