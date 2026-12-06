namespace YiFangLab.Models;

/// <summary>术语表顶部的分类筛选标签，Count 是该分类下的术语数。</summary>
public sealed record GlossaryCategoryOption(string Name, int Count);

/// <summary>术语卡片：术语本身加上数据库里已发布的相关实验数。</summary>
public sealed record GlossaryCard(GlossaryTerm Term, int RelatedExperimentCount);

public sealed record GlossaryIndexViewModel(
    string? SelectedCategory,
    IReadOnlyList<GlossaryCategoryOption> Categories,
    IReadOnlyList<GlossaryCard> Terms,
    int TotalTermCount);

/// <summary>术语详情页里的相关实验链接，标题与地址来自数据库。</summary>
public sealed record GlossaryRelatedExperiment(string Title, string Url);

public sealed record GlossaryDetailsViewModel(
    GlossaryTerm Term,
    IReadOnlyList<GlossaryRelatedExperiment> RelatedExperiments,
    int TotalTermCount);
