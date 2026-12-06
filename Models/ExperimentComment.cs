namespace YiFangLab.Models;

public class ExperimentComment
{
    public int Id { get; set; }

    public int ExperimentId { get; set; }

    public int AuthorId { get; set; }

    public int? ParentId { get; set; }

    public required string Body { get; set; }

    public ContentStatus Status { get; set; } = ContentStatus.Visible;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? EditedAt { get; set; }

    public ExperimentComment? Parent { get; set; }

    public ICollection<ExperimentComment> Replies { get; set; } = [];
}