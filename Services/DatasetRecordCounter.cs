using System.Text.Json;

namespace YiFangLab.Services;

/// <summary>
/// 数据集「记录数」的口径：数据文件（Data/Labs 下的 .json）里 samples 数组的长度。
/// 登记数据集和上传 CSV 都不会改动数据文件，所以记录数只能从文件里数，
/// 不能拿上传 CSV 的行数顶替——否则列表页、下载页和详情页（详情页自己会读文件算统计）会互相打架。
/// </summary>
public sealed class DatasetRecordCounter(IWebHostEnvironment environment)
{
    /// <summary>文件不在白名单内、不存在或读不出来时返回 null，调用方保持原值即可。</summary>
    public int? TryCount(string? filePath)
    {
        if (DatasetPathGuard.Resolve(filePath, environment.ContentRootPath) is null)
        {
            return null;
        }

        var file = environment.ContentRootFileProvider.GetFileInfo(filePath!);
        if (!file.Exists)
        {
            return null;
        }

        try
        {
            using var stream = file.CreateReadStream();
            using var document = JsonDocument.Parse(stream);

            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            foreach (var property in document.RootElement.EnumerateObject())
            {
                // 数据文件用 camelCase，容忍大小写差异。
                if (string.Equals(property.Name, "samples", StringComparison.OrdinalIgnoreCase) &&
                    property.Value.ValueKind == JsonValueKind.Array)
                {
                    return property.Value.GetArrayLength();
                }
            }

            return null;
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
