using System.ComponentModel.DataAnnotations;

namespace YiFangLab.Models;

/// <summary>后台数据集列表的一行。批次数量在控制器里统计好，视图只负责展示。</summary>
public sealed record AdminDatasetRow(
    int Id,
    string Name,
    string Version,
    DatasetCategory Category,
    string FilePath,
    int RecordCount,
    PublishStatus Status,
    DateTime CreatedAt,
    int BatchCount);

/// <summary>上传表单里的数据集下拉项。</summary>
public sealed record DatasetOption(int Id, string Name);

/// <summary>后台导入批次的一行。失败原因在列表里截断，全文放在批次详情页。</summary>
public sealed record AdminImportBatchRow(
    int Id,
    int DatasetId,
    string DatasetName,
    string OriginalFileName,
    long FileSize,
    string SizeText,
    int RowCount,
    ImportStatus Status,
    string? FailureReason,
    string FailureSummary,
    string StoredPath,
    DateTime ImportedAt,
    string UploadedBy);

/// <summary>「数据集与导入」首页：数据集表、最近批次、上传表单和概览数字。</summary>
public sealed record AdminDatasetIndexViewModel(
    IReadOnlyList<AdminDatasetRow> Datasets,
    IReadOnlyList<AdminImportBatchRow> RecentBatches,
    IReadOnlyList<DatasetOption> DatasetOptions,
    DatasetUploadInput Upload,
    int PublishedCount,
    int PassedBatchCount,
    int FailedBatchCount);

/// <summary>导入批次列表。DatasetId 与 Status 为当前筛选条件，null 表示全部。</summary>
public sealed record AdminBatchListViewModel(
    IReadOnlyList<AdminImportBatchRow> Batches,
    IReadOnlyList<DatasetOption> DatasetOptions,
    int? DatasetId,
    ImportStatus? Status,
    int Total,
    int Page,
    int PageCount,
    int PageSize);

/// <summary>单条导入批次详情。</summary>
public sealed record AdminBatchDetailsViewModel(
    int Id,
    int DatasetId,
    string DatasetName,
    string OriginalFileName,
    string StoredPath,
    string SizeText,
    int RowCount,
    ImportStatus Status,
    string? FailureReason,
    string UploadedBy,
    DateTime ImportedAt);

/// <summary>上传表单。DatasetId 为 null 时说明没有选数据集，控制器只提示、不落批次。</summary>
public class DatasetUploadInput
{
    [Display(Name = "导入到哪个数据集")]
    public int? DatasetId { get; set; }

    [Display(Name = "CSV 文件")]
    public IFormFile? File { get; set; }
}

/// <summary>新建数据集元数据的表单。</summary>
public class DatasetCreateInput
{
    [Required(ErrorMessage = "请输入数据集名称")]
    [Display(Name = "名称")]
    [StringLength(80, ErrorMessage = "名称不能超过 80 个字符")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "请输入版本号")]
    [Display(Name = "版本")]
    [StringLength(20, ErrorMessage = "版本不能超过 20 个字符")]
    public string Version { get; set; } = "";

    [Required(ErrorMessage = "请输入文件路径")]
    [Display(Name = "文件路径")]
    [StringLength(400, ErrorMessage = "文件路径不能超过 400 个字符")]
    public string FilePath { get; set; } = "";

    [Display(Name = "分类")]
    public DatasetCategory Category { get; set; } = DatasetCategory.Teaching;

    [Display(Name = "字段说明")]
    [StringLength(1000, ErrorMessage = "字段说明不能超过 1000 个字符")]
    public string? FieldDescription { get; set; }

    [Display(Name = "状态")]
    public PublishStatus Status { get; set; } = PublishStatus.Draft;
}
