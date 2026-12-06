using System.Text.Json;
using YiFangLab.Models;

namespace YiFangLab.Services;

public sealed class LinearFitDatasetReader(IWebHostEnvironment environment)
{
    public const string DefaultPath = "Data/Labs/linear-fit-pharmacopoeia-2020.json";

    public Task<LinearFitDataset> ReadAsync(CancellationToken cancellationToken = default) =>
        ReadAsync(DefaultPath, cancellationToken);

    public async Task<LinearFitDataset> ReadAsync(string path, CancellationToken cancellationToken = default)
    {
        var file = environment.ContentRootFileProvider.GetFileInfo(path);
        if (!file.Exists)
        {
            throw new FileNotFoundException("数据集文件不存在。", path);
        }

        await using var stream = file.CreateReadStream();
        var dataset = await JsonSerializer.DeserializeAsync<LinearFitDataset>(
            stream, JsonSerializerOptions.Web, cancellationToken);

        if (dataset?.Samples is not { Length: >= 2 })
        {
            throw new InvalidDataException("The linear fit dataset must contain at least two samples.");
        }

        return dataset;
    }

    public async Task<byte[]> ReadBytesAsync(string path, CancellationToken cancellationToken = default)
    {
        var file = environment.ContentRootFileProvider.GetFileInfo(path);
        if (!file.Exists)
        {
            throw new FileNotFoundException("数据集文件不存在。", path);
        }

        await using var stream = file.CreateReadStream();
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken);
        return buffer.ToArray();
    }
}