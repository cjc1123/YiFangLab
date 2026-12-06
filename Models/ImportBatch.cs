namespace YiFangLab.Models;

public class ImportBatch
{
    public int Id { get; set; }

    public int DatasetId { get; set; }

    public required string OriginalFileName { get; set; }

    public required string StoredPath { get; set; }

    public long FileSize { get; set; }

    public int? UploadedById { get; set; }

    public DateTime ImportedAt { get; set; } = DateTime.UtcNow;

    public ImportStatus Status { get; set; } = ImportStatus.Pending;

    public int RowCount { get; set; }

    public string? FailureReason { get; set; }

    public Dataset? Dataset { get; set; }
}