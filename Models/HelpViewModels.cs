namespace YiFangLab.Models;

/// <summary>帮助首页：已发布实验数、主题列表和常见问题。</summary>
public sealed record HelpIndexViewModel(
    int PublishedExperimentCount,
    IReadOnlyList<HelpTopic> Topics,
    IReadOnlyList<HelpFaq> Faqs);

/// <summary>帮助文章里的相关实验链接，标题与地址来自数据库。</summary>
public sealed record HelpExperimentLink(string Title, string Url);

public sealed record HelpTopicViewModel(
    HelpTopic Topic,
    IReadOnlyList<HelpExperimentLink> Experiments,
    int PublishedExperimentCount);

/// <summary>自查清单的一项。Done 由数据库里的记录数决定。</summary>
public sealed record HelpCheckItem(string Key, string Title, string Hint, bool Done, string Url);

/// <summary>学习自查页：完成度、统计数和清单。</summary>
public sealed record HelpCheckViewModel(
    int Percent,
    int CompletedCount,
    IReadOnlyList<HelpCheckItem> Items,
    int RecordCount,
    int NoteCount,
    int BookmarkCount,
    int CommentCount,
    int CompletedExperimentCount,
    int PublishedExperimentCount);
