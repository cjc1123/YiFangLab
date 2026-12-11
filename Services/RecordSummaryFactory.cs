using System.Globalization;
using System.Text.Json;
using YiFangLab.Models;

namespace YiFangLab.Services;

public static class RecordSummaryFactory
{
    public static RecordSummary Create(ExperimentRecord record, string experimentTitle)
    {
        var parameters = Deserialize<LinearFitParameters>(record.ParametersJson);
        var (meanSquaredError, rSquared) = ReadLinearMetrics(record.ResultJson);
        var hasLinearMetrics = meanSquaredError is not null && rSquared is not null;

        return new RecordSummary(
            record.Id,
            experimentTitle,
            hasLinearMetrics && parameters is not null ? FormatEquation(parameters) : "—",
            meanSquaredError ?? double.NaN,
            rSquared ?? double.NaN,
            CreateSummaryText(record.ResultJson),
            record.CreatedAt);
    }

    /// <summary>
    /// 只有结果 JSON 真正带 meanSquaredError / rSquared 的记录才算线性指标。
    /// 决策树结果没有这两个字段，直接反序列化成 LinearFitResult 会得到 0，不能据此判断。
    /// </summary>
    private static (double? MeanSquaredError, double? RSquared) ReadLinearMetrics(string? resultJson)
    {
        if (string.IsNullOrWhiteSpace(resultJson))
        {
            return (null, null);
        }

        try
        {
            using var document = JsonDocument.Parse(resultJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return (null, null);
            }

            var root = document.RootElement;
            return (
                TryGetNumber(root, "meanSquaredError", out var meanSquaredError) ? meanSquaredError : null,
                TryGetNumber(root, "rSquared", out var rSquared) ? rSquared : null);
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }

    /// <summary>
    /// 按结果 JSON 里的字段给出一条与实验类型匹配的摘要：
    /// 决策树显示准确率，线性实验显示各自的误差指标。
    /// </summary>
    public static string CreateSummaryText(string? resultJson)
    {
        if (string.IsNullOrWhiteSpace(resultJson))
        {
            return "—";
        }

        try
        {
            using var document = JsonDocument.Parse(resultJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return "—";
            }

            var root = document.RootElement;

            if (TryGetNumber(root, "singleAccuracy", out var singleAccuracy) &&
                TryGetNumber(root, "doubleAccuracy", out var doubleAccuracy))
            {
                return FormattableString.Invariant(
                    $"一层 {singleAccuracy * 100:0.0}% · 两层 {doubleAccuracy * 100:0.0}%");
            }

            if (TryGetNumber(root, "accuracy", out var accuracy))
            {
                var text = FormattableString.Invariant($"准确率 {accuracy * 100:0.0}%");
                return TryGetNumber(root, "baseline", out var baseline)
                    ? FormattableString.Invariant($"{text} · 基线 {baseline * 100:0.0}%")
                    : text;
            }

            if (TryGetNumber(root, "trainMse", out var trainMse) &&
                TryGetNumber(root, "testMse", out var testMse))
            {
                return FormattableString.Invariant($"训练集 MSE {trainMse:0.000} · 测试集 MSE {testMse:0.000}");
            }

            if (TryGetNumber(root, "meanSquaredError", out var meanSquaredError) &&
                TryGetNumber(root, "rSquared", out var rSquared))
            {
                return FormattableString.Invariant($"MSE {meanSquaredError:0.###} · R² {rSquared:0.###}");
            }

            return "—";
        }
        catch (JsonException)
        {
            return "—";
        }
    }

    private static bool TryGetNumber(JsonElement element, string name, out double value)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase) &&
                property.Value.ValueKind == JsonValueKind.Number &&
                property.Value.TryGetDouble(out value))
            {
                return true;
            }
        }

        value = 0;
        return false;
    }

    private static T? Deserialize<T>(string? json) where T : class
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(json, JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string FormatEquation(LinearFitParameters parameters)
    {
        var sign = parameters.Intercept < 0 ? "−" : "+";
        return string.Create(
            CultureInfo.InvariantCulture,
            $"ŷ = {parameters.Slope:F2}x {sign} {Math.Abs(parameters.Intercept):F2}");
    }
}
