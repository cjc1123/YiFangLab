using YiFangLab.Models;

namespace YiFangLab.Services;

/// <summary>
/// 实验四的两层树规则：一层固定为「四气评分 &gt; 0.25 → 辛味」；
/// 被第一层判成非辛味的记录再问一句「剂量上限 ≤ T → 辛味」。
/// 指标全部在这 591 条样本上由服务端重算。
/// </summary>
public static class TreeDepthEvaluator
{
    public const double QiThreshold = 0.25;
    public const double MinDose = 1;
    public const double MaxDose = 20;
    public const double DoseStep = 0.5;
    public const double DefaultDose = 1.5;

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

        var lowPungent = 0;
        var lowNotPungent = 0;
        var highPungent = 0;
        var highNotPungent = 0;

        foreach (var sample in samples)
        {
            var isPungent = sample.IsPungent == 1;
            bool predicted;

            if (sample.QiScore > qiThreshold)
            {
                predicted = true;
            }
            else if (sample.Upper <= doseThreshold)
            {
                predicted = true;
                if (isPungent)
                {
                    lowPungent++;
                }
                else
                {
                    lowNotPungent++;
                }
            }
            else
            {
                predicted = false;
                if (isPungent)
                {
                    highPungent++;
                }
                else
                {
                    highNotPungent++;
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
        var band = diff >= -0.015 ? 1 : doubleAccuracy >= baseline ? 2 : 3;

        return new TreeDepthEvaluation(
            doseThreshold,
            new TreeDepthOutcome(
                singleAccuracy, singleConfusion.Tp, singleConfusion.Fp,
                singleConfusion.Tn, singleConfusion.Fn),
            new TreeDepthOutcome(doubleAccuracy, tp, fp, tn, fn),
            new TreeDepthLeaf(lowPungent + lowNotPungent, lowPungent, lowNotPungent),
            new TreeDepthLeaf(highPungent + highNotPungent, highPungent, highNotPungent),
            diff,
            band);
    }
}
