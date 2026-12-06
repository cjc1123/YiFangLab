namespace YiFangLab.Models;

/// <summary>用户列表的一行。IsSelf 表示这是当前登录的管理员本人。</summary>
public sealed record AdminUserRow(
    int Id,
    string Account,
    string DisplayName,
    UserRole Role,
    AccountStatus Status,
    DateTime CreatedAt,
    bool IsSelf);

/// <summary>用户列表页。Query 是当前搜索词，null 表示没有筛选。</summary>
public sealed record AdminUserIndexViewModel(
    string? Query,
    IReadOnlyList<AdminUserRow> Users);

/// <summary>用户详情页：资料、活动数量与危险操作。</summary>
public sealed class AdminUserDetailsViewModel
{
    public int Id { get; init; }

    public string Account { get; init; } = "";

    public string DisplayName { get; init; } = "";

    public UserRole Role { get; init; }

    public AccountStatus Status { get; init; }

    public DateTime CreatedAt { get; init; }

    public string? College { get; init; }

    public string? Major { get; init; }

    public string? Grade { get; init; }

    public string? Bio { get; init; }

    public int RecordCount { get; init; }

    public int CommentCount { get; init; }

    public int NoteCount { get; init; }

    public int BookmarkCount { get; init; }

    public bool IsSelf { get; init; }
}
