using System.Globalization;
using System.Text.Json;
using YiFangLab.Models;

namespace YiFangLab.Services;

public static class RecordSummaryFactory
{
    public static RecordSummary Create(ExperimentRecord record, string experimentTitle)
    {
        var parameters = Deserialize<LinearFitParameters>(record.ParametersJson);
        var result = Deserialize<LinearFitResult>(record.ResultJson);

        return new RecordSummary(
            record.Id,
            experimentTitle,
            parameters is null ? "—" : FormatEquation(parameters),
            result?.MeanSquaredError ?? double.NaN,
            result?.RSquared ?? double.NaN,
            record.CreatedAt);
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