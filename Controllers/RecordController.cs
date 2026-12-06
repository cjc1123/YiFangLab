using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;
using YiFangLab.Services;

namespace YiFangLab.Controllers;

/// <summary>我的实验记录：列表筛选、单条详情、删除自己的记录。</summary>
public class RecordController(AppDbContext db) : AccountPageBase(db)
{
    private static readonly JsonSerializerOptions PrettyJsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Index(ExperimentType? type, CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;

        var filterRows = await (from record in Db.ExperimentRecords.AsNoTracking()
                                join experiment in Db.Experiments.AsNoTracking()
                                    on record.ExperimentId equals experiment.Id
                                where record.UserId == userId
                                group record by new
                                {
                                    experiment.Id,
                                    experiment.SortOrder,
                                    experiment.Type,
                                    experiment.Title
                                }
                                into grouped
                                orderby grouped.Key.SortOrder, grouped.Key.Id
                                select new
                                {
                                    grouped.Key.Type,
                                    Label = grouped.Key.Title,
                                    Count = grouped.Count()
                                })
            .ToListAsync(cancellationToken);

        var filters = filterRows
            .Select(row => new RecordTypeFilter(row.Type, row.Label, row.Count))
            .ToList();

        var total = await Db.ExperimentRecords
            .CountAsync(item => item.UserId == userId, cancellationToken);

        var query = from record in Db.ExperimentRecords.AsNoTracking()
                    join experiment in Db.Experiments.AsNoTracking()
                        on record.ExperimentId equals experiment.Id
                    where record.UserId == userId
                    select new { Record = record, experiment.Title, experiment.Type };

        if (type is not null)
        {
            var selected = type.Value;
            query = query.Where(item => item.Type == selected);
        }

        var rows = await query
            .OrderByDescending(item => item.Record.CreatedAt)
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(item => new RecordListItem(
                item.Record.Id,
                item.Title,
                item.Type,
                BuildSummary(item.Record.ResultJson),
                FormatDuration(item.Record.DurationSeconds),
                item.Record.Status,
                item.Record.CreatedAt))
            .ToList();

        return View(new RecordIndexViewModel(type, filters, items, total));
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;

        var row = await (from record in Db.ExperimentRecords.AsNoTracking()
                         join experiment in Db.Experiments.AsNoTracking()
                             on record.ExperimentId equals experiment.Id
                         where record.Id == id && record.UserId == userId
                         select new { Record = record, experiment.Title, experiment.Type })
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return NotFound();
        }

        var points = await Db.RecordPoints
            .AsNoTracking()
            .Where(point => point.RecordId == id)
            .OrderBy(point => point.Sequence)
            .Select(point => new { point.Sequence, point.X, point.Y, point.Split })
            .ToListAsync(cancellationToken);

        var model = new RecordDetailsViewModel(
            row.Record.Id,
            row.Title,
            row.Type,
            RecordTypeLabels.For(row.Type),
            ExperimentLinks.Resolve(Url, row.Type),
            FormatJson(row.Record.ParametersJson),
            FormatJson(row.Record.ResultJson),
            FormatDuration(row.Record.DurationSeconds),
            row.Record.Status,
            row.Record.CreatedAt,
            points
                .Select(point => new RecordPointItem(
                    point.Sequence,
                    point.X,
                    point.Y,
                    point.Split switch
                    {
                        SampleSplit.Training => "训练",
                        SampleSplit.Testing => "测试",
                        _ => "—"
                    }))
                .ToList());

        return View(model);
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;

        // 只能删除自己的记录：条件里同时限定 UserId，别人的记录一律当作不存在。
        var record = await Db.ExperimentRecords
            .FirstOrDefaultAsync(item => item.Id == id && item.UserId == userId, cancellationToken);
        if (record is null)
        {
            return NotFound();
        }

        // RecordPoints 的外键配置为级联删除（Data/AppDbContext.cs:125-132），
        // 删除记录时数据库会一起清掉关联的数据点。
        Db.ExperimentRecords.Remove(record);
        await Db.SaveChangesAsync(cancellationToken);

        TempData["RecordDeleted"] = "记录已删除。";
        return RedirectToAction(nameof(Index));
    }

    private static string BuildSummary(string? resultJson)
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

    private static string FormatJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return string.Empty;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            return JsonSerializer.Serialize(document.RootElement, PrettyJsonOptions);
        }
        catch (JsonException)
        {
            // 历史数据里可能有不合法的 JSON，原样展示，不因此报错。
            return json;
        }
    }

    private static string FormatDuration(int seconds)
    {
        if (seconds <= 0)
        {
            return "—";
        }

        var minutes = seconds / 60;
        var rest = seconds % 60;
        return minutes > 0
            ? $"{minutes.ToString(CultureInfo.InvariantCulture)} 分 {rest.ToString(CultureInfo.InvariantCulture)} 秒"
            : $"{rest.ToString(CultureInfo.InvariantCulture)} 秒";
    }
}
