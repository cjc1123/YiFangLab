namespace YiFangLab.Models;

public class ExperimentNote
{
    public int Id { get; set; }

    public int ExperimentId { get; set; }

    public int AuthorId { get; set; }

    public required string Title { get; set; }

    public required string Summary { get; set; }

    public required string Body { get; set; }

    public NoteVisibility Visibility { get; set; } = NoteVisibility.Public;

    public ContentStatus Status { get; set; } = ContentStatus.Visible;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}