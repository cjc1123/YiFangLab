namespace YiFangLab.Models;

/// <summary>管理后台首页的一张统计卡。Url 为空时显示为不可点的卡片。</summary>
public sealed record AdminStatCard(string Label, int Value, string? Url);

/// <summary>审计日志的一条展示数据；操作者昵称在控制器里解析成中文。</summary>
public sealed record AdminAuditItem(
    int Id,
    string Action,
    string TargetType,
    int? TargetId,
    string Detail,
    string ActorName,
    DateTime CreatedAt)
{
    /// <summary>把审计里的英文目标表名换成界面上的中文说法。</summary>
    public string TargetSummary
    {
        get
        {
            var label = TargetType switch
            {
                "AppUser" => "账号",
                "Experiment" => "实验",
                "Dataset" => "数据集",
                "ImportBatch" => "导入批次",
                "FeedbackEntry" => "反馈",
                _ => TargetType
            };

            return TargetId is null ? label : $"{label} #{TargetId}";
        }
    }
}

/// <summary>管理后台首页：站点计数与最近 8 条审计。</summary>
public sealed record AdminDashboardViewModel(
    IReadOnlyList<AdminStatCard> Stats,
    IReadOnlyList<AdminAuditItem> RecentAudit,
    DateTime GeneratedAt);

/// <summary>数据库里一张表的行数。</summary>
public sealed record AdminTableRow(string Table, string Label, int Count);

/// <summary>数据库检查页：连接状态、迁移与各表行数。</summary>
public sealed record AdminHealthViewModel(
    bool CanConnect,
    string DatabaseName,
    IReadOnlyList<string> PendingMigrations,
    int AppliedMigrationCount,
    IReadOnlyList<AdminTableRow> Tables);

/// <summary>最近审计页。</summary>
public sealed record AdminRecentAuditViewModel(IReadOnlyList<AdminAuditItem> Entries);
