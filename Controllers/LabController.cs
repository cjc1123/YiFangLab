using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;
using YiFangLab.Services;

namespace YiFangLab.Controllers
{
    public class LabController(AppDbContext db) : AccountPageBase(db)
    {
        [HttpGet]
        public async Task<IActionResult> Index(CancellationToken cancellationToken)
        {
            var publishedExperiments = await Db.Experiments
                .CountAsync(item => item.Status == PublishStatus.Published, cancellationToken);
            var completedRecords = await Db.ExperimentRecords.CountAsync(cancellationToken);

            return View(new LabIndexViewModel(publishedExperiments, completedRecords));
        }

        [HttpGet]
        public IActionResult Guide()
        {
            return View();
        }

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Progress(CancellationToken cancellationToken)
        {
            var userId = CurrentUserId;
            var rows = await (from record in Db.ExperimentRecords.AsNoTracking()
                              join experiment in Db.Experiments.AsNoTracking()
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
    }
}