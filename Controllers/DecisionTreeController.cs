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
/// 实验三「辛味药材小树」：只按四气评分是否超过阈值判辛味。
/// 页面只负责显示与拖滑块，准确率、基线和混淆矩阵全部在这里用 591 条样本重算。
/// </summary>
public class DecisionTreeController(
    AppDbContext db,
    PungencyDatasetReader reader) : Controller
{
    private const double MinThreshold = -2;
    private const double MaxThreshold = 2;
    private const double Step = 0.25;
    private const double DefaultThreshold = 1;

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var dataset = await TryReadAsync(cancellationToken);
        if (dataset is null)
        {
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return View("Unavailable");
        }

        return View(BuildIndexModel(dataset));
    }

    /// <summary>匿名也能调用：只返回服务端重算的指标，不写库。</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Evaluate(
        [FromBody] DecisionTreeEvaluateRequest request,
        CancellationToken cancellationToken)
    {
        if (!IsThresholdValid(request?.Threshold))
        {
            return BadRequest(new { ok = false, message = "阈值无效，请重新拖动滑块。" });
        }

        var dataset = await TryReadAsync(cancellationToken);
        if (dataset is null)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new { ok = false, message = "实验数据暂时不可用，请稍后再试。" });
        }

        var threshold = Math.Round(request!.Threshold * 4, MidpointRounding.AwayFromZero) / 4;
        var evaluation = EvaluateDataset(dataset, threshold);

        return Json(new
        {
            ok = true,
            threshold,
            n = dataset.Samples.Length,
            accuracy = evaluation.Accuracy,
            baseline = evaluation.Baseline,
            correct = evaluation.Tp + evaluation.Tn,
            tp = evaluation.Tp,
            fp = evaluation.Fp,
            tn = evaluation.Tn,
            fn = evaluation.Fn
        });
    }

    /// <summary>保存前必须登录；参数与结果都由服务端重算后写入 ExperimentRecords。</summary>
    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveRecord(
        [FromBody] DecisionTreeEvaluateRequest request,
        CancellationToken cancellationToken)
    {
        if (!IsThresholdValid(request?.Threshold))
        {
            return BadRequest(new { ok = false, message = "阈值无效，请重新拖动滑块。" });
        }

        var dataset = await TryReadAsync(cancellationToken);
        if (dataset is null)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new { ok = false, message = "实验数据暂时不可用，请稍后再试。" });
        }

        var threshold = Math.Round(request!.Threshold * 4, MidpointRounding.AwayFromZero) / 4;
        var evaluation = EvaluateDataset(dataset, threshold);

        var experiment = await db.Experiments
            .AsNoTracking()
            .FirstOrDefaultAsync(
                item => item.Type == ExperimentType.DecisionTreeSingleFeature,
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
                new DecisionTreeParameters(threshold),
                JsonSerializerOptions.Web),
            ResultJson = JsonSerializer.Serialize(
                new DecisionTreeResult(
                    evaluation.Accuracy,
                    evaluation.Baseline,
                    evaluation.Tp,
                    evaluation.Fp,
                    evaluation.Tn,
                    evaluation.Fn,
                    threshold),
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
                                && experiment.Type == ExperimentType.DecisionTreeSingleFeature
                          orderby record.CreatedAt descending
                          select record)
            .Take(50)
            .ToListAsync(cancellationToken);

        var summaries = rows
            .Select(record => new DecisionTreeRecordRow(
                record.Id,
                record.CreatedAt,
                Deserialize<DecisionTreeParameters>(record.ParametersJson),
                Deserialize<DecisionTreeResult>(record.ResultJson)))
            .ToList();

        return View(summaries);
    }

    private static DecisionTreeIndexViewModel BuildIndexModel(PungencyDataset dataset)
    {
        var samples = dataset.Samples;
        var positive = samples.Count(sample => sample.IsPungent == 1);
        var negative = samples.Length - positive;

        var levels = samples
            .GroupBy(sample => sample.QiScore)
            .OrderBy(group => group.Key)
            .Select(group => new DecisionTreeLevel(
                group.Key,
                QiName(group.Key),
                group.Count()))
            .ToList();

        var officialThreshold = dataset.Official is { Threshold: > 0 } official
            ? official.Threshold
            : 0.25;
        var officialConfusion = DecisionTreeEvaluator.Count(samples, officialThreshold);
        var officialAccuracy = DecisionTreeEvaluator.Accuracy(
            officialConfusion.Tp,
            officialConfusion.Tn,
            samples.Length);

        var baseline = DecisionTreeEvaluator.Baseline(samples);

        var rows = samples
            .Select(sample => new DecisionTreeSampleRow(
                sample.EntryId,
                sample.Name,
                sample.QiScore,
                QiName(sample.QiScore),
                sample.IsPungent == 1,
                sample.SourceUrl))
            .ToList();

        return new DecisionTreeIndexViewModel(
            samples.Length,
            positive,
            negative,
            officialThreshold,
            officialAccuracy,
            baseline,
            new PungencyConfusion(
                officialConfusion.Tn,
                officialConfusion.Fp,
                officialConfusion.Fn,
                officialConfusion.Tp),
            MinThreshold,
            MaxThreshold,
            Step,
            DefaultThreshold,
            levels,
            rows,
            dataset.Scope);
    }

    private static (
        double Accuracy,
        double Baseline,
        int Tp,
        int Fp,
        int Tn,
        int Fn) EvaluateDataset(PungencyDataset dataset, double threshold)
    {
        var (tp, fp, tn, fn) = DecisionTreeEvaluator.Count(dataset.Samples, threshold);
        var total = dataset.Samples.Length;

        return (
            DecisionTreeEvaluator.Accuracy(tp, tn, total),
            DecisionTreeEvaluator.Baseline(dataset.Samples),
            tp,
            fp,
            tn,
            fn);
    }

    private static bool IsThresholdValid(double? threshold) =>
        threshold is { } value
        && double.IsFinite(value)
        && value >= MinThreshold
        && value <= MaxThreshold
        && Math.Abs(value * 4 - Math.Round(value * 4, MidpointRounding.AwayFromZero)) < 1e-6;

    private static string QiName(double score) => score switch
    {
        -2 => "寒",
        -1 => "凉、微寒",
        0 => "平",
        0.5 => "微温",
        1 => "温",
        2 => "热",
        _ => score.ToString("0.##", CultureInfo.InvariantCulture)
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

    private async Task<PungencyDataset?> TryReadAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await reader.ReadAsync(cancellationToken);
        }
        catch (Exception exception)
            when (exception is FileNotFoundException or InvalidDataException or JsonException)
        {
            return null;
        }
    }

    private int CurrentUserId => int.Parse(
        User.FindFirstValue(ClaimTypes.NameIdentifier)!,
        CultureInfo.InvariantCulture);
}
