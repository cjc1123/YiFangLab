using System.ComponentModel.DataAnnotations;

namespace YiFangLab.Models;

public class LoginViewModel
{
    [Required(ErrorMessage = "请输入账号")]
    [Display(Name = "账号")]
    [StringLength(50, ErrorMessage = "账号不能超过 50 个字符")]
    public string Account { get; set; } = "";

    [Required(ErrorMessage = "请输入密码")]
    [DataType(DataType.Password)]
    [Display(Name = "密码")]
    public string Password { get; set; } = "";

    [Display(Name = "记住我")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public class RegisterViewModel
{
    [Required(ErrorMessage = "请输入账号")]
    [Display(Name = "账号")]
    [RegularExpression(@"^[A-Za-z0-9_]{4,20}$", ErrorMessage = "账号为 4-20 位字母、数字或下划线")]
    public string Account { get; set; } = "";

    [Required(ErrorMessage = "请输入昵称")]
    [Display(Name = "昵称")]
    [StringLength(20, MinimumLength = 2, ErrorMessage = "昵称为 2-20 个字符")]
    public string DisplayName { get; set; } = "";

    [Required(ErrorMessage = "请输入密码")]
    [Display(Name = "密码")]
    [StringLength(20, MinimumLength = 6, ErrorMessage = "密码为 6-20 个字符")]
    [RegularExpression(@"^(?=.*[A-Za-z])(?=.*\d).+$", ErrorMessage = "密码需同时包含字母和数字")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "请再输入一次密码")]
    [Display(Name = "确认密码")]
    [Compare(nameof(Password), ErrorMessage = "两次输入的密码不一致")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";

    public string? ReturnUrl { get; set; }
}

public class ProfileViewModel
{
    public int UserId { get; set; }

    public string Account { get; set; } = "";

    public DateTime CreatedAt { get; set; }

    [Required(ErrorMessage = "请输入昵称")]
    [Display(Name = "昵称")]
    [StringLength(20, MinimumLength = 2, ErrorMessage = "昵称为 2-20 个字符")]
    public string DisplayName { get; set; } = "";

    [Display(Name = "学院")]
    [StringLength(60, ErrorMessage = "学院不能超过 60 个字符")]
    public string? College { get; set; }

    [Display(Name = "专业")]
    [StringLength(60, ErrorMessage = "专业不能超过 60 个字符")]
    public string? Major { get; set; }

    [Display(Name = "年级")]
    [StringLength(20, ErrorMessage = "年级不能超过 20 个字符")]
    public string? Grade { get; set; }

    [Display(Name = "简介")]
    [StringLength(500, ErrorMessage = "简介不能超过 500 个字符")]
    public string? Bio { get; set; }

    [Display(Name = "头像")]
    public IFormFile? Avatar { get; set; }

    public bool HasAvatar { get; set; }

    public DateTime? AvatarUpdatedAt { get; set; }
}

public sealed record RecordSummary(
    int Id,
    string ExperimentTitle,
    string Equation,
    double MeanSquaredError,
    double RSquared,
    string Summary,
    DateTime CreatedAt);

public sealed record PersonalSpaceViewModel(
    AppUser User,
    UserProfile Profile,
    int RecordCount,
    int NoteCount,
    int BookmarkCount,
    IReadOnlyList<RecordSummary> RecentRecords);

public sealed record PersonalNoteItem(
    int Id,
    string ExperimentTitle,
    string NoteTitle,
    string Summary,
    DateTime UpdatedAt,
    string ExperimentUrl);

public sealed record PersonalBookmarkItem(
    string ExperimentTitle,
    DateTime CreatedAt,
    string ExperimentUrl);