namespace YiFangLab.Models;

public class DataSource
{
    public int Id { get; set; }

    public int DatasetId { get; set; }

    public required string Name { get; set; }

    public required string Url { get; set; }

    public string? Note { get; set; }

    public Dataset? Dataset { get; set; }
}