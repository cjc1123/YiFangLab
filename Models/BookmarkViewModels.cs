namespace YiFangLab.Models;

/// <summary>收藏页的一张实验卡片。地址由控制器按实验类型解析好，视图直接渲染。</summary>
public sealed record BookmarkCardItem(
    int ExperimentId,
    string Title,
    string? Summary,
    DateTime CreatedAt,
    string ExperimentUrl);
