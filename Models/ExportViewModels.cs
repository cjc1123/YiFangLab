namespace YiFangLab.Models;

/// <summary>导出页的统计：当前用户的记录数、笔记数和最近一次保存时间。</summary>
public sealed record ExportIndexViewModel(
    int RecordCount,
    int NoteCount,
    DateTime? LastRecordAt);
