using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;
using YiFangLab.Services;

namespace YiFangLab.Controllers
{
    /// <summary>
    /// 实验一「拟合一条直线」：读取 599 条药典剂量样本，页面拖斜率/截距完成手动拟合。
    /// 保存时由服务端用全部样本重算 MSE 和 R²，写入 ExperimentRecords，并提供个人历史记录。
    /// </summary>
    public class LinearFitController(
        AppDbContext db,
        LinearFitDatasetReader reader) : Controller
    {
        [HttpGet]
        public async Task<IActionResult> Index(CancellationToken cancellationToken)
        {
            var dataset = await TryReadAsync(cancellationToken);
            if (dataset is null)
            {
                Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                return View("Unavailable");
            }

            return View(dataset);
        }

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> History(CancellationToken cancellationToken)
        {
            var userId = CurrentUserId;
            var rows = await (from record in db.ExperimentRecords.AsNoTracking()
                              join experiment in db.Experiments.AsNoTracking()
                                  on record.ExperimentId equals experiment.Id
                              where record.UserId == userId && experiment.Type == ExperimentType.LinearFit
                              orderby record.CreatedAt descending
                              select new { Record = record, experiment.Title })
                .Take(50)
                .ToListAsync(cancellationToken);

            var summaries = rows
                .Select(item => RecordSummaryFactory.Create(item.Record, item.Title))
                .ToList();

            return View(summaries);
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveRecord(
            [FromBody] SaveRecordRequest request,
            CancellationToken cancellationToken)
        {
            if (!double.IsFinite(request.Slope) || !double.IsFinite(request.Intercept))
            {
                return BadRequest(new { ok = false, message = "拟合参数无效" });
            }

            var dataset = await TryReadAsync(cancellationToken);
            if (dataset is null)
            {
                return StatusCode(
                    StatusCodes.Status503ServiceUnavailable,
                    new { ok = false, message = "实验数据暂时不可用，请稍后再试。" });
            }

            var meanY = dataset.Samples.Average(sample => sample.Upper);
            var varianceY = dataset.Samples.Average(sample => (sample.Upper - meanY) * (sample.Upper - meanY));

            var squaredErrors = 0d;
            foreach (var sample in dataset.Samples)
            {
                var predicted = request.Slope * sample.Lower + request.Intercept;
                var difference = sample.Upper - predicted;
                squaredErrors += difference * difference;
            }

            var meanSquaredError = squaredErrors / dataset.Samples.Length;
            var rSquared = varianceY <= 0 ? 0 : 1 - meanSquaredError / varianceY;

            var experiment = await db.Experiments
                .AsNoTracking()
                .FirstOrDefaultAsync(item => item.Type == ExperimentType.LinearFit, cancellationToken);
            if (experiment is null)
            {
                return Problem("实验尚未初始化，请先运行数据库种子。");
            }

            var record = new ExperimentRecord
            {
                ExperimentId = experiment.Id,
                UserId = CurrentUserId,
                ParametersJson = JsonSerializer.Serialize(
                    new LinearFitParameters(request.Slope, request.Intercept),
                    JsonSerializerOptions.Web),
                ResultJson = JsonSerializer.Serialize(
                    new LinearFitResult(meanSquaredError, rSquared),
                    JsonSerializerOptions.Web),
                DurationSeconds = Math.Clamp(request.DurationSeconds, 0, 86400),
                Status = RecordStatus.Completed
            };

            db.ExperimentRecords.Add(record);
            await db.SaveChangesAsync(cancellationToken);

            return Json(new { ok = true, recordId = record.Id });
        }

        /// <summary>数据文件缺失或内容损坏时返回 null，由调用方决定给友好页还是 503 JSON。</summary>
        private async Task<LinearFitDataset?> TryReadAsync(CancellationToken cancellationToken)
        {
            try
            {
                return await reader.ReadAsync(cancellationToken);
            }
            catch (Exception exception)
                when (exception is FileNotFoundException or InvalidDataException or JsonException)
            {
                return null;
            }
        }

        private int CurrentUserId => int.Parse(
            User.FindFirstValue(ClaimTypes.NameIdentifier)!,
            CultureInfo.InvariantCulture);
    }
}