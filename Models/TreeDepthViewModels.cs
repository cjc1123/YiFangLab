namespace YiFangLab.Models;

/// <summary>实验四「多一层会更好吗」样本表的一行。</summary>
public sealed record TreeDepthSampleRow(
    int EntryId,
    string Name,
    double QiScore,
    string QiName,
    bool IsPungent,
    double Upper,
    string SourceUrl);

/// <summary>实验四主页面的服务端数据。两层结果在页面打开时按默认剂量阈值算好。</summary>
public sealed record TreeDepthIndexViewModel(
    int N,
    int Positive,
    int Negative,
    double QiThreshold,
    double SingleAccuracy,
    PungencyConfusion SingleConfusion,
    double Baseline,
    double MinDose,
    double MaxDose,
    double DoseStep,
    double DefaultDose,
    double CartDoseThreshold,
    double OfficialDoubleAccuracy,
    bool HasDepth2,
    int LeftBranchCount,
    int RightBranchCount,
    IReadOnlyList<double> RightBranchUppers,
    IReadOnlyList<TreeDepthAccuracyPoint> AccuracyCurve,
    IReadOnlyList<TreeDepthSampleRow> Samples,
    string Scope);

public sealed record TreeDepthAccuracyPoint(double DoseThreshold, double Accuracy);

public sealed record TreeDepthCompareRequest(double DoseThreshold, int DurationSeconds = 0);

public sealed record TreeDepthParameters(double DoseThreshold, string? RuleVersion = null)
{
    public const string PungentBranchV2 = "pungent-branch-v2";
}

public sealed record TreeDepthLeaf(int Count, int Pungent, int NotPungent);

public sealed record TreeDepthOutcome(double Accuracy, int Tp, int Fp, int Tn, int Fn);

public sealed record TreeDepthEvaluation(
    double DoseThreshold,
    TreeDepthOutcome Single,
    TreeDepthOutcome Double,
    TreeDepthLeaf LeftLeaf,
    TreeDepthLeaf KeptLeaf,
    TreeDepthLeaf FlippedLeaf,
    double Diff,
    int Band);

public sealed record TreeDepthResult(
    double DoseThreshold,
    double SingleAccuracy,
    double DoubleAccuracy,
    double Baseline,
    int Tp,
    int Fp,
    int Tn,
    int Fn,
    int Band);

public sealed record TreeDepthRecordRow(
    int Id,
    DateTime CreatedAt,
    TreeDepthParameters? Parameters,
    TreeDepthResult? Result);
