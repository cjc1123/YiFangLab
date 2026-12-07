using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;

namespace YiFangLab.Controllers
{
    /// <summary>
    /// 首页与站点信息：首页宣传与统计、站点统计页、关于页和统一错误页。
    /// 统计数字来自数据库中的数据集、实验和实验记录计数。
    /// </summary>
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