namespace YiFangLab.Services;

/// <summary>
/// CSV 单元格转义：统一加引号并把内部引号翻倍。
/// 开头是 = + - @ 或制表符、回车时补一个前导单引号，防止 Excel 把单元格内容当成公式执行（公式注入）。
/// </summary>
public static class CsvCell
{
    private const string FormulaPrefixes = "=+-@";

    public static string Escape(string? value)
    {
        var text = value ?? string.Empty;
        if (text.Length > 0 && NeedsFormulaGuard(text[0]))
        {
            text = "'" + text;
        }

        return "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }

    private static bool NeedsFormulaGuard(char first) =>
        FormulaPrefixes.Contains(first) || first == '\t' || first == '\r';
}
