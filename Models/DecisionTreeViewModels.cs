namespace YiFangLab.Models;

/// <summary>实验三页面上展示的六个四气档位，Count 由服务端按样本聚合。</summary>
public sealed record DecisionTreeLevel(double Score, string Name, int Count);

/// <summary>样本表的一行；只含特征与标签，不含任何由前端计算得到的指标。</summary>
public sealed record DecisionTreeSampleRow(
    int EntryId,
    string Name,
    double QiScore,
    string QiName,
    bool IsPungent,
    string SourceUrl);

/// <summary>实验三主页面所需的全部数据，指标均由服务端算好。</summary>
public sealed record DecisionTreeIndexViewModel(
    int N,
    int Positive,
    int Negative,
    double OfficialThreshold,
    double OfficialAccuracy,
    double Baseline,
    PungencyConfusion OfficialConfusion,
    double MinThreshold,
    double MaxThreshold,
    double Step,
    double DefaultThreshold,
    IReadOnlyList<DecisionTreeLevel> Levels,
    IReadOnlyList<DecisionTreeSampleRow> Samples,
    string Scope);

/// <summary>检验与保存共用的请求体。DurationSeconds 只为保存记录提供用时。</summary>
public sealed record DecisionTreeEvaluateRequest(double Threshold, int DurationSeconds = 0);

/// <summary>写入 ParametersJson 的参数。</summary>
public sealed record DecisionTreeParameters(double Threshold);

/// <summary>写入 ResultJson 的结果；准确率与基线由服务端重算。</summary>
public sealed record DecisionTreeResult(
    double Accuracy,
    double Baseline,
    int Tp,
    int Fp,
    int Tn,
    int Fn,
    double Threshold);

/// <summary>历史页一行；两个 JSON 解析失败时对应字段为 null。</summary>
public sealed record DecisionTreeRecordRow(
    int Id,
    DateTime CreatedAt,
    DecisionTreeParameters? Parameters,
    DecisionTreeResult? Result);
