namespace YiFangLab.Models;

/// <summary>站点洞察里的逐实验一行。AverageSeconds 只用于服务端排序，页面展示 AverageText。</summary>
public sealed record InsightExperimentRow(
    int Id,
    int SortOrder,
    string Title,
    string TypeLabel,
    string StatusLabel,
    string Url,
    int Records,
    int Participants,
    double AverageSeconds,
    string AverageText,
    int Notes,
    int Comments);

/// <summary>趋势条的一天：Percent 已按区间最大值归一。</summary>
public sealed record InsightTrendDay(
    DateOnly Date,
    int Count,
    int Percent);

public sealed record InsightsIndexViewModel(
    int Days,
    int UserCount,
    int PublishedExperiments,
    int Records,
    int Participants,
    int Notes,
    int Comments,
    string AverageText,
    IReadOnlyList<InsightTrendDay> Trend,
    IReadOnlyList<InsightExperimentRow> Experiments)
{
    public int TrendTotal => Trend.Sum(day => day.Count);
}

public sealed record InsightsExperimentsViewModel(
    string Sort,
    bool Ascending,
    IReadOnlyList<InsightExperimentRow> Rows);

public sealed record InsightDatasetRow(
    int Id,
    string Name,
    string Version,
    string CategoryLabel,
    string StatusLabel,
    int SampleCount,
    int ExperimentCount,
    string ExperimentTitles,
    int RecordCount,
    int SourceCount);

public sealed record InsightsDatasetsViewModel(
    string Sort,
    bool Ascending,
    IReadOnlyList<InsightDatasetRow> Rows);
