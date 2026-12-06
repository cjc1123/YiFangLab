using System.ComponentModel.DataAnnotations;

namespace YiFangLab.Models;

/// <summary>意见反馈的可选分类。文案保持中性，只描述问题类型。</summary>
public static class FeedbackCategories
{
    public static IReadOnlyList<string> All { get; } =
    [
        "功能建议",
        "内容纠错",
        "使用问题",
        "其他"
    ];
}

/// <summary>反馈表单：分类必填、正文必填且不超过 2000 字，联系方式可选。</summary>
public sealed class FeedbackFormViewModel
{
    public IReadOnlyList<string> Categories { get; set; } = FeedbackCategories.All;

    [Required(ErrorMessage = "请选择一个反馈分类。")]
    [Display(Name = "反馈分类")]
    [StringLength(50, ErrorMessage = "分类最多 50 个字符。")]
    public string Category { get; set; } = FeedbackCategories.All[0];

    [Required(ErrorMessage = "请先写点内容再提交。")]
    [Display(Name = "反馈内容")]
    [StringLength(2000, MinimumLength = 5, ErrorMessage = "反馈内容写 5 到 2000 字。")]
    public string Body { get; set; } = "";

    [Display(Name = "联系方式（可选）")]
    [StringLength(100, ErrorMessage = "联系方式最多 100 个字符。")]
    public string? Contact { get; set; }
}
