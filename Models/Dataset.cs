namespace YiFangLab.Models;

public class Dataset
{
    public int Id { get; set; }

    public required string Name { get; set; }

    public required string Version { get; set; }

    public DatasetCategory Category { get; set; } = DatasetCategory.RealData;

    public required string FilePath { get; set; }

    public int RecordCount { get; set; }

    public string? FieldDescription { get; set; }

    public PublishStatus Status { get; set; } = PublishStatus.Draft;

    public int? CreatedById { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<DataSource> Sources { get; set; } = [];

    public ICollection<ImportBatch> ImportBatches { get; set; } = [];
}