using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using YiFangLab.Models;

namespace YiFangLab.Data;

public static class SeedData
{
    private const string DatasetPath = "Data/Labs/linear-fit-pharmacopoeia-2020.json";

    private static readonly (string Account, string Password, UserRole Role, string DisplayName)[] SeedAccounts =
    [
        ("admin", "Admin1234", UserRole.Admin, "管理员"),
        ("student", "Student1234", UserRole.Student, "演示同学")
    ];

    public static async Task InitializeAsync(
        AppDbContext db,
        IFileProvider files,
        CancellationToken cancellationToken = default)
    {
        var dataset = await EnsureLinearFitDatasetAsync(db, files, cancellationToken);
        await EnsureSeedAccountsAsync(db, cancellationToken);
        await EnsureExperimentsAsync(db, dataset.Id, cancellationToken);
        await EnsureDemoContentAsync(db, cancellationToken);
    }

    private static async Task<Dataset> EnsureLinearFitDatasetAsync(
        AppDbContext db,
        IFileProvider files,
        CancellationToken cancellationToken)
    {
        var dataset = await db.Datasets
            .FirstOrDefaultAsync(item => item.Name == "中国药典 2020 年版一部", cancellationToken);

        if (dataset is not null)
        {
            return dataset;
        }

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
        return dataset;
    }

    private static async Task EnsureSeedAccountsAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        var hasher = new PasswordHasher<AppUser>();

        foreach (var seed in SeedAccounts)
        {
            var user = await db.Users
                .Include(item => item.Profile)
                .FirstOrDefaultAsync(item => item.Account == seed.Account, cancellationToken);

            if (user is null)
            {
                user = new AppUser
                {
                    Account = seed.Account,
                    PasswordHash = string.Empty,
                    Role = seed.Role,
                    Status = AccountStatus.Active,
                    Profile = new UserProfile { DisplayName = seed.DisplayName }
                };
                user.PasswordHash = hasher.HashPassword(user, seed.Password);
                db.Users.Add(user);
            }
            else if (user.Profile is null)
            {
                user.Profile = new UserProfile { UserId = user.Id, DisplayName = seed.DisplayName };
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task EnsureExperimentsAsync(AppDbContext db, int datasetId, CancellationToken cancellationToken)
    {
        if (!await db.Experiments.AnyAsync(item => item.Type == ExperimentType.LinearFit, cancellationToken))
        {
            db.Experiments.Add(new Experiment
            {
                DatasetId = datasetId,
                Title = "拟合一条直线",
                Type = ExperimentType.LinearFit,
                SortOrder = 1,
                Summary = "拖动斜率和截距，让直线贴近药典剂量区间散点。",
                Status = PublishStatus.Published
            });
        }

        if (!await db.Experiments.AnyAsync(item => item.Type == ExperimentType.TrainTestSplit, cancellationToken))
        {
            db.Experiments.Add(new Experiment
            {
                DatasetId = datasetId,
                Title = "训练集与测试集",
                Type = ExperimentType.TrainTestSplit,
                SortOrder = 2,
                Summary = "用训练集拟合直线，再用测试集检验预测误差。",
                Status = PublishStatus.Published
            });
        }

        if (!await db.Experiments.AnyAsync(item => item.Type == ExperimentType.DecisionTreeSingleFeature, cancellationToken))
        {
            db.Experiments.Add(new Experiment
            {
                Title = "辛味药材小树",
                Type = ExperimentType.DecisionTreeSingleFeature,
                SortOrder = 3,
                Summary = "拖动四气阈值，看一棵只分裂一次的树如何区分辛味药材。",
                Status = PublishStatus.Published
            });
        }

        if (!await db.Experiments.AnyAsync(item => item.Type == ExperimentType.DecisionTreeTwoFeatures, cancellationToken))
        {
            db.Experiments.Add(new Experiment
            {
                Title = "多一层会更好吗",
                Type = ExperimentType.DecisionTreeTwoFeatures,
                SortOrder = 4,
                Summary = "给树加一层，用剂量再分一次，看看准确率会不会更高。",
                Status = PublishStatus.Published
            });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task EnsureDemoContentAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        var student = await db.Users
            .FirstAsync(item => item.Account == "student", cancellationToken);
        var linearFit = await db.Experiments
            .FirstAsync(item => item.Type == ExperimentType.LinearFit, cancellationToken);
        var trainTest = await db.Experiments
            .FirstAsync(item => item.Type == ExperimentType.TrainTestSplit, cancellationToken);
        var decisionTree = await db.Experiments
            .FirstAsync(item => item.Type == ExperimentType.DecisionTreeSingleFeature, cancellationToken);

        var firstComment = await EnsureCommentAsync(
            db,
            linearFit.Id,
            student.Id,
            "拖动斜率的时候能明显看到散点整体往直线靠，比只看公式直观多了。",
            null,
            cancellationToken);

        await EnsureCommentAsync(
            db,
            linearFit.Id,
            student.Id,
            "一开始我把截距调得太大，误差反而变大，后来才明白截距也要跟着数据走。",
            null,
            cancellationToken);

        await EnsureCommentAsync(
            db,
            linearFit.Id,
            student.Id,
            "原来最小二乘线不是随便画的，是让误差平方和最小的那条，课上没讲这么细。",
            null,
            cancellationToken);

        if (firstComment is not null)
        {
            await EnsureCommentAsync(
                db,
                linearFit.Id,
                student.Id,
                "同感，我先把斜率调到接近 2，再微调截距，MSE 降得很快。",
                firstComment.Id,
                cancellationToken);
        }

        await EnsureCommentAsync(
            db,
            trainTest.Id,
            student.Id,
            "训练集误差小、测试集误差大，这个差别让我第一次直观感受到过拟合。",
            null,
            cancellationToken);

        await EnsureCommentAsync(
            db,
            trainTest.Id,
            student.Id,
            "固定随机种子之后每次划分都一样，和同学对比结果时方便很多。",
            null,
            cancellationToken);

        await EnsureNoteAsync(
            db,
            linearFit.Id,
            student.Id,
            "最小二乘法复习笔记",
            "把残差、平方和与均方误差的关系按自己的理解理了一遍。",
            "最小二乘法要找一条直线，让所有样本的残差平方和最小。残差是真实值和预测值的差，平方之后正负误差不会互相抵消。残差平方和除以样本数就是均方误差，所以样本固定时，两者的大小关系是一致的。动手拖动斜率和截距时，可以边看 MSE 边调整，比只背公式更容易记住参数变化的方向。",
            cancellationToken);

        await EnsureNoteAsync(
            db,
            decisionTree.Id,
            student.Id,
            "一次分裂的阈值观察",
            "记录四气阈值变化时准确率和混淆矩阵的观察。",
            "辛味药材小树只用一个特征做分裂，阈值往左往右移动时，准确率会先升后降。把每一档阈值对应的混淆矩阵记下来，可以发现漏判和误判的数量在互相交换。单层树的规则很直观，但它只能沿一个方向切分数据，遇到两类样本混在一起的区间就很难再分开。这也提醒我，准确率数字背后要看具体错在哪一类。",
            cancellationToken);

        if (!await db.ExperimentBookmarks.AnyAsync(
                item => item.ExperimentId == linearFit.Id && item.UserId == student.Id,
                cancellationToken))
        {
            db.ExperimentBookmarks.Add(new ExperimentBookmark
            {
                ExperimentId = linearFit.Id,
                UserId = student.Id
            });
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private static async Task<ExperimentComment?> EnsureCommentAsync(
        AppDbContext db,
        int experimentId,
        int authorId,
        string body,
        int? parentId,
        CancellationToken cancellationToken)
    {
        var existing = await db.ExperimentComments.FirstOrDefaultAsync(
            item => item.ExperimentId == experimentId
                && item.AuthorId == authorId
                && item.ParentId == parentId
                && item.Body == body,
            cancellationToken);

        if (existing is not null)
        {
            return existing;
        }

        var comment = new ExperimentComment
        {
            ExperimentId = experimentId,
            AuthorId = authorId,
            ParentId = parentId,
            Body = body,
            Status = ContentStatus.Visible
        };

        db.ExperimentComments.Add(comment);
        await db.SaveChangesAsync(cancellationToken);
        return comment;
    }

    private static async Task EnsureNoteAsync(
        AppDbContext db,
        int experimentId,
        int authorId,
        string title,
        string summary,
        string body,
        CancellationToken cancellationToken)
    {
        if (await db.ExperimentNotes.AnyAsync(
                item => item.AuthorId == authorId && item.ExperimentId == experimentId && item.Title == title,
                cancellationToken))
        {
            return;
        }

        db.ExperimentNotes.Add(new ExperimentNote
        {
            ExperimentId = experimentId,
            AuthorId = authorId,
            Title = title,
            Summary = summary,
            Body = body,
            Visibility = NoteVisibility.Public,
            Status = ContentStatus.Visible
        });

        await db.SaveChangesAsync(cancellationToken);
    }
}
