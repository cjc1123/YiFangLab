using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using YiFangLab.Models;

namespace YiFangLab.Data;

public static class SeedData
{
    private const string DatasetPath = "Data/Labs/linear-fit-pharmacopoeia-2020.json";

    public static async Task InitializeAsync(
        AppDbContext db,
        IFileProvider files,
        CancellationToken cancellationToken = default)
    {
        var dataset = await db.Datasets
            .FirstOrDefaultAsync(item => item.Name == "中国药典 2020 年版一部", cancellationToken);

        if (dataset is null)
        {
            dataset = new Dataset
            {
                Name = "中国药典 2020 年版一部",
                Version = "2020",
                Category = DatasetCategory.RealData,
                FilePath = DatasetPath,
                FieldDescription = "药材和饮片条目，字段为剂量下限（g）与剂量上限（g）。",
                Status = PublishStatus.Published
            };

            var file = files.GetFileInfo(DatasetPath);
            if (file.Exists)
            {
                await using var stream = file.CreateReadStream();
                var content = await JsonSerializer.DeserializeAsync<LinearFitDataset>(
                    stream, JsonSerializerOptions.Web, cancellationToken);
                dataset.RecordCount = content?.Samples.Length ?? 0;
            }

            db.Datasets.Add(dataset);
            db.DataSources.Add(new DataSource
            {
                Dataset = dataset,
                Name = "国家药典委员会 · 2020 年版在线数据库",
                Url = "https://ydz.chp.org.cn/#/database?bookId=1",
                Note = "「药材和饮片」616 个词条，按用法与用量提取首个内服克数区间。"
            });

            await db.SaveChangesAsync(cancellationToken);
        }

        if (!await db.Experiments.AnyAsync(item => item.Type == ExperimentType.LinearFit, cancellationToken))
        {
            db.Experiments.Add(new Experiment
            {
                DatasetId = dataset.Id,
                Title = "拟合一条直线",
                Type = ExperimentType.LinearFit,
                SortOrder = 1,
                Summary = "拖动斜率和截距，让直线贴近药典剂量区间散点。",
                Status = PublishStatus.Published
            });

            await db.SaveChangesAsync(cancellationToken);
        }

        if (!await db.Experiments.AnyAsync(item => item.Type == ExperimentType.TrainTestSplit, cancellationToken))
        {
            db.Experiments.Add(new Experiment
            {
                DatasetId = dataset.Id,
                Title = "训练集与测试集",
                Type = ExperimentType.TrainTestSplit,
                SortOrder = 2,
                Summary = "用训练集拟合直线，再用测试集检验预测误差。",
                Status = PublishStatus.Published
            });

            await db.SaveChangesAsync(cancellationToken);
        }
    }
}