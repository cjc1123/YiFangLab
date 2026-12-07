using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;
using YiFangLab.Services;

namespace YiFangLab.Controllers
{
    /// <summary>
    /// 数据集前台：目录、详情和来源链。目录与来源从数据库读取，
    /// 散点、统计摘要、字段字典和前 20 条样本从 Data/Labs 的 JSON 读取。
    /// </summary>
    public class DatasetController(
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
                .Select(dataset => new
                {
                    dataset.Id,
                    dataset.Name,
                    dataset.Version,
                    dataset.Category,
                    dataset.FieldDescription,
                    dataset.RecordCount,
                    dataset.CreatedAt,
                    SourceCount = dataset.Sources.Count
                })
                .ToListAsync(cancellationToken);

            var experiments = await db.Experiments
                .AsNoTracking()
                .Where(experiment => experiment.Status == PublishStatus.Published)
                .OrderBy(experiment => experiment.SortOrder)
                .Select(experiment => new { experiment.DatasetId, experiment.Title, experiment.Type })
                .ToListAsync(cancellationToken);

            var cards = datasets
                .Select(dataset => new DatasetCard(
                    dataset.Id,
                    dataset.Name,
                    dataset.Version,
                    dataset.Category,
                    dataset.FieldDescription ?? "暂无字段说明。",
                    dataset.RecordCount,
                    3,
                    dataset.SourceCount,
                    experiments
                        .Where(experiment => experiment.DatasetId == dataset.Id)
                        .Select(experiment => new DatasetExperimentLink(experiment.Title, ExperimentLinks.Resolve(Url, experiment.Type)))
                        .ToList(),
                    dataset.CreatedAt))
                .ToList();

            return View(new DatasetIndexViewModel(cards));
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var dataset = await db.Datasets
                .AsNoTracking()
                .Include(item => item.Sources)
                .FirstOrDefaultAsync(
                    item => item.Id == id && item.Status == PublishStatus.Published,
                    cancellationToken);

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

            var statistics = LinearFitStatistics.Compute(content.Samples);
            var scatter = DatasetScatterBuilder.Build(content.Samples);

            var experiments = await db.Experiments
                .AsNoTracking()
                .Where(experiment => experiment.DatasetId == dataset.Id && experiment.Status == PublishStatus.Published)
                .OrderBy(experiment => experiment.SortOrder)
                .Select(experiment => new { experiment.Title, experiment.Type })
                .ToListAsync(cancellationToken);

            var fields = BuildFields(content.Samples[0]);
            var preview = content.Samples
                .Take(20)
                .Select(sample => new DatasetSampleRow(sample.Name, sample.Lower, sample.Upper, sample.SourceUrl))
                .ToList();

            return View(new DatasetDetailViewModel(
                dataset,
                dataset.Sources
                    .OrderBy(source => source.Name)
                    .Select(source => new DatasetSourceLink(source.Name, source.Url, source.Note))
                    .ToList(),
                experiments
                    .Select(experiment => new DatasetExperimentLink(experiment.Title, ExperimentLinks.Resolve(Url, experiment.Type)))
                    .ToList(),
                statistics,
                fields,
                preview,
                scatter));
        }

        [HttpGet]
        public async Task<IActionResult> Sources(int id, CancellationToken cancellationToken)
        {
            var dataset = await db.Datasets
                .AsNoTracking()
                .Include(item => item.Sources)
                .FirstOrDefaultAsync(
                    item => item.Id == id && item.Status == PublishStatus.Published,
                    cancellationToken);

            if (dataset is null)
            {
                return NotFound();
            }

            return View(dataset);
        }

        private static IReadOnlyList<DatasetField> BuildFields(LinearFitSample sample) =>
        [
            new DatasetField(
                "药典条目",
                "文本",
                "药材或饮片名称，对应药典里的一个词条。",
                sample.Name),
            new DatasetField(
                "剂量下限",
                "数值（g）",
                "「用法与用量」中第一个内服克数区间的最小值。",
                sample.Lower.ToString("0.##", CultureInfo.InvariantCulture)),
            new DatasetField(
                "剂量上限",
                "数值（g）",
                "同一区间的最大值，也就是实验一里要预测的目标。",
                sample.Upper.ToString("0.##", CultureInfo.InvariantCulture))
        ];
    }
}