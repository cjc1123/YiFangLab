using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;
using YiFangLab.Services;

namespace YiFangLab.Controllers;

/// <summary>
/// 实验管理后台：查看四个实验的记录数和评论数，编辑标题、摘要与排序，
/// 并在草稿/已发布之间切换；发布状态变化会写入审计日志。
/// </summary>
[Authorize(Roles = "Admin")]
public class AdminExperimentController(AppDbContext db) : Controller
{
    private int? CurrentUserId => int.TryParse(
        User.FindFirstValue(ClaimTypes.NameIdentifier),
        NumberStyles.Integer,
        CultureInfo.InvariantCulture,
        out var id)
        ? id
        : null;

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var experiments = await db.Experiments
            .AsNoTracking()
            .OrderBy(item => item.SortOrder)
            .ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);

        var recordCounts = await db.ExperimentRecords
            .AsNoTracking()
            .GroupBy(item => item.ExperimentId)
            .Select(group => new { ExperimentId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.ExperimentId, item => item.Count, cancellationToken);

        var commentCounts = await db.ExperimentComments
            .AsNoTracking()
            .Where(item => item.Status == ContentStatus.Visible)
            .GroupBy(item => item.ExperimentId)
            .Select(group => new { ExperimentId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.ExperimentId, item => item.Count, cancellationToken);

        var rows = experiments
            .Select(item => new AdminExperimentRow(
                item.Id,
                item.Title,
                item.Type,
                RecordTypeLabels.For(item.Type),
                item.SortOrder,
                item.Status,
                recordCounts.GetValueOrDefault(item.Id),
                commentCounts.GetValueOrDefault(item.Id),
                item.CreatedAt))
            .ToList();

        return View(new AdminExperimentIndexViewModel(
            rows,
            rows.Sum(item => item.RecordCount),
            rows.Sum(item => item.CommentCount)));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var experiment = await db.Experiments
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

        if (experiment is null)
        {
            return NotFound();
        }

        var recordCount = await db.ExperimentRecords
            .AsNoTracking()
            .CountAsync(item => item.ExperimentId == id, cancellationToken);

        return View(new AdminExperimentEditViewModel
        {
            Id = experiment.Id,
            Title = experiment.Title,
            Summary = experiment.Summary,
            SortOrder = experiment.SortOrder,
            Status = experiment.Status,
            Type = experiment.Type,
            TypeLabel = RecordTypeLabels.For(experiment.Type),
            RecordCount = recordCount
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        AdminExperimentEditViewModel input,
        CancellationToken cancellationToken)
    {
        var experiment = await db.Experiments
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

        if (experiment is null)
        {
            return NotFound();
        }

        input.Id = id;
        input.Type = experiment.Type;
        input.TypeLabel = RecordTypeLabels.For(experiment.Type);
        input.RecordCount = await db.ExperimentRecords
            .AsNoTracking()
            .CountAsync(item => item.ExperimentId == id, cancellationToken);

        if (!ModelState.IsValid)
        {
            return View(input);
        }

        var previousStatus = experiment.Status;
        experiment.Title = input.Title.Trim();
        experiment.Summary = string.IsNullOrWhiteSpace(input.Summary) ? null : input.Summary!.Trim();
        experiment.SortOrder = input.SortOrder;
        experiment.Status = input.Status;

        if (previousStatus != experiment.Status)
        {
            await AuditLogService.WriteAsync(
                db,
                CurrentUserId,
                experiment.Status == PublishStatus.Published ? "发布实验" : "撤回实验发布",
                "Experiment",
                experiment.Id,
                $"实验「{experiment.Title}」的状态由{StatusLabel(previousStatus)}改为{StatusLabel(experiment.Status)}。",
                cancellationToken);
        }
        else
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        TempData["AdminExperimentFlash"] = "实验信息已保存。";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TogglePublish(int id, CancellationToken cancellationToken)
    {
        var experiment = await db.Experiments
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

        if (experiment is null)
        {
            return NotFound();
        }

        var previousStatus = experiment.Status;
        experiment.Status = previousStatus == PublishStatus.Published
            ? PublishStatus.Draft
            : PublishStatus.Published;

        var action = experiment.Status == PublishStatus.Published ? "发布实验" : "撤回实验发布";
        await AuditLogService.WriteAsync(
            db,
            CurrentUserId,
            action,
            "Experiment",
            experiment.Id,
            $"实验「{experiment.Title}」的状态由{StatusLabel(previousStatus)}改为{StatusLabel(experiment.Status)}。",
            cancellationToken);

        TempData["AdminExperimentFlash"] =
            $"{action}成功：实验「{experiment.Title}」现在是{StatusLabel(experiment.Status)}。";
        return RedirectToAction(nameof(Index));
    }

    private static string StatusLabel(PublishStatus status) =>
        status == PublishStatus.Published ? "已发布" : "草稿";
}
