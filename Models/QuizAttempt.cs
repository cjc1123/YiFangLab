namespace YiFangLab.Models;

public class QuizAttempt
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public int Score { get; set; }

    public int Total { get; set; }

    public required string AnswersJson { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
