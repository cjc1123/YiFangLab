namespace YiFangLab.Models;

/// <summary>
/// 实验二「训练集与测试集」的数据划分：同一批药典记录按固定随机种子拆成
/// 训练集（约 80%）与测试集（约 20%）。划分完全确定，任何人任何时间打开
/// 页面都得到同一轮实验。
/// </summary>
public sealed record TrainTestSplit(string Scope, LinearFitSample[] Train, LinearFitSample[] Test)
{
    /// <summary>种子任意固定即可；关键是每次运行都用同一个值。</summary>
    private const uint Seed = 20261206u;

    /// <summary>测试集占比约 20%（599 条记录 → 120 条测试、479 条训练）。</summary>
    private const double TestRatio = 0.2;

    public static TrainTestSplit FromDataset(LinearFitDataset dataset)
    {
        ArgumentNullException.ThrowIfNull(dataset);

        if (dataset.Samples is not { Length: >= 2 })
        {
            throw new InvalidDataException("The linear fit dataset must contain at least two samples.");
        }

        var samples = dataset.Samples;

        // Fisher–Yates 洗牌，随机数用自实现的线性同余生成器：
        // .NET 自带的 Random 算法在不同运行时可能变化，自己实现才能保证划分永久一致。
        var order = Enumerable.Range(0, samples.Length).ToArray();
        var state = Seed;
        for (var i = order.Length - 1; i > 0; i--)
        {
            state = state * 1664525u + 1013904223u;
            var j = (int)(state % (uint)(i + 1));
            (order[i], order[j]) = (order[j], order[i]);
        }

        var testCount = Math.Clamp((int)Math.Round(samples.Length * TestRatio), 1, samples.Length - 1);
        var testIndexes = new HashSet<int>(order.Take(testCount));

        // 两组都保持数据文件里的原始顺序，方便对照样本表。
        var train = samples.Where((_, index) => !testIndexes.Contains(index)).ToArray();
        var test = samples.Where((_, index) => testIndexes.Contains(index)).ToArray();

        return new TrainTestSplit(dataset.Scope, train, test);
    }

    public TrainTestFit Fit()
    {
        var meanX = Train.Average(sample => sample.Lower);
        var meanY = Train.Average(sample => sample.Upper);
        var sumSquaredX = Train.Sum(sample => Math.Pow(sample.Lower - meanX, 2));
        var sumCrossProducts = Train.Sum(sample => (sample.Lower - meanX) * (sample.Upper - meanY));
        var slope = sumSquaredX == 0 ? 0 : sumCrossProducts / sumSquaredX;
        var intercept = meanY - slope * meanX;

        double Mse(IEnumerable<LinearFitSample> samples) =>
            samples.Average(sample => Math.Pow(sample.Upper - (slope * sample.Lower + intercept), 2));

        return new TrainTestFit(slope, intercept, Mse(Train), Mse(Test));
    }
}

public sealed record TrainTestFit(double Slope, double Intercept, double TrainMse, double TestMse);

public sealed record TrainTestSaveRequest(int DurationSeconds);
