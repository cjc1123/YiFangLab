using System.ComponentModel.DataAnnotations;

namespace YiFangLab.Models;

/// <summary>写笔记下拉框里的一个实验选项。</summary>
public sealed record NoteExperimentOption(int Id, string Title, ExperimentType Type);

/// <summary>公开笔记列表里的一行。</summary>
public sealed record NoteListItem(
    int Id,
    string Title,
    string Summary,
    string ExperimentTitle,
    int AuthorId,
    string AuthorName,
    bool HasAvatar,
    DateTime UpdatedAt);

/// <summary>笔记列表页：按实验筛选 + 公开笔记。</summary>
public sealed class NoteIndexViewModel
{
    public int? ExperimentId { get; init; }

    public IReadOnlyList<NoteExperimentOption> Experiments { get; init; } = [];

    public IReadOnlyDictionary<int, int> ExperimentCounts { get; init; } = new Dictionary<int, int>();

    public IReadOnlyList<NoteListItem> Notes { get; init; } = [];

    public bool IsAuthenticated { get; init; }
}

/// <summary>笔记详情页。</summary>
public sealed record NoteDetailsViewModel(
    int Id,
    string Title,
    string Summary,
    string Body,
    string ExperimentTitle,
    string ExperimentUrl,
    int AuthorId,
    string AuthorName,
    bool HasAvatar,
    NoteVisibility Visibility,
    ContentStatus Status,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    bool CanEdit,
    bool CanDelete);

/// <summary>新建与编辑共用的表单模型。</summary>
public sealed class NoteFormViewModel
{
    public int Id { get; set; }

    [Display(Name = "所属实验")]
    [Range(1, int.MaxValue, ErrorMessage = "请选择一个实验")]
    public int ExperimentId { get; set; }

    [Required(ErrorMessage = "请填写标题")]
    [Display(Name = "标题")]
    [StringLength(100, ErrorMessage = "标题不能超过 100 个字符")]
    public string Title { get; set; } = "";

    [Required(ErrorMessage = "请填写摘要")]
    [Display(Name = "摘要")]
    [StringLength(300, ErrorMessage = "摘要不能超过 300 个字符")]
    public string Summary { get; set; } = "";

    [Required(ErrorMessage = "请填写正文")]
    [Display(Name = "正文")]
    [StringLength(8000, ErrorMessage = "正文不能超过 8000 个字符")]
    public string Body { get; set; } = "";

    [Display(Name = "可见性")]
    public NoteVisibility Visibility { get; set; } = NoteVisibility.Public;

    public IReadOnlyList<NoteExperimentOption> Experiments { get; set; } = [];
}
