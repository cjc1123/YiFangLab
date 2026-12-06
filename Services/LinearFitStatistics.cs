using YiFangLab.Models;

namespace YiFangLab.Services;

public static class LinearFitStatistics
{
    public static DatasetStatistics Compute(IReadOnlyList<LinearFitSample> samples)
    {
        if (samples.Count == 0)
        {
            throw new ArgumentException("The dataset must contain at least one sample.", nameof(samples));
        }

        var lower = samples.Select(sample => sample.Lower).OrderBy(value => value).ToArray();
        var upper = samples.Select(sample => sample.Upper).OrderBy(value => value).ToArray();
        var meanLower = lower.Average();
        var meanUpper = upper.Average();

        var covariance = 0d;
        var varianceLower = 0d;
        var varianceUpper = 0d;
        foreach (var sample in samples)
        {
            var deltaLower = sample.Lower - meanLower;
            var deltaUpper = sample.Upper - meanUpper;
            covariance += deltaLower * deltaUpper;
            varianceLower += deltaLower * deltaLower;
            varianceUpper += deltaUpper * deltaUpper;
        }

        var pearson = varianceLower <= 0 || varianceUpper <= 0
            ? 0
            : covariance / Math.Sqrt(varianceLower * varianceUpper);

        return new DatasetStatistics(
            samples.Count,
            lower[0],
            meanLower,
            Median(lower),
            lower[^1],
            upper[0],
            meanUpper,
            Median(upper),
            upper[^1],
            pearson,
            pearson * pearson,
            samples.Select(sample => (sample.Lower, sample.Upper)).Distinct().Count());
    }

    private static double Median(double[] sorted)
    {
        var middle = sorted.Length / 2;
        return sorted.Length % 2 == 1
            ? sorted[middle]
            : (sorted[middle - 1] + sorted[middle]) / 2;
    }
}