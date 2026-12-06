namespace YiFangLab.Models;

/// <summary>审计日志列表的一行。详情在列表里截断，完整内容放在详情页。</summary>
public sealed record AuditLogRow(
    int Id,
    string ActorName,
    string? ActorAccount,
    string Action,
    string TargetType,
    string TargetLabel,
    int? TargetId,
    string DetailSummary,
    DateTime CreatedAt);

/// <summary>
/// 审计日志列表。Actor 与 Operation 为当前筛选条件，null 表示全部；
/// Page 从 1 开始，PageCount 至少为 1，便于翻页按钮判断。
/// </summary>
public sealed record AuditLogIndexViewModel(
    IReadOnlyList<AuditLogRow> Logs,
    IReadOnlyList<string> OperationOptions,
    string? Actor,
    string? Operation,
    int Page,
    int PageCount,
    int Total,
    int PageSize);

/// <summary>单条审计日志详情：保留完整 Detail，供键值表和等宽区域展示。</summary>
public sealed record AuditLogDetailsViewModel(
    int Id,
    string ActorName,
    string? ActorAccount,
    string Action,
    string TargetType,
    string TargetLabel,
    int? TargetId,
    string Detail,
    DateTime CreatedAt);
