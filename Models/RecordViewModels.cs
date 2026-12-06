namespace YiFangLab.Models;

/// <summary>记录列表里的一个实验筛选标签：某个实验下的记录条数。</summary>
public sealed record RecordTypeFilter(ExperimentType Type, string Label, int Count);

/// <summary>「我的实验记录」列表的一行。摘要与用时在控制器里算好，视图只负责展示。</summary>
public sealed record RecordListItem(
    int Id,
    string ExperimentTitle,
    ExperimentType Type,
    string Summary,
    string DurationText,
    RecordStatus Status,
    DateTime CreatedAt);

/// <summary>「我的实验记录」页面模型。Type 为当前筛选的实验类型，null 表示全部。</summary>
public sealed record RecordIndexViewModel(
    ExperimentType? Type,
    IReadOnlyList<RecordTypeFilter> Filters,
    IReadOnlyList<RecordListItem> Records,
    int Total);

/// <summary>记录关联的一个数据点，划分已翻译成中文。</summary>
public sealed record RecordPointItem(int Sequence, double X, double Y, string SplitLabel);

/// <summary>单条记录详情：参数与结果 JSON 已按缩进整理成字符串。</summary>
public sealed record RecordDetailsViewModel(
    int Id,
    string ExperimentTitle,
    ExperimentType Type,
    string TypeLabel,
    string ExperimentUrl,
    string ParametersJson,
    string ResultJson,
    string DurationText,
    RecordStatus Status,
    DateTime CreatedAt,
    IReadOnlyList<RecordPointItem> Points);

/// <summary>实验类型的中文名，用于详情页的「类型」一行。</summary>
public static class RecordTypeLabels
{
    public static string For(ExperimentType type) => type switch
    {
        ExperimentType.LinearFit => "线性拟合",
        ExperimentType.TrainTestSplit => "训练集与测试集",
        ExperimentType.DecisionTreeSingleFeature => "单特征决策树",
        ExperimentType.DecisionTreeTwoFeatures => "双特征决策树",
        _ => "实验"
    };
}
