using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;

namespace YiFangLab.Services;

/// <summary>评论查询投影，已带上作者昵称、头像标记和所属实验标题。</summary>
public sealed record CommentData(
    int Id,
    int ExperimentId,
    int? ParentId,
    int AuthorId,
    string Body,
    DateTime CreatedAt,
    DateTime? EditedAt,
    string AuthorName,
    bool HasAvatar,
    string ExperimentTitle);

/// <summary>讨论列表的排序方向。排序必须写在投影之前，投影成 CommentData 后无法再按记录属性翻译。</summary>
public enum CommentSortOrder
{
    OldestFirst,
    NewestFirst
}

/// <summary>
/// Discussion 与 Comment 两个控制器共用的评论展示逻辑：
/// 昵称取 UserProfiles.DisplayName，头像取 /Profile/Avatar/{userId}，没有头像回落到默认图。
/// </summary>
public static class CommentViewBuilder
{
    public static IQueryable<CommentData> Project(
        AppDbContext db,
        IQueryable<ExperimentComment> comments,
        CommentSortOrder order = CommentSortOrder.OldestFirst)
    {
        // 先按底层记录排序，再投影；若在投影后再 OrderBy，EF Core 无法翻译 CommentData 的属性访问。
        var ordered = order == CommentSortOrder.NewestFirst
            ? comments.OrderByDescending(comment => comment.CreatedAt).ThenByDescending(comment => comment.Id)
            : comments.OrderBy(comment => comment.CreatedAt).ThenBy(comment => comment.Id);

        return from comment in ordered
               join user in db.Users.AsNoTracking() on comment.AuthorId equals user.Id
               join experiment in db.Experiments.AsNoTracking() on comment.ExperimentId equals experiment.Id
               join profile in db.UserProfiles.AsNoTracking() on user.Id equals profile.UserId into profiles
               from profile in profiles.DefaultIfEmpty()
               select new CommentData(
                   comment.Id,
                   comment.ExperimentId,
                   comment.ParentId,
                   comment.AuthorId,
                   comment.Body,
                   comment.CreatedAt,
                   comment.EditedAt,
                   profile == null ? user.Account : profile.DisplayName,
                   profile != null && profile.AvatarUpdatedAt != null,
                   experiment.Title);
    }

    public static string AvatarUrl(IUrlHelper url, int userId, bool hasAvatar) =>
        hasAvatar
            ? url.Action("Avatar", "Profile", new { id = userId }) ?? $"/Profile/Avatar/{userId}"
            : url.Content("~/images/yifang-default-user-avatar.png");

    public static CommentView ToView(
        CommentData data,
        IUrlHelper url,
        int? viewerId,
        bool isAdmin,
        bool allowReply,
        bool showExperimentLink) =>
        new(
            data.Id,
            data.ExperimentId,
            data.ParentId,
            data.AuthorId,
            data.AuthorName,
            AvatarUrl(url, data.AuthorId, data.HasAvatar),
            data.Body,
            data.CreatedAt,
            data.EditedAt,
            data.ExperimentTitle,
            showExperimentLink,
            viewerId == data.AuthorId,
            viewerId == data.AuthorId || isAdmin,
            allowReply,
            Array.Empty<CommentView>());

    /// <summary>按楼层组装讨论串：顶层评论按时间正序，回复只嵌一层。</summary>
    public static IReadOnlyList<CommentView> BuildThread(
        IReadOnlyList<CommentData> rows,
        IUrlHelper url,
        int? viewerId,
        bool isAdmin,
        bool allowReply,
        bool showExperimentLink)
    {
        var repliesByParent = rows
            .Where(item => item.ParentId is not null)
            .GroupBy(item => item.ParentId!.Value)
            .ToDictionary(
                group => group.Key,
                group => group
                    .OrderBy(item => item.CreatedAt)
                    .ThenBy(item => item.Id)
                    .Select(item => ToView(item, url, viewerId, isAdmin, allowReply: false, showExperimentLink))
                    .ToList());

        return rows
            .Where(item => item.ParentId is null)
            .OrderBy(item => item.CreatedAt)
            .ThenBy(item => item.Id)
            .Select(item => ToView(item, url, viewerId, isAdmin, allowReply, showExperimentLink) with
            {
                Replies = repliesByParent.TryGetValue(item.Id, out var children)
                    ? children
                    : new List<CommentView>()
            })
            .ToList();
    }
}
