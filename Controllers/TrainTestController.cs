using System.Globalization;
using System.Security.Claims;
using System.Text;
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
    /// 实验二「训练集与测试集」：按固定种子把 599 条记录划分为 479 条训练、120 条测试，
    /// 先用训练集拟合直线，再用测试集检验，并支持导出划分 CSV 和历史记录。
    /// </summary>
    public class TrainTestController(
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

            return View(TrainTestSplit.FromDataset(dataset));
        }

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> History(CancellationToken cancellationToken)
        {
            var userId = CurrentUserId;
            var rows = await (from record in db.ExperimentRecords.AsNoTracking()
                              join experiment in db.Experiments.AsNoTracking()
                                  on record.ExperimentId equals experiment.Id
                              where record.UserId == userId && experiment.Type == ExperimentType.TrainTestSplit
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
            [FromBody] TrainTestSaveRequest? request,
            CancellationToken cancellationToken)
        {
            if (request is null || !ModelState.IsValid)
            {
                return BadRequest(new { ok = false, message = "实验记录格式无效。" });
            }

            var dataset = await TryReadAsync(cancellationToken);
            if (dataset is null)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable,
                    new { ok = false, message = "实验数据暂时不可用，请稍后再试。" });
            }

            var experiment = await db.Experiments.AsNoTracking()
                .FirstOrDefaultAsync(item => item.Type == ExperimentType.TrainTestSplit, cancellationToken);
            if (experiment is null)
            {
                return Problem("实验尚未初始化，请先运行数据库种子。");
            }

            var fit = TrainTestSplit.FromDataset(dataset).Fit();
            var record = new ExperimentRecord
            {
                ExperimentId = experiment.Id,
                UserId = CurrentUserId,
                ParametersJson = JsonSerializer.Serialize(
                    new LinearFitParameters(fit.Slope, fit.Intercept), JsonSerializerOptions.Web),
                ResultJson = JsonSerializer.Serialize(new { fit.TrainMse, fit.TestMse }, JsonSerializerOptions.Web),
                DurationSeconds = Math.Clamp(request.DurationSeconds, 0, 86400),
                Status = RecordStatus.Completed
            };

            db.ExperimentRecords.Add(record);
            await db.SaveChangesAsync(cancellationToken);
            return Json(new { ok = true, recordId = record.Id });
        }

        [HttpGet]
        public async Task<IActionResult> Export(CancellationToken cancellationToken)
        {
            var dataset = await TryReadAsync(cancellationToken);
            if (dataset is null)
            {
                Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                return View("Unavailable");
            }

            var split = TrainTestSplit.FromDataset(dataset);
            var builder = new StringBuilder("药典条目,划分,剂量下限(g),剂量上限(g)\r\n");
            AppendRows(builder, split.Train, "训练");
            AppendRows(builder, split.Test, "测试");

            var payload = Encoding.UTF8.GetPreamble()
                .Concat(Encoding.UTF8.GetBytes(builder.ToString()))
                .ToArray();

            return File(payload, "text/csv; charset=utf-8", "linear-fit-train-test.csv");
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

        private static void AppendRows(
            StringBuilder builder,
            IReadOnlyList<LinearFitSample> samples,
            string split)
        {
            foreach (var sample in samples)
            {
                builder.Append(CsvCell.Escape(sample.Name))
                    .Append(',')
                    .Append(split)
                    .Append(',')
                    .Append(sample.Lower.ToString(CultureInfo.InvariantCulture))
                    .Append(',')
                    .Append(sample.Upper.ToString(CultureInfo.InvariantCulture))
                    .Append("\r\n");
            }
        }
    }
}
