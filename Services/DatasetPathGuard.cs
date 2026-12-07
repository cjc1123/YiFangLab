namespace YiFangLab.Services;

/// <summary>
/// 数据集文件路径白名单：登记与读取都只接受站点根下 Data/Labs 目录里的 .json 相对路径。
/// 没有这道校验时，绝对路径或 .. 片段会让下载接口把站点外的任意文件字节回传给客户端。
/// </summary>
public static class DatasetPathGuard
{
    /// <summary>允许存放数据集文件的目录，相对站点根。</summary>
    public const string AllowedFolder = "Data/Labs";

    private const string AllowedExtension = ".json";

    /// <summary>
    /// 把登记的路径解析成绝对路径；路径为空、不是相对路径、逃出白名单目录或不是 .json 时返回 null。
    /// </summary>
    public static string? Resolve(string? path, string? contentRootPath)
    {
        if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(contentRootPath))
        {
            return null;
        }

        // 绝对路径、盘符与备用数据流（file.json:stream）一律拒绝：登记的必须是站点内的相对路径。
        if (Path.IsPathRooted(path) || path.Contains(':'))
        {
            return null;
        }

        if (!path.EndsWith(AllowedExtension, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        try
        {
            var root = Path.GetFullPath(contentRootPath);
            var allowed = Path.GetFullPath(Path.Combine(root, AllowedFolder));
            var full = Path.GetFullPath(Path.Combine(root, path));

            // 末尾补分隔符，避免 Data/LabsEvil 这类同前缀目录被误判为白名单内。
            var prefix = allowed.EndsWith(Path.DirectorySeparatorChar)
                ? allowed
                : allowed + Path.DirectorySeparatorChar;

            return full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? full : null;
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or IOException)
        {
            // 路径里含非法字符或超长时按「不在白名单内」处理，不让异常冒到请求里。
            return null;
        }
    }

    /// <summary>路径是否落在白名单内。</summary>
    public static bool IsAllowed(string? path, string? contentRootPath) =>
        Resolve(path, contentRootPath) is not null;
}
