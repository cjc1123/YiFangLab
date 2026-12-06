namespace YiFangLab.Models;

public class ExperimentRecord
{
    public int Id { get; set; }

    public int ExperimentId { get; set; }

    public int UserId { get; set; }

    public string? ParametersJson { get; set; }

    public string? ResultJson { get; set; }

    public int DurationSeconds { get; set; }

    public RecordStatus Status { get; set; } = RecordStatus.Completed;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}