namespace YiFangLab.Models;

/// <summary>热力图里的一天。Level 0–3 对应四档颜色；占位格用 null 表示。</summary>
public sealed record StudyDayCell(
    DateOnly Date,
    int Records,
    int Notes,
    int Comments,
    int Total,
    int Level);

/// <summary>时间线上的一条活动，已带好可访问的链接地址与中文类型名。</summary>
public sealed record StudyActivityItem(
    string Kind,
    string KindLabel,
    string Title,
    string ExperimentTitle,
    DateTime CreatedAt,
    string Url);

public sealed record StudyLogIndexViewModel(
    string RangeLabel,
    string? Month,
    string CurrentMonth,
    string PreviousMonth,
    string? NextMonth,
    IReadOnlyList<StudyDayCell?> Days,
    int TotalRecords,
    int TotalNotes,
    int TotalComments,
    IReadOnlyList<StudyActivityItem> Recent)
{
    public int Total => TotalRecords + TotalNotes + TotalComments;

    public int ActiveDays => Days.Count(day => day is { Total: > 0 });
}

public sealed record StudyStreakViewModel(
    int CurrentStreak,
    int LongestStreak,
    int MonthCount,
    int ActiveDays,
    DateOnly? LastActiveDate);

public sealed record StudyTimelineViewModel(
    string? Kind,
    IReadOnlyList<StudyActivityItem> Items);
