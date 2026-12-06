namespace YiFangLab.Models;

public class Experiment
{
    public int Id { get; set; }

    public int? DatasetId { get; set; }

    public required string Title { get; set; }

    public ExperimentType Type { get; set; }

    public int SortOrder { get; set; }

    public string? Summary { get; set; }

    public string? PromptPath { get; set; }

    public string? SettingsJson { get; set; }

    public PublishStatus Status { get; set; } = PublishStatus.Draft;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Dataset? Dataset { get; set; }
}