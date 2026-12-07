using System.Globalization;
using System.Security.Claims;
using System.Text;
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
            return View(TrainTestSplit.FromDataset(await reader.ReadAsync(cancellationToken)));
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

        [HttpGet]
        public async Task<IActionResult> Export(CancellationToken cancellationToken)
        {
            var split = TrainTestSplit.FromDataset(await reader.ReadAsync(cancellationToken));
            var builder = new StringBuilder("药典条目,划分,剂量下限(g),剂量上限(g)\r\n");
            AppendRows(builder, split.Train, "训练");
            AppendRows(builder, split.Test, "测试");

            var payload = Encoding.UTF8.GetPreamble()
                .Concat(Encoding.UTF8.GetBytes(builder.ToString()))
                .ToArray();

            return File(payload, "text/csv; charset=utf-8", "linear-fit-train-test.csv");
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
                builder.Append('"')
                    .Append(sample.Name.Replace("\"", "\"\""))
                    .Append("\",")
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