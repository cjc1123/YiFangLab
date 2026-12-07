using System.Text.Json;
using Microsoft.Extensions.FileProviders;
using YiFangLab.Models;

namespace YiFangLab.Services;

public sealed class PungencyDatasetReader(IWebHostEnvironment environment)
{
    public const string DefaultPath = "Data/Labs/pungency-tree-591.json";

    public Task<PungencyDataset> ReadAsync(CancellationToken cancellationToken = default) =>
        ReadAsync(DefaultPath, cancellationToken);

    public async Task<PungencyDataset> ReadAsync(string path, CancellationToken cancellationToken = default)
    {
        var file = GetFile(path);

        await using var stream = file.CreateReadStream();
        var dataset = await JsonSerializer.DeserializeAsync<PungencyDataset>(
            stream, JsonSerializerOptions.Web, cancellationToken);

        if (dataset?.Samples is not { Length: >= 500 })
        {
            throw new InvalidDataException("The pungency dataset must contain at least 500 samples.");
        }

        return dataset;
    }

    /// <summary>按白名单解析数据文件；路径越界与文件缺失都按「不存在」处理。</summary>
    private IFileInfo GetFile(string path)
    {
        if (DatasetPathGuard.Resolve(path, environment.ContentRootPath) is null)
        {
            throw new FileNotFoundException("数据集文件不存在。", path);
        }

        var file = environment.ContentRootFileProvider.GetFileInfo(path);
        if (!file.Exists)
        {
            throw new FileNotFoundException("数据集文件不存在。", path);
        }

        return file;
    }
}
