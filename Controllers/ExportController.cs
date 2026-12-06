using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;

namespace YiFangLab.Controllers;

/// <summary>
/// 数据导出：把当前用户自己的实验记录和笔记导出为 CSV，文件带 UTF-8 BOM，Excel 直接打开不乱码。
/// </summary>
public class ExportController(AppDbContext db) : AccountPageBase(db)
{
    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;

        var recordCount = await Db.ExperimentRecords
            .AsNoTracking()
            .CountAsync(item => item.UserId == userId, cancellationToken);

        var noteCount = await Db.ExperimentNotes
            .AsNoTracking()
            .CountAsync(
                item => item.AuthorId == userId && item.Status == ContentStatus.Visible,
                cancellationToken);

        var lastRecordAt = await Db.ExperimentRecords
            .AsNoTracking()
            .Where(item => item.UserId == userId)
            .OrderByDescending(item => item.CreatedAt)
            .Select(item => (DateTime?)item.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        return View(new ExportIndexViewModel(
            recordCount,
            noteCount,
            lastRecordAt is DateTime value ? ToLocal(value) : (DateTime?)null));
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Records(CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;

        var rows = await (from record in Db.ExperimentRecords.AsNoTracking()
                          join experiment in Db.Experiments.AsNoTracking()
                              on record.ExperimentId equals experiment.Id
                          where record.UserId == userId
                          orderby record.CreatedAt descending, record.Id descending
                          select new
                          {
                              record.Id,
                              experiment.Title,
                              experiment.Type,
                              record.Status,
                              record.DurationSeconds,
                              record.CreatedAt,
                              record.ParametersJson,
                              record.ResultJson
                          })
            .ToListAsync(cancellationToken);

        var builder = new StringBuilder();
        builder.AppendLine("记录编号,实验,实验类型,状态,用时（秒）,保存时间,参数 JSON,结果 JSON");

        foreach (var row in rows)
        {
            builder
                .Append(row.Id.ToString(CultureInfo.InvariantCulture))
                .Append(',')
                .Append(Csv(row.Title))
                .Append(',')
                .Append(Csv(RecordTypeLabels.For(row.Type)))
                .Append(',')
                .Append(Csv(row.Status == RecordStatus.Completed ? "已完成" : "进行中"))
                .Append(',')
                .Append(row.DurationSeconds.ToString(CultureInfo.InvariantCulture))
                .Append(',')
                .Append(Csv(ToLocal(row.CreatedAt).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)))
                .Append(',')
                .Append(Csv(row.ParametersJson))
                .Append(',')
                .Append(Csv(row.ResultJson))
                .AppendLine();
        }

        var fileName = $"yifanglab-records-{DateTime.Now:yyyyMMdd}.csv";
        return File(ToCsvBytes(builder.ToString()), "text/csv; charset=utf-8", fileName);
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Notes(CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;

        var rows = await (from note in Db.ExperimentNotes.AsNoTracking()
                          join experiment in Db.Experiments.AsNoTracking()
                              on note.ExperimentId equals experiment.Id
                          where note.AuthorId == userId && note.Status == ContentStatus.Visible
                          orderby note.UpdatedAt descending, note.Id descending
                          select new
                          {
                              note.Id,
                              note.Title,
                              note.Summary,
                              note.Body,
                              note.Visibility,
                              note.CreatedAt,
                              note.UpdatedAt,
                              ExperimentTitle = experiment.Title
                          })
            .ToListAsync(cancellationToken);

        var builder = new StringBuilder();
        builder.AppendLine("笔记编号,标题,所属实验,可见性,创建时间,更新时间,摘要,正文");

        foreach (var row in rows)
        {
            builder
                .Append(row.Id.ToString(CultureInfo.InvariantCulture))
                .Append(',')
                .Append(Csv(row.Title))
                .Append(',')
                .Append(Csv(row.ExperimentTitle))
                .Append(',')
                .Append(Csv(row.Visibility == NoteVisibility.Public ? "公开" : "私有"))
                .Append(',')
                .Append(Csv(ToLocal(row.CreatedAt).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)))
                .Append(',')
                .Append(Csv(ToLocal(row.UpdatedAt).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)))
                .Append(',')
                .Append(Csv(row.Summary))
                .Append(',')
                .Append(Csv(row.Body))
                .AppendLine();
        }

        var fileName = $"yifanglab-notes-{DateTime.Now:yyyyMMdd}.csv";
        return File(ToCsvBytes(builder.ToString()), "text/csv; charset=utf-8", fileName);
    }

    private static string Csv(string? value)
    {
        var text = value ?? string.Empty;
        return "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }

    private static byte[] ToCsvBytes(string content)
    {
        var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        var preamble = encoding.GetPreamble();
        var body = encoding.GetBytes(content);
        var result = new byte[preamble.Length + body.Length];
        preamble.CopyTo(result, 0);
        body.CopyTo(result, preamble.Length);
        return result;
    }

    private static DateTime ToLocal(DateTime value) => value.Kind switch
    {
        DateTimeKind.Local => value,
        DateTimeKind.Utc => value.ToLocalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc).ToLocalTime()
    };
}
