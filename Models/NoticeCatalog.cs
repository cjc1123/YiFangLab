namespace YiFangLab.Models;

/// <summary>一条站内公告。内容为静态文案，发布时间固定，便于反复演示。</summary>
public sealed record NoticeItem(
    int Id,
    string Title,
    string Category,
    string Summary,
    string Body,
    DateTime PublishedAt,
    bool IsPinned);

/// <summary>
/// 站内公告的静态只读内容。公告不存数据库；页面上的「最近实验更新时间」由 NoticeController 从数据库读取。
/// </summary>
public static class NoticeCatalog
{
    private static readonly NoticeItem[] Items =
    [
        new NoticeItem(
            1,
            "四个实验都已开放",
            "站点",
            "线性拟合、训练集与测试集、辛味药材小树、多一层会更好吗，现在都能直接进入。",
            """
            实验工作台里的四个实验已经全部开放。每个实验都可以拖动参数、观察结果，并把满意的一次保存成记录。

            保存记录需要先登录。记录会出现在「我的记录」里，也可以在「学习轨迹」里按天查看。

            如果页面上的数字和你的预期不一致，先检查参数范围，再到讨论区看看别人的观察。
            """,
            new DateTime(2026, 12, 5, 9, 0, 0, DateTimeKind.Utc),
            true),

        new NoticeItem(
            2,
            "辛味药材小树与「多一层会更好吗」上线",
            "实验",
            "实验三和实验四使用同一份辛味药材数据，可以从一层树一路看到两层树。",
            """
            实验三「辛味药材小树」只按四气分数分裂一次，拖动阈值就能看到准确率和混淆矩阵的变化。

            实验四「多一层会更好吗」把剂量判断放到辛味分支上：剂量上限超过阈值就改判非辛味。切错位置会从 75.3% 掉到 63.5%，切到 10.5–12 克时升到 77.0%，也只比一层高 1.7 个百分点。

            这两个实验想说明的是：树是近似规则，层数多不等于更好，切在哪片叶子、哪个位置比层数更关键。
            """,
            new DateTime(2026, 12, 3, 10, 30, 0, DateTimeKind.Utc),
            false),

        new NoticeItem(
            3,
            "数据集页补上了来源与字段说明",
            "数据",
            "每个数据集都能看到文件路径、字段含义和参考来源，方便写实验报告时核对。",
            """
            数据集详情页现在会列出字段说明、样本数量和版本号。来源区会注明数据来自哪里、整理时做了哪些处理。

            数据只用于课堂练习和方法演示，不用于任何诊疗判断。引用数据时请写清版本和来源。
            """,
            new DateTime(2026, 11, 28, 8, 15, 0, DateTimeKind.Utc),
            false),

        new NoticeItem(
            4,
            "学习笔记支持公开与私有",
            "使用",
            "写笔记时可以选公开或私有；公开笔记会出现在笔记列表，私有笔记只有自己和管理员能看。",
            """
            笔记创建页新增了可见性选项。默认是公开，方便同学互相参考；记录个人草稿时可以选择私有。

            公开笔记里也请只讨论实验方法、参数和数据观察，不要写个人健康信息。
            """,
            new DateTime(2026, 11, 24, 14, 0, 0, DateTimeKind.Utc),
            false),

        new NoticeItem(
            5,
            "讨论区使用提示：只聊方法，不聊诊疗",
            "使用",
            "讨论区欢迎交流参数、数据和读图方法；涉及个人健康的问题请咨询专业人士。",
            """
            讨论区是交流实验方法的地方。可以聊阈值怎么调、混淆矩阵怎么看、训练集和测试集怎么划分。

            请不要在讨论区发布个人健康信息，也不要把实验结果当成诊疗建议。看到不合适的内容可以联系管理员处理。
            """,
            new DateTime(2026, 11, 20, 9, 45, 0, DateTimeKind.Utc),
            false)
    ];

    public static IReadOnlyList<NoticeItem> All => Items;

    public static NoticeItem? Find(int id) => Items.FirstOrDefault(item => item.Id == id);

    public static IReadOnlyList<NoticeItem> Recent(int count) =>
        Items
            .OrderByDescending(item => item.IsPinned)
            .ThenByDescending(item => item.PublishedAt)
            .Take(count)
            .ToList();
}
