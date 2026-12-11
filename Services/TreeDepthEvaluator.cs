using YiFangLab.Models;

namespace YiFangLab.Services;

/// <summary>
/// 实验四的两层树规则：一层固定为「四气评分 &gt; 0.25 → 辛味」；
/// 被第一层判成辛味的记录再问一句「剂量上限 ≥ T → 非辛味」。
/// 指标全部在这 591 条样本上由服务端重算。
/// </summary>
public static class TreeDepthEvaluator
{
    public const double QiThreshold = 0.25;
    public const double MinDose = 1;
    public const double MaxDose = 20;
    public const double DoseStep = 0.5;
    public const double DefaultDose = 8;

    public static TreeDepthEvaluation Evaluate(
        IReadOnlyList<PungencySample> samples,
        double qiThreshold,
        double doseThreshold,
        double singleAccuracy,
        PungencyConfusion singleConfusion,
        double baseline)
    {
        var tp = 0;
        var fp = 0;
        var tn = 0;
        var fn = 0;

        var leftPungent = 0;
        var leftNotPungent = 0;
        var keptPungent = 0;
        var keptNotPungent = 0;
        var flippedPungent = 0;
        var flippedNotPungent = 0;

        foreach (var sample in samples)
        {
            var isPungent = sample.IsPungent == 1;
            bool predicted;

            if (sample.QiScore <= qiThreshold)
            {
                predicted = false;
                if (isPungent)
                {
                    leftPungent++;
                }
                else
                {
                    leftNotPungent++;
                }
            }
            else if (sample.Upper >= doseThreshold)
            {
                predicted = false;
                if (isPungent)
                {
                    flippedPungent++;
                }
                else
                {
                    flippedNotPungent++;
                }
            }
            else
            {
                predicted = true;
                if (isPungent)
                {
                    keptPungent++;
                }
                else
                {
                    keptNotPungent++;
                }
            }

            if (predicted)
            {
                if (isPungent)
                {
                    tp++;
                }
                else
                {
                    fp++;
                }
            }
            else
            {
                if (isPungent)
                {
                    fn++;
                }
                else
                {
                    tn++;
                }
            }
        }

        var total = Math.Max(samples.Count, 1);
        var doubleAccuracy = (double)(tp + tn) / total;
        var diff = doubleAccuracy - singleAccuracy;
        // band 3 仍表示「低于基线」，历史记录的旧语义不变；新增 band 4 表示「略高于一层」。
        var band = diff >= 0.015
            ? 4
            : diff <= -0.015
                ? doubleAccuracy < baseline ? 3 : 2
                : 1;

        return new TreeDepthEvaluation(
            doseThreshold,
            new TreeDepthOutcome(
                singleAccuracy, singleConfusion.Tp, singleConfusion.Fp,
                singleConfusion.Tn, singleConfusion.Fn),
            new TreeDepthOutcome(doubleAccuracy, tp, fp, tn, fn),
            new TreeDepthLeaf(leftPungent + leftNotPungent, leftPungent, leftNotPungent),
            new TreeDepthLeaf(keptPungent + keptNotPungent, keptPungent, keptNotPungent),
            new TreeDepthLeaf(flippedPungent + flippedNotPungent, flippedPungent, flippedNotPungent),
            diff,
            band);
    }
}
