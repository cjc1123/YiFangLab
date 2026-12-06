namespace YiFangLab.Models;

public class ExperimentBookmark
{
    public int ExperimentId { get; set; }

    public int UserId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}