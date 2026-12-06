namespace YiFangLab.Models;

/// <summary>最近更新过的实验。更新时间由 Experiment 的创建时间与记录、笔记、评论的最近时间取最大值。</summary>
public sealed record NoticeExperimentUpdate(
    int Id,
    string Title,
    string TypeLabel,
    string Url,
    DateTime UpdatedAt);

public sealed record NoticeIndexViewModel(
    IReadOnlyList<NoticeItem> Notices,
    IReadOnlyList<string> Categories,
    string? Category,
    IReadOnlyList<NoticeExperimentUpdate> ExperimentUpdates);

public sealed record NoticeDetailsViewModel(
    NoticeItem Notice,
    IReadOnlyList<NoticeItem> Others);
