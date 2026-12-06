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
        [FromForm] FeedbackFormViewModel input,
        CancellationToken cancellationToken)
    {
        if (!FeedbackCategories.All.Contains(input.Category))
        {
            ModelState.AddModelError(nameof(input.Category), "请从列表里选择一个反馈分类。");
        }

        var body = input.Body.Trim();
        if (body.Length < 5)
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
