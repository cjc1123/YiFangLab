namespace YiFangLab.Models;

/// <summary>排行表的一行。UserId 只用于服务端定位自己，不在页面上显示账号。</summary>
public sealed record LeaderboardRow(
    int UserId,
    int Rank,
    string DisplayName,
    int Count,
    DateTime LastCompletedAt);

public sealed record LeaderboardExperimentOption(
    ExperimentType Type,
    string Title,
    int Count);

public sealed record LeaderboardIndexViewModel(
    string RangeLabel,
    IReadOnlyList<LeaderboardRow> Rows,
    IReadOnlyList<LeaderboardExperimentOption> Experiments);

public sealed record LeaderboardByExperimentViewModel(
    ExperimentType Type,
    string ExperimentTitle,
    IReadOnlyList<LeaderboardRow> Rows,
    IReadOnlyList<LeaderboardExperimentOption> Experiments);

public sealed record LeaderboardMyRankViewModel(
    int Count,
    int Rank,
    int Participants,
    bool HasRecords,
    IReadOnlyList<LeaderboardRow> Top);
