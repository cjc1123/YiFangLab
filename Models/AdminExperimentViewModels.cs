using System.ComponentModel.DataAnnotations;

namespace YiFangLab.Models;

/// <summary>实验列表的一行，带记录数与评论数。</summary>
public sealed record AdminExperimentRow(
    int Id,
    string Title,
    ExperimentType Type,
    string TypeLabel,
    int SortOrder,
    PublishStatus Status,
    int RecordCount,
    int CommentCount,
    DateTime CreatedAt);

/// <summary>实验列表页：全部实验与合计数量。</summary>
public sealed record AdminExperimentIndexViewModel(
    IReadOnlyList<AdminExperimentRow> Experiments,
    int TotalRecords,
    int TotalComments);

/// <summary>编辑实验的表单模型。</summary>
public sealed class AdminExperimentEditViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "标题不能为空。")]
    [StringLength(80, ErrorMessage = "标题最多 80 个字。")]
    [Display(Name = "实验标题")]
    public string Title { get; set; } = "";

    [StringLength(500, ErrorMessage = "摘要最多 500 个字。")]
    [Display(Name = "实验摘要")]
    public string? Summary { get; set; }

    [Range(0, 999, ErrorMessage = "排序值在 0 到 999 之间。")]
    [Display(Name = "排序")]
    public int SortOrder { get; set; }

    [Display(Name = "发布状态")]
    public PublishStatus Status { get; set; }

    /// <summary>实验类型只用于展示，不允许在后台改类型。</summary>
    public ExperimentType Type { get; set; }

    public string TypeLabel { get; set; } = "";

    public int RecordCount { get; set; }
}
