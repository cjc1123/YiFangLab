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
    public class LabController(
        AppDbContext db,
        LinearFitDatasetReader reader) : Controller
    {
        [HttpGet]
        public IActionResult Index()
        {
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> LinearFit(CancellationToken cancellationToken)
        {
            return View(await reader.ReadAsync(cancellationToken));
        }

        [HttpGet]
        public async Task<IActionResult> TrainTest(CancellationToken cancellationToken)
        {
            return View(TrainTestSplit.FromDataset(await reader.ReadAsync(cancellationToken)));
        }

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Records(CancellationToken cancellationToken)
        {
            var userId = CurrentUserId;
            var rows = await (from record in db.ExperimentRecords.AsNoTracking()
                              join experiment in db.Experiments.AsNoTracking()
                                  on record.ExperimentId equals experiment.Id
                              where record.UserId == userId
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

            var dataset = await reader.ReadAsync(cancellationToken);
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

        private int CurrentUserId => int.Parse(
            User.FindFirstValue(ClaimTypes.NameIdentifier)!,
            CultureInfo.InvariantCulture);
    }
}