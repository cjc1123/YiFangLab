using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;
using YiFangLab.Services;

namespace YiFangLab.Controllers
{
    /// <summary>
    /// 数据下载：下载中心、带 UTF-8 BOM 的 CSV 和原始 JSON。
    /// CSV 由服务端从数据文件生成，文件名保留原数据基名，Excel 打开中文不乱码。
    /// </summary>
    public class DatasetDownloadController(
        AppDbContext db,
        LinearFitDatasetReader reader) : Controller
    {
        [HttpGet]
        public async Task<IActionResult> Index(CancellationToken cancellationToken)
        {
            var datasets = await db.Datasets
                .AsNoTracking()
                .Where(dataset => dataset.Status == PublishStatus.Published)
                .OrderBy(dataset => dataset.Id)
                .Select(dataset => new DatasetDownloadItem(dataset.Id, dataset.Name, dataset.Version, dataset.RecordCount))
                .ToListAsync(cancellationToken);

            return View(new DatasetDownloadViewModel(datasets));
        }

        [HttpGet]
        public async Task<IActionResult> Csv(int id, CancellationToken cancellationToken)
        {
            var dataset = await LoadDatasetAsync(id, cancellationToken);
            if (dataset is null)
            {
                return NotFound();
            }

            LinearFitDataset content;
            try
            {
                content = await reader.ReadAsync(dataset.FilePath, cancellationToken);
            }
            catch (Exception exception) when (exception is FileNotFoundException or InvalidDataException or JsonException)
            {
                // 数据文件缺失或路径不在白名单内：按 404 处理，不暴露站点目录结构。
                return NotFound();
            }

            var csv = BuildCsv(content.Samples);
            var payload = Encoding.UTF8.GetPreamble()
                .Concat(Encoding.UTF8.GetBytes(csv))
                .ToArray();
            var fileName = Path.GetFileNameWithoutExtension(dataset.FilePath) + ".csv";

            return File(payload, "text/csv; charset=utf-8", fileName);
        }

        [HttpGet]
        public async Task<IActionResult> Json(int id, CancellationToken cancellationToken)
        {
            var dataset = await LoadDatasetAsync(id, cancellationToken);
            if (dataset is null)
            {
                return NotFound();
            }

            byte[] bytes;
            try
            {
                bytes = await reader.ReadBytesAsync(dataset.FilePath, cancellationToken);
            }
            catch (FileNotFoundException)
            {
                // 路径越界与文件缺失都按 404 处理：这里绝不回传白名单之外的字节。
                return NotFound();
            }

            return File(bytes, "application/json; charset=utf-8", Path.GetFileName(dataset.FilePath));
        }

        private Task<Dataset?> LoadDatasetAsync(int id, CancellationToken cancellationToken) =>
            db.Datasets
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    item => item.Id == id && item.Status == PublishStatus.Published,
                    cancellationToken);

        private static string BuildCsv(IReadOnlyList<LinearFitSample> samples)
        {
            var builder = new StringBuilder("药典条目,剂量下限(g),剂量上限(g),来源链接\r\n");
            foreach (var sample in samples)
            {
                builder.Append('"')
                    .Append(sample.Name.Replace("\"", "\"\""))
                    .Append("\",")
                    .Append(sample.Lower.ToString(CultureInfo.InvariantCulture))
                    .Append(',')
                    .Append(sample.Upper.ToString(CultureInfo.InvariantCulture))
                    .Append(',')
                    .Append('"')
                    .Append(sample.SourceUrl)
                    .Append('"')
                    .Append("\r\n");
            }

            return builder.ToString();
        }
    }
}