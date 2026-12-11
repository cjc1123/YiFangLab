using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;
using YiFangLab.Services;

namespace YiFangLab.Controllers
{
    /// <summary>
    /// 实验工作台：四张实验入口卡、实验指南和登录用户的学习进度。
    /// 实验数量与累计记录数从数据库读取，四张卡分别跳到四个实验控制器。
    /// </summary>
    public class LabController(AppDbContext db) : AccountPageBase(db)
    {
        // 卡片文案按实验类型固定，发布状态从数据库读取，后台把实验改为 Draft 后这里随之显示「待开放」。
        private static readonly (ExperimentType Type, string Title, string Description, string Image, string ImageAlt, string Controller, string Action)[] CardDefinitions =
        [
            (ExperimentType.LinearFit, "线性回归", "调节斜率与截距，在散点图上拟合一条直线。",
                "linear-regression-preview.png", "散点分布在一条向右上方倾斜的拟合线两侧。", "LinearFit", "Index"),
            (ExperimentType.TrainTestSplit, "训练集与测试集", "用训练集拟合直线，再用测试集检验预测误差。",
                "train-test-preview.png", "散点图上一条拟合直线穿过实心点，空心点散落在两侧。", "TrainTest", "Index"),
            (ExperimentType.DecisionTreeSingleFeature, "辛味药材小树", "拖动四气阈值，看一棵只分裂一次的树如何区分辛味药材。",
                "single-feature-tree-preview.png", "一棵只按四气评分分裂一次的决策树示意图。", "DecisionTree", "Index"),
            (ExperimentType.DecisionTreeTwoFeatures, "多一层会更好吗", "给树加一层，用剂量再分一次，看看准确率会不会更高。",
                "two-feature-tree-preview.png", "一棵在辛味分支上按剂量再分裂一次的决策树示意图。", "TreeDepth", "Index")
        ];

        [HttpGet]
        public async Task<IActionResult> Index(CancellationToken cancellationToken)
        {
            var publishedExperiments = await Db.Experiments
                .CountAsync(item => item.Status == PublishStatus.Published, cancellationToken);
            var completedRecords = await Db.ExperimentRecords.CountAsync(cancellationToken);

            var statusByType = await Db.Experiments
                .AsNoTracking()
                .Select(item => new { item.Type, item.Status })
                .ToDictionaryAsync(item => item.Type, item => item.Status, cancellationToken);

            var cards = CardDefinitions
                .Select(card => new LabExperimentEntry(
                    card.Title,
                    card.Description,
                    card.Image,
                    card.ImageAlt,
                    card.Controller,
                    card.Action,
                    statusByType.GetValueOrDefault(card.Type) == PublishStatus.Published))
                .ToList();

            return View(new LabIndexViewModel(publishedExperiments, completedRecords, cards));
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