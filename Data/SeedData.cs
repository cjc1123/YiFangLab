using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using YiFangLab.Models;

namespace YiFangLab.Data;

public static class SeedData
{
    private const string DatasetPath = "Data/Labs/linear-fit-pharmacopoeia-2020.json";

    // 两个管理员各配一张主题头像；六个演示同学共用「头像主题名」，账号密码按序号递增，方便课上轮流登录演示。
    private static readonly (string Account, string Password, UserRole Role, string DisplayName, string? Avatar)[] SeedAccounts =
    [
        ("admin", "Admin1234", UserRole.Admin, "管理员", "wwwroot/images/admins/yifang-admin-blue-orbit.png"),
        ("admin2", "Admin2", UserRole.Admin, "管理员二号", "wwwroot/images/admins/yifang-admin-jade-window.png"),
        ("student1", "Student1", UserRole.Student, "银杏", "wwwroot/images/classmates/yifang-avatar-ginkgo.png"),
        ("student2", "Student2", UserRole.Student, "薄荷", "wwwroot/images/classmates/yifang-avatar-mint.png"),
        ("student3", "Student3", UserRole.Student, "荷花", "wwwroot/images/classmates/yifang-avatar-lotus.png"),
        ("student4", "Student4", UserRole.Student, "枸杞", "wwwroot/images/classmates/yifang-avatar-goji.png"),
        ("student5", "Student5", UserRole.Student, "菊花", "wwwroot/images/classmates/yifang-avatar-chrysanthemum.png"),
        ("student6", "Student6", UserRole.Student, "陈皮", "wwwroot/images/classmates/yifang-avatar-tangerine-peel.png")
    ];

    public static async Task InitializeAsync(
        AppDbContext db,
        IFileProvider files,
        CancellationToken cancellationToken = default)
    {
        var dataset = await EnsureLinearFitDatasetAsync(db, files, cancellationToken);
        await EnsureSeedAccountsAsync(db, files, cancellationToken);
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

    private static async Task EnsureSeedAccountsAsync(
        AppDbContext db,
        IFileProvider files,
        CancellationToken cancellationToken)
    {
        var hasher = new PasswordHasher<AppUser>();

        // 旧版的单个演示账号 student 改名为 student1，保留它名下的评论、笔记和收藏。
        // 这里要连同 Profile 一起加载，否则下一轮按 student1 查回来时导航属性为空，会重复建档案。
        var legacy = await db.Users
            .Include(item => item.Profile)
            .FirstOrDefaultAsync(item => item.Account == "student", cancellationToken);
        if (legacy is not null
            && !await db.Users.AnyAsync(item => item.Account == "student1", cancellationToken))
        {
            legacy.Account = "student1";
            legacy.PasswordHash = hasher.HashPassword(legacy, "Student1");
            await db.SaveChangesAsync(cancellationToken);
        }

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

            await db.SaveChangesAsync(cancellationToken);

            var profile = user.Profile!;
            // 旧版演示账号的昵称统一换成头像主题名；用户自己改过的昵称不动。
            if (string.IsNullOrWhiteSpace(profile.DisplayName) || profile.DisplayName == "演示同学")
            {
                profile.DisplayName = seed.DisplayName;
                await db.SaveChangesAsync(cancellationToken);
            }

            // 只在还没有头像时写入，避免覆盖用户自己上传的图片。
            if (profile.AvatarData is not null || seed.Avatar is null)
            {
                continue;
            }

            var file = files.GetFileInfo(seed.Avatar);
            if (!file.Exists)
            {
                continue;
            }

            await using var stream = file.CreateReadStream();
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, cancellationToken);
            profile.AvatarData = buffer.ToArray();
            profile.AvatarContentType = "image/png";
            profile.AvatarUpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }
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
        var student1 = await db.Users.FirstAsync(item => item.Account == "student1", cancellationToken);
        var student2 = await db.Users.FirstAsync(item => item.Account == "student2", cancellationToken);
        var student3 = await db.Users.FirstAsync(item => item.Account == "student3", cancellationToken);
        var student4 = await db.Users.FirstAsync(item => item.Account == "student4", cancellationToken);
        var student5 = await db.Users.FirstAsync(item => item.Account == "student5", cancellationToken);
        var student6 = await db.Users.FirstAsync(item => item.Account == "student6", cancellationToken);
        var admin = await db.Users
            .FirstAsync(item => item.Account == "admin", cancellationToken);
        var linearFit = await db.Experiments
            .FirstAsync(item => item.Type == ExperimentType.LinearFit, cancellationToken);
        var trainTest = await db.Experiments
            .FirstAsync(item => item.Type == ExperimentType.TrainTestSplit, cancellationToken);
        var decisionTree = await db.Experiments
            .FirstAsync(item => item.Type == ExperimentType.DecisionTreeSingleFeature, cancellationToken);
        var treeDepth = await db.Experiments
            .FirstAsync(item => item.Type == ExperimentType.DecisionTreeTwoFeatures, cancellationToken);

        // 讨论区种子内容：12 条同学评论分给 6 个演示账号，每人 2 条，管理员负责标了 admin 的 3 条回复。
        await EnsureCommentAsync(
            db,
            linearFit.Id,
            student1.Id,
            "手动调参调出强迫症了，斜率拉到 1.93、截距 1.41 左右 MSE 降不下去了感觉找到最优解了，点开最小二乘线一看几乎完全重合，手搓逼近成功。",
            null,
            cancellationToken);

        var fitRootSquare = await EnsureCommentAsync(
            db,
            linearFit.Id,
            student2.Id,
            "为什么 MSE 要用残差平方而不是绝对值平均。平方除了避开正负抵消之外，是不是还会把极端大剂量药材的误差放大得特别厉害？",
            null,
            cancellationToken);

        if (fitRootSquare is not null)
        {
            await EnsureCommentAsync(
                db,
                linearFit.Id,
                student3.Id,
                "确实，平方项对离群程度大的残差惩罚更重，所以拟合时模型会更愿意向离群点“妥协”一点；如果离群值太多，有时候看 MAE 会更稳健。",
                fitRootSquare.Id,
                cancellationToken);

            await EnsureCommentAsync(
                db,
                linearFit.Id,
                student4.Id,
                "我刚刚查了AI，这里给误差套平方主要有这几层意义：\n"
                + "可导：平方函数光滑，便于求导和优化，最小二乘也更容易得到解析解。\n"
                + "统计：在噪声近似高斯（正态分布）时，最小化平方误差和极大似然估计是一致的。\n"
                + "放大误差：平方会放大较大的残差，让模型更重视明显偏离的样本。\n"
                + "牺牲稳健性：大误差权重更高，所以遇到离群点时，模型可能会向离群点妥协。\n"
                + "几何直观：平方误差在参数空间里形成光滑等值线，也方便和 L1/L2 正则化约束放在一起理解。",
                fitRootSquare.Id,
                cancellationToken);
        }

        var fitRootCheer = await EnsureCommentAsync(
            db,
            linearFit.Id,
            student5.Id,
            "666",
            null,
            cancellationToken);

        if (fitRootCheer is not null)
        {
            await EnsureCommentAsync(
                db,
                linearFit.Id,
                admin.Id,
                "无效评论不加平时分哈同学，好歹说说你 MSE 压到多少了（",
                fitRootCheer.Id,
                cancellationToken);
        }

        var splitRootQuestion = await EnsureCommentAsync(
            db,
            trainTest.Id,
            student6.Id,
            "有个小疑问：用固定随机种子按 8:2 切一次训练集和测试集，如果刚好那 120 条测试集里碰巧少了几个大剂量样本，算出来的测试 MSE 是不是会有运气成分？",
            null,
            cancellationToken);

        if (splitRootQuestion is not null)
        {
            await EnsureCommentAsync(
                db,
                trainTest.Id,
                student2.Id,
                "问到点子上了，单次留出划分确实会受随机切分影响，所以实际做模型评估时更常看多次划分平均或交叉验证，这里固定种子主要是方便大家复现同一组对照。",
                splitRootQuestion.Id,
                cancellationToken);
        }

        await EnsureCommentAsync(
            db,
            trainTest.Id,
            student3.Id,
            "本来以为测试集 MSE 肯定比训练集大，结果我这组测试集误差反而更小？差点以为自己点反了按钮。",
            null,
            cancellationToken);

        await EnsureCommentAsync(
            db,
            decisionTree.Id,
            student4.Id,
            "总感觉“准确率”这个指标在类别不平衡的时候有点糊涂——像这批数据非辛味占 62.6%，随便全猜非辛味都能拿 62.6%，查准率和查全率拆开看其实更清楚。",
            null,
            cancellationToken);

        var pungentRootCoding = await EnsureCommentAsync(
            db,
            decisionTree.Id,
            student5.Id,
            "把寒、凉、平、温、热映射成 −2 到 2 的数字，其实默认了相邻等级之间的“距离”是相等的，但中医四气本身是定性分级，直接当连续数值做阈值切分算不算一种简化假设？",
            null,
            cancellationToken);

        if (pungentRootCoding is not null)
        {
            await EnsureCommentAsync(
                db,
                decisionTree.Id,
                admin.Id,
                "确实算，这是一个典型的工程建模近似：先把定性属性编码成数值才能套用数值阈值切分，代价是隐含了等距/单调假设，所以结果只能当作统计参考。",
                pungentRootCoding.Id,
                cancellationToken);
        }

        var depthRootCv = await EnsureCommentAsync(
            db,
            treeDepth.Id,
            student6.Id,
            "看交叉验证说明时注意到，它是固定第一层和“辛味”分支后再重拟合第二层阈值；如果连“选哪条分支”也放开一起搜，加层后是不是更容易过拟合？",
            null,
            cancellationToken);

        if (depthRootCv is not null)
        {
            await EnsureCommentAsync(
                db,
                treeDepth.Id,
                admin.Id,
                "非常敏锐，搜索空间变大后“碰巧找到好切点”的概率也会跟着上升，所以严格评估泛化时最好把特征/分支选择也包进验证流程里。",
                depthRootCv.Id,
                cancellationToken);
        }

        await EnsureCommentAsync(
            db,
            treeDepth.Id,
            student1.Id,
            "折腾半天阈值，准确率只从 75.3% 涨到 77.0%，净赚 10 条样本",
            null,
            cancellationToken);

        await EnsureNoteAsync(
            db,
            linearFit.Id,
            student1.Id,
            "最小二乘法复习笔记",
            "把残差、平方和与均方误差的关系按自己的理解理了一遍。",
            "最小二乘法要找一条直线，让所有样本的残差平方和最小。残差是真实值和预测值的差，平方之后正负误差不会互相抵消。残差平方和除以样本数就是均方误差，所以样本固定时，两者的大小关系是一致的。动手拖动斜率和截距时，可以边看 MSE 边调整，比只背公式更容易记住参数变化的方向。",
            cancellationToken);

        await EnsureNoteAsync(
            db,
            decisionTree.Id,
            student1.Id,
            "一次分裂的阈值观察",
            "记录四气阈值变化时准确率和混淆矩阵的观察。",
            "辛味药材小树只用一个特征做分裂，阈值往左往右移动时，准确率会先升后降。把每一档阈值对应的混淆矩阵记下来，可以发现漏判和误判的数量在互相交换。单层树的规则很直观，但它只能沿一个方向切分数据，遇到两类样本混在一起的区间就很难再分开。这也提醒我，准确率数字背后要看具体错在哪一类。",
            cancellationToken);

        if (!await db.ExperimentBookmarks.AnyAsync(
                item => item.ExperimentId == linearFit.Id && item.UserId == student1.Id,
                cancellationToken))
        {
            db.ExperimentBookmarks.Add(new ExperimentBookmark
            {
                ExperimentId = linearFit.Id,
                UserId = student1.Id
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
