using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;
using YiFangLab.Services;

namespace YiFangLab.Controllers;

/// <summary>
/// 知识小测：公开浏览题目，登录后提交答案、查看单次结果和历史。
/// 评分只在服务端做，前端提交的选项会被重新对齐到题库。
/// </summary>
public class QuizController(AppDbContext db) : AccountPageBase(db)
{
    [HttpGet]
    public IActionResult Index()
    {
        var questions = QuizBank.Questions
            .Select(question => new QuizIndexQuestion(
                question.Id,
                question.ExperimentLabel,
                question.Prompt,
                question.Options))
            .ToList();

        return View(new QuizIndexViewModel(questions, User.Identity?.IsAuthenticated == true));
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(
        [FromForm] QuizAnswerInput input,
        CancellationToken cancellationToken)
    {
        var answers = new Dictionary<int, int?>();
        var reviews = new List<QuizReviewItem>();

        foreach (var question in QuizBank.Questions)
        {
            var raw = input.For(question.Id);
            int? selected = raw is int value && value >= 0 && value < question.Options.Count
                ? value
                : null;

            answers[question.Id] = selected;
            reviews.Add(new QuizReviewItem(
                question.Id,
                question.Prompt,
                question.Options,
                selected,
                question.CorrectIndex,
                selected == question.CorrectIndex,
                question.Explanation));
        }

        var score = reviews.Count(item => item.IsCorrect);

        // 数据库重置或账号被删后，旧 Cookie 可能还指向不存在的用户；
        // 这里再核对一次，避免插入 QuizAttempts 时撞外键约束。
        if (!await Db.Users.AnyAsync(
                item => item.Id == CurrentUserId && item.Status == AccountStatus.Active,
                cancellationToken))
        {
            return Unauthorized(new { ok = false, message = "登录状态已失效，请重新登录。" });
        }

        var attempt = new QuizAttempt
        {
            UserId = CurrentUserId,
            Score = score,
            Total = reviews.Count,
            AnswersJson = JsonSerializer.Serialize(answers),
            CreatedAt = DateTime.UtcNow
        };

        Db.QuizAttempts.Add(attempt);
        await Db.SaveChangesAsync(cancellationToken);

        if (IsAjaxRequest)
        {
            return Json(new
            {
                ok = true,
                attemptId = attempt.Id,
                score,
                total = attempt.Total,
                message = $"已提交：答对 {score} / {attempt.Total} 题。",
                questions = reviews.Select(item => new
                {
                    id = item.Id,
                    selected = item.SelectedIndex,
                    correct = item.CorrectIndex,
                    isCorrect = item.IsCorrect,
                    explanation = item.Explanation
                })
            });
        }

        return RedirectToAction(nameof(Result), new { id = attempt.Id });
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Result(int id, CancellationToken cancellationToken)
    {
        var attempt = await Db.QuizAttempts
            .AsNoTracking()
            .FirstOrDefaultAsync(
                item => item.Id == id && item.UserId == CurrentUserId,
                cancellationToken);

        if (attempt is null)
        {
            return NotFound();
        }

        Dictionary<int, int?>? answers = null;
        if (!string.IsNullOrWhiteSpace(attempt.AnswersJson))
        {
            try
            {
                answers = JsonSerializer.Deserialize<Dictionary<int, int?>>(attempt.AnswersJson);
            }
            catch (JsonException)
            {
                answers = null;
            }
        }

        var reviews = QuizBank.Questions
            .Select(question =>
            {
                int? selected = null;
                if (answers is not null &&
                    answers.TryGetValue(question.Id, out var saved) &&
                    saved is int value &&
                    value >= 0 &&
                    value < question.Options.Count)
                {
                    selected = value;
                }

                return new QuizReviewItem(
                    question.Id,
                    question.Prompt,
                    question.Options,
                    selected,
                    question.CorrectIndex,
                    selected == question.CorrectIndex,
                    question.Explanation);
            })
            .ToList();

        return View(new QuizResultViewModel(
            attempt.Id,
            attempt.Score,
            attempt.Total,
            ToLocal(attempt.CreatedAt),
            reviews));
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> History(CancellationToken cancellationToken)
    {
        var attempts = await Db.QuizAttempts
            .AsNoTracking()
            .Where(item => item.UserId == CurrentUserId)
            .OrderByDescending(item => item.CreatedAt)
            .ThenByDescending(item => item.Id)
            .Take(50)
            .Select(item => new { item.Id, item.Score, item.Total, item.CreatedAt })
            .ToListAsync(cancellationToken);

        var rows = attempts
            .Select(item => new QuizHistoryItem(
                item.Id,
                item.Score,
                item.Total,
                ToLocal(item.CreatedAt)))
            .ToList();

        return View(new QuizHistoryViewModel(rows));
    }

    private bool IsAjaxRequest =>
        string.Equals(
            Request.Headers["X-Requested-With"].ToString(),
            "XMLHttpRequest",
            StringComparison.OrdinalIgnoreCase);

    /// <summary>数据库里存的是 UTC；SQL Server 取出的 DateTime 常为 Unspecified，这里按 UTC 解释成服务器本地时间。</summary>
    private static DateTime ToLocal(DateTime value) => value.Kind switch
    {
        DateTimeKind.Local => value,
        DateTimeKind.Utc => value.ToLocalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc).ToLocalTime()
    };
}
