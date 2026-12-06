namespace YiFangLab.Models;

/// <summary>
/// 实验三「辛味药材小树」与实验四「多一层会更好吗」共用的数据集。
/// 每条样本记录药材的四气评分、辛味标签、剂量上限与数据来源。
/// </summary>
public sealed record PungencyDataset(
    string Scope,
    string Source,
    string Method,
    PungencyOfficial Official,
    PungencyDepth2 Depth2,
    PungencySample[] Samples);

/// <summary>单特征决策树（四气评分阈值 0.25）的官方指标。</summary>
public sealed record PungencyOfficial(
    int N,
    int Positive,
    int Negative,
    double Threshold,
    double Accuracy,
    double Baseline,
    double Auc,
    PungencyConfusion Confusion,
    PungencyGroupMeans GroupMeans);

/// <summary>混淆矩阵：Tn 为真阴性、Fp 为假阳性、Fn 为假阴性、Tp 为真阳性。</summary>
public sealed record PungencyConfusion(int Tn, int Fp, int Fn, int Tp);

/// <summary>两类样本的四气评分平均值。</summary>
public sealed record PungencyGroupMeans(double Pungent, double NotPungent);

/// <summary>在第一层「非辛」分支上按剂量上限加一层分裂后的指标。</summary>
public sealed record PungencyDepth2(
    double DoseThreshold,
    double Accuracy,
    PungencyConfusion Confusion,
    string Method);

public sealed record PungencySample(
    int EntryId,
    string Name,
    double QiScore,
    int IsPungent,
    double Lower,
    double Upper,
    string SourceUrl);
