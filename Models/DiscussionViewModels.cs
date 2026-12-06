using System.ComponentModel.DataAnnotations;

namespace YiFangLab.Models;

/// <summary>发帖与编辑共用的评论正文输入，服务端据此校验长度。</summary>
public sealed class CommentComposeInput
{
    [Required(ErrorMessage = "请先写点内容再发表。")]
    [StringLength(2000, ErrorMessage = "评论最多 2000 字。")]
    [Display(Name = "评论内容")]
    public string Body { get; set; } = "";
}

/// <summary>讨论区首页的实验卡，评论数包含该实验下的回复。</summary>
public sealed record DiscussionExperimentCard(
    int Id,
    string Title,
    string Summary,
    string Url,
    int CommentCount);

/// <summary>单条评论的展示数据。回复列表只在这一层填充，回复自身不再带回复。</summary>
public sealed record CommentView(
    int Id,
    int ExperimentId,
    int? ParentId,
    int AuthorId,
    string AuthorName,
    string AvatarUrl,
    string Body,
    DateTime CreatedAt,
    DateTime? EditedAt,
    string ExperimentTitle,
    bool ShowExperimentLink,
    bool CanEdit,
    bool CanDelete,
    bool AllowReply,
    IReadOnlyList<CommentView> Replies);

public sealed record DiscussionIndexViewModel(
    IReadOnlyList<DiscussionExperimentCard> Experiments,
    IReadOnlyList<CommentView> LatestComments);

public sealed record DiscussionExperimentViewModel(
    DiscussionExperimentCard Experiment,
    IReadOnlyList<CommentView> Thread,
    int CommentCount,
    bool IsAuthenticated,
    [property: Required(ErrorMessage = "请先写点内容再发表。")]
    [property: StringLength(2000, ErrorMessage = "评论最多 2000 字。")]
    [property: Display(Name = "评论内容")]
    string Body);

public sealed record DiscussionRecentViewModel(IReadOnlyList<CommentView> Comments);

public sealed record CommentExperimentFilter(int Id, string Title);

public sealed record CommentMineViewModel(
    IReadOnlyList<CommentExperimentFilter> Experiments,
    IReadOnlyList<CommentView> Comments,
    int? SelectedExperimentId);

public sealed class CommentEditViewModel
{
    public int Id { get; set; }

    public string ExperimentTitle { get; set; } = "";

    public string ExperimentUrl { get; set; } = "";

    public DateTime CreatedAt { get; set; }

    public DateTime? EditedAt { get; set; }

    [Required(ErrorMessage = "评论内容不能为空。")]
    [StringLength(2000, ErrorMessage = "评论最多 2000 字。")]
    [Display(Name = "评论内容")]
    public string Body { get; set; } = "";
}
