using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;

namespace YiFangLab.Controllers
{
    public class HomeController(AppDbContext db) : Controller
    {
        [HttpGet]
        public async Task<IActionResult> Index(CancellationToken cancellationToken)
        {
            return View(await LoadSummaryAsync(cancellationToken));
        }

        [HttpGet]
        public async Task<IActionResult> Stats(CancellationToken cancellationToken)
        {
            return View(await LoadSummaryAsync(cancellationToken));
        }

        [HttpGet]
        public IActionResult About()
        {
            return View();
        }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }

        private async Task<HomeSummaryViewModel> LoadSummaryAsync(CancellationToken cancellationToken)
        {
            var datasetCount = await db.Datasets.CountAsync(
                item => item.Status == PublishStatus.Published, cancellationToken);
            var experimentCount = await db.Experiments.CountAsync(
                item => item.Status == PublishStatus.Published, cancellationToken);
            var recordCount = await db.ExperimentRecords.CountAsync(cancellationToken);

            return new HomeSummaryViewModel(datasetCount, experimentCount, recordCount);
        }
    }
}