using YiFangLab.Models;

namespace YiFangLab.Services;

public static class DatasetScatterBuilder
{
    private const double Left = 56;
    private const double Right = 704;
    private const double Top = 16;
    private const double Bottom = 376;

    public static DatasetScatter Build(IReadOnlyList<LinearFitSample> samples)
    {
        var maxX = Math.Max(1, Math.Ceiling(samples.Max(sample => sample.Lower)) + 2);
        var maxY = Math.Max(1, Math.Ceiling(samples.Max(sample => sample.Upper)) + 2);

        double MapX(double value) => Left + value / maxX * (Right - Left);
        double MapY(double value) => Bottom - value / maxY * (Bottom - Top);

        var dots = samples
            .GroupBy(sample => (sample.Lower, sample.Upper))
            .Select(group => new ScatterDot(
                Math.Round(MapX(group.Key.Lower), 2),
                Math.Round(MapY(group.Key.Upper), 2),
                Math.Round(Math.Min(9, 2 + Math.Log2(group.Count()) * 0.9), 2),
                $"{group.Count()} 条记录：{group.Key.Lower:0.##}–{group.Key.Upper:0.##} g"))
            .ToList();

        var xTicks = new List<ScatterTick>();
        for (var value = 0; value <= maxX; value += 5)
        {
            xTicks.Add(new ScatterTick(Math.Round(MapX(value), 2), value.ToString()));
        }

        var yTicks = new List<ScatterTick>();
        for (var value = 0; value <= maxY; value += 10)
        {
            yTicks.Add(new ScatterTick(Math.Round(MapY(value), 2), value.ToString()));
        }

        return new DatasetScatter(Left, Top, Right, Bottom, dots, xTicks, yTicks);
    }
}