using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using YiFangLab.Data;
using YiFangLab.Models;
using YiFangLab.Services;

namespace YiFangLab.Controllers;

/// <summary>
/// 意见反馈：登录用户提交分类、正文和可选联系方式，写入 FeedbackEntries 并记审计。
/// </summary>
public class FeedbackController(AppDbContext db) : AccountPageBase(db)
{
    [HttpGet]
    [Authorize]
    public IActionResult Index()
    {
        return View(new FeedbackFormViewModel());
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(
        [FromForm] FeedbackFormViewModel? input,
        CancellationToken cancellationToken)
    {
        // 请求没带表单体时绑定结果可能是 null，先兜一个空模型，后面统一走校验。
        input ??= new FeedbackFormViewModel();

        if (!FeedbackCategories.All.Contains(input.Category))
        {
            ModelState.AddModelError(nameof(input.Category), "请从列表里选择一个反馈分类。");
        }

        // 表单把 Body 留空时，模型绑定会把空串转成 null；先兜底再 Trim，避免空引用。
        var body = input.Body?.Trim() ?? string.Empty;

        // Required / StringLength 已经报错时不再重复提示，保证一个字段只显示一条。
        var bodyAlreadyInvalid = ModelState[nameof(input.Body)]?.Errors.Count > 0;
        if (body.Length < 5 && !bodyAlreadyInvalid)
        {
            ModelState.AddModelError(nameof(input.Body), "反馈内容至少写 5 个字，方便我们理解问题。");
        }

        if (!ModelState.IsValid)
        {
            return View(nameof(Index), input);
        }

        var contact = string.IsNullOrWhiteSpace(input.Contact) ? null : input.Contact.Trim();

        var entry = new FeedbackEntry
        {
            UserId = CurrentUserId,
            Category = input.Category,
            Body = body,
            Contact = contact,
            Status = ContentStatus.Visible,
            CreatedAt = DateTime.UtcNow
        };

        Db.FeedbackEntries.Add(entry);
        await Db.SaveChangesAsync(cancellationToken);

        // 只记录分类和字数，不把反馈正文与联系方式复制进审计日志。
        await AuditLogService.WriteAsync(
            Db,
            CurrentUserId,
            "FeedbackSubmit",
            "FeedbackEntry",
            entry.Id,
            $"提交了「{entry.Category}」反馈，正文 {body.Length} 字。",
            cancellationToken);

        TempData["FeedbackFlash"] = "反馈已提交，谢谢你的意见。";
        return RedirectToAction(nameof(Thanks));
    }

    [HttpGet]
    [Authorize]
    public IActionResult Thanks()
    {
        return View();
    }
}
