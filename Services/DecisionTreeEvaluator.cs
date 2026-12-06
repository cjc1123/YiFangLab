using YiFangLab.Models;

namespace YiFangLab.Services;

/// <summary>
/// 实验三的唯一规则：四气评分大于阈值 → 判为辛味，否则判为非辛味。
/// 准确率、基线与混淆矩阵一律在这里重算，不信任前端传来的数字。
/// </summary>
public static class DecisionTreeEvaluator
{
    public static (int Tp, int Fp, int Tn, int Fn) Count(
        IEnumerable<PungencySample> samples,
        double threshold)
    {
        var truePositive = 0;
        var falsePositive = 0;
        var trueNegative = 0;
        var falseNegative = 0;

        foreach (var sample in samples)
        {
            var predictedPungent = sample.QiScore > threshold;
            var actuallyPungent = sample.IsPungent == 1;

            if (predictedPungent)
            {
                if (actuallyPungent)
                {
                    truePositive += 1;
                }
                else
                {
                    falsePositive += 1;
                }
            }
            else
            {
                if (actuallyPungent)
                {
                    falseNegative += 1;
                }
                else
                {
                    trueNegative += 1;
                }
            }
        }

        return (truePositive, falsePositive, trueNegative, falseNegative);
    }

    /// <summary>多数类条数占总数的比例；全判非辛味时能对多少，就是这个数。</summary>
    public static double Baseline(IReadOnlyCollection<PungencySample> samples)
    {
        if (samples.Count == 0)
        {
            return 0;
        }

        var positive = 0;
        foreach (var sample in samples)
        {
            if (sample.IsPungent == 1)
            {
                positive += 1;
            }
        }

        return (double)Math.Max(positive, samples.Count - positive) / samples.Count;
    }

    public static double Accuracy(int truePositive, int trueNegative, int total) =>
        total == 0 ? 0 : (double)(truePositive + trueNegative) / total;
}
