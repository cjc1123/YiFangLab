using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;
using YiFangLab.Services;

namespace YiFangLab.Controllers;

/// <summary>
/// 实验四「多一层会更好吗」：在实验三的一层树“辛味”叶子上再按剂量上限分一次。
/// 一层准确率取数据文件 official.accuracy；两层准确率由服务端在 591 条样本上按用户选的剂量阈值重算。
/// </summary>
public class TreeDepthController(AppDbContext db, PungencyDatasetReader reader) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var dataset = await ReadDatasetAsync(cancellationToken);
        if (dataset is null)
        {
            return Unavailable();
        }

        var official = dataset.Official;
        var depth2 = dataset.Depth2;
        var rightBranchUppers = dataset.Samples
            .Where(sample => sample.QiScore > TreeDepthEvaluator.QiThreshold)
            .Select(sample => sample.Upper)
            .OrderBy(upper => upper)
            .ToList();

        var samples = dataset.Samples
            .Select(sample => new TreeDepthSampleRow(
                sample.EntryId,
                sample.Name,
                sample.QiScore,
                QiName(sample.QiScore),
                sample.IsPungent == 1,
                sample.Upper,
                sample.SourceUrl))
            .ToList();

        var stepCount = (int)Math.Round((TreeDepthEvaluator.MaxDose - TreeDepthEvaluator.MinDose)
            / TreeDepthEvaluator.DoseStep);
        var accuracyCurve = Enumerable.Range(0, stepCount + 1)
            .Select(step => TreeDepthEvaluator.MinDose + step * TreeDepthEvaluator.DoseStep)
            .Select(dose => new TreeDepthAccuracyPoint(dose, Evaluate(dataset, dose).Double.Accuracy))
            .ToArray();

        var model = new TreeDepthIndexViewModel(
            official.N,
            official.Positive,
            official.Negative,
            TreeDepthEvaluator.QiThreshold,
            official.Accuracy,
            official.Confusion,
            official.Baseline,
            TreeDepthEvaluator.MinDose,
            TreeDepthEvaluator.MaxDose,
            TreeDepthEvaluator.DoseStep,
            TreeDepthEvaluator.DefaultDose,
            depth2?.DoseThreshold ?? 0,
            depth2?.Accuracy ?? 0,
            depth2 is not null,
            official.N - rightBranchUppers.Count,
            rightBranchUppers.Count,
            rightBranchUppers,
            accuracyCurve,
            samples,
            dataset.Scope);

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Compare(
        [FromBody] TreeDepthCompareRequest request,
        CancellationToken cancellationToken)
    {
        if (request is null || !IsValidDose(request.DoseThreshold))
        {
            return BadRequest(new { ok = false, message = "剂量阈值无效，请重新拖动滑块。" });
        }

        var dataset = await ReadDatasetAsync(cancellationToken);
        if (dataset is null)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { ok = false, message = "辛味数据暂时读不出来，请稍后再试。" });
        }

        var evaluation = Evaluate(dataset, request.DoseThreshold);
        var right = CountRightLeaf(dataset.Samples);

        return Json(new
        {
            ok = true,
            doseThreshold = request.DoseThreshold,
            n = dataset.Official.N,
            baseline = dataset.Official.Baseline,
            single = new
            {
                accuracy = evaluation.Single.Accuracy,
                tp = evaluation.Single.Tp,
                fp = evaluation.Single.Fp,
                tn = evaluation.Single.Tn,
                fn = evaluation.Single.Fn
            },
            @double = new
            {
                accuracy = evaluation.Double.Accuracy,
                tp = evaluation.Double.Tp,
                fp = evaluation.Double.Fp,
                tn = evaluation.Double.Tn,
                fn = evaluation.Double.Fn
            },
            leaves = new
            {
                right,
                left = evaluation.LeftLeaf,
                kept = evaluation.KeptLeaf,
                flipped = evaluation.FlippedLeaf
            },
            diff = evaluation.Diff,
            band = evaluation.Band,
            official = new
            {
                doubleAccuracy = dataset.Depth2?.Accuracy ?? 0,
                doseThreshold = dataset.Depth2?.DoseThreshold ?? 0
            }
        });
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveRecord(
        [FromBody] TreeDepthCompareRequest request,
        CancellationToken cancellationToken)
    {
        if (request is null || !IsValidDose(request.DoseThreshold))
        {
            return BadRequest(new { ok = false, message = "剂量阈值无效，请重新拖动滑块。" });
        }

        var dataset = await ReadDatasetAsync(cancellationToken);
        if (dataset is null)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { ok = false, message = "辛味数据暂时读不出来，请稍后再试。" });
        }

        var evaluation = Evaluate(dataset, request.DoseThreshold);

        var experiment = await db.Experiments
            .AsNoTracking()
            .FirstOrDefaultAsync(
                item => item.Type == ExperimentType.DecisionTreeTwoFeatures,
                cancellationToken);
        if (experiment is null)
        {
            return Problem("实验尚未初始化，请先运行数据库种子。");
        }

        var record = new ExperimentRecord
        {
            ExperimentId = experiment.Id,
            UserId = CurrentUserId,
            ParametersJson = JsonSerializer.Serialize(
                new TreeDepthParameters(request.DoseThreshold, TreeDepthParameters.PungentBranchV2),
                JsonSerializerOptions.Web),
            ResultJson = JsonSerializer.Serialize(
                new TreeDepthResult(
                    request.DoseThreshold,
                    evaluation.Single.Accuracy,
                    evaluation.Double.Accuracy,
                    dataset.Official.Baseline,
                    evaluation.Double.Tp,
                    evaluation.Double.Fp,
                    evaluation.Double.Tn,
                    evaluation.Double.Fn,
                    evaluation.Band),
                JsonSerializerOptions.Web),
            DurationSeconds = Math.Clamp(request.DurationSeconds, 0, 86400),
            Status = RecordStatus.Completed
        };

        db.ExperimentRecords.Add(record);
        await db.SaveChangesAsync(cancellationToken);

        return Json(new { ok = true, recordId = record.Id });
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> History(CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        var rows = await (from record in db.ExperimentRecords.AsNoTracking()
                          join experiment in db.Experiments.AsNoTracking()
                              on record.ExperimentId equals experiment.Id
                          where record.UserId == userId
                                && experiment.Type == ExperimentType.DecisionTreeTwoFeatures
                          orderby record.CreatedAt descending
                          select record)
            .Take(50)
            .ToListAsync(cancellationToken);

        var summaries = rows
            .Select(record => new TreeDepthRecordRow(
                record.Id,
                record.CreatedAt,
                Deserialize<TreeDepthParameters>(record.ParametersJson),
                Deserialize<TreeDepthResult>(record.ResultJson)))
            .ToList();

        return View(summaries);
    }

    private int CurrentUserId => int.Parse(
        User.FindFirstValue(ClaimTypes.NameIdentifier)!,
        CultureInfo.InvariantCulture);

    private async Task<PungencyDataset?> ReadDatasetAsync(CancellationToken cancellationToken)
    {
        try
        {
            var dataset = await reader.ReadAsync(cancellationToken);
            return dataset.Official is null || dataset.Samples is null ? null : dataset;
        }
        catch (Exception exception) when (
            exception is FileNotFoundException or InvalidDataException or JsonException)
        {
            return null;
        }
    }

    private IActionResult Unavailable()
    {
        Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        return View("Unavailable");
    }

    private static TreeDepthEvaluation Evaluate(PungencyDataset dataset, double doseThreshold)
        => TreeDepthEvaluator.Evaluate(
            dataset.Samples,
            TreeDepthEvaluator.QiThreshold,
            doseThreshold,
            dataset.Official.Accuracy,
            dataset.Official.Confusion,
            dataset.Official.Baseline);

    private static TreeDepthLeaf CountRightLeaf(IReadOnlyList<PungencySample> samples)
    {
        var pungent = samples.Count(
            sample => sample.QiScore > TreeDepthEvaluator.QiThreshold && sample.IsPungent == 1);
        var notPungent = samples.Count(
            sample => sample.QiScore > TreeDepthEvaluator.QiThreshold && sample.IsPungent != 1);
        return new TreeDepthLeaf(pungent + notPungent, pungent, notPungent);
    }

    private static bool IsValidDose(double doseThreshold)
    {
        if (!double.IsFinite(doseThreshold))
        {
            return false;
        }

        if (doseThreshold < TreeDepthEvaluator.MinDose || doseThreshold > TreeDepthEvaluator.MaxDose)
        {
            return false;
        }

        var steps = doseThreshold / TreeDepthEvaluator.DoseStep;
        return Math.Abs(steps - Math.Round(steps)) < 1e-6;
    }

    private static string QiName(double score) => score switch
    {
        -2 => "寒",
        -1 => "凉、微寒",
        0 => "平",
        0.5 => "微温",
        1 => "温",
        2 => "热",
        _ => "—"
    };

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
}
