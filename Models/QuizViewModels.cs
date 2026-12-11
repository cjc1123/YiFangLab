namespace YiFangLab.Models;

/// <summary>小测页面上的一道题，解析在提交后由接口返回。</summary>
public sealed record QuizIndexQuestion(
    int Id,
    string ExperimentLabel,
    string Prompt,
    IReadOnlyList<string> Options);

public sealed record QuizIndexViewModel(
    IReadOnlyList<QuizIndexQuestion> Questions,
    bool IsAuthenticated,
    int Version);

/// <summary>
/// 提交表单的六个答案，字段名与页面上的单选组一致（Q1…Q6）。
/// 题库固定六题；控制器会再把越界或缺失的答案当成未作答。
/// </summary>
public sealed class QuizAnswerInput
{
    public int? Version { get; set; }

    public int? Q1 { get; set; }

    public int? Q2 { get; set; }

    public int? Q3 { get; set; }

    public int? Q4 { get; set; }

    public int? Q5 { get; set; }

    public int? Q6 { get; set; }

    public int? For(int questionId) => questionId switch
    {
        1 => Q1,
        2 => Q2,
        3 => Q3,
        4 => Q4,
        5 => Q5,
        6 => Q6,
        _ => null
    };
}

/// <summary>结果页的一题：所选答案、正确答案与解析都已在控制器里对齐。</summary>
public sealed record QuizReviewItem(
    int Id,
    string Prompt,
    IReadOnlyList<string> Options,
    int? SelectedIndex,
    int CorrectIndex,
    bool IsCorrect,
    string Explanation);

public sealed record QuizResultViewModel(
    int AttemptId,
    int Score,
    int Total,
    DateTime CreatedAt,
    IReadOnlyList<QuizReviewItem> Questions)
{
    public int AccuracyPercent => Total == 0 ? 0 : (int)Math.Round(Score * 100.0 / Total);
}

public sealed record QuizHistoryItem(
    int Id,
    int Score,
    int Total,
    DateTime CreatedAt)
{
    public int AccuracyPercent => Total == 0 ? 0 : (int)Math.Round(Score * 100.0 / Total);
}

public sealed record QuizHistoryViewModel(IReadOnlyList<QuizHistoryItem> Attempts);
