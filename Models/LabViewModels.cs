namespace YiFangLab.Models;

/// <summary>工作台入口卡：来自实验表的发布状态决定显示「进入实验」还是「待开放」。</summary>
public sealed record LabExperimentEntry(
    string Title,
    string Description,
    string Image,
    string ImageAlt,
    string Controller,
    string Action,
    bool IsAvailable);

public sealed record LabIndexViewModel(
    int PublishedExperiments,
    int CompletedRecords,
    IReadOnlyList<LabExperimentEntry> Experiments);
