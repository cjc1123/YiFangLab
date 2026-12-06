namespace YiFangLab.Models;

public class FeedbackEntry
{
    public int Id { get; set; }

    public int? UserId { get; set; }

    public required string Category { get; set; }

    public required string Body { get; set; }

    public string? Contact { get; set; }

    public ContentStatus Status { get; set; } = ContentStatus.Visible;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
