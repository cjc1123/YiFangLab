using YiFangLab.Models;

namespace YiFangLab.Services;

/// <summary>一道单选题。CorrectIndex 是 Options 的下标，Explanation 为提交后展示的一句解析。</summary>
public sealed record QuizQuestion(
    int Id,
    ExperimentType Experiment,
    string ExperimentLabel,
    string Prompt,
    IReadOnlyList<string> Options,
    int CorrectIndex,
    string Explanation);

/// <summary>
/// 知识小测的固定题库：六道单选题，覆盖四个实验。
/// 静态只读，不读数据库；提交记录由 QuizController 写入 QuizAttempts。
/// </summary>
public static class QuizBank
{
    public const int OriginalVersion = 1;
    public const int CurrentVersion = 2;

    public static IReadOnlyList<QuizQuestion> Questions { get; } =
    [
        new QuizQuestion(
            1,
            ExperimentType.LinearFit,
            "线性拟合",
            "在线性拟合实验里，拖动斜率与截距时，页面上的 MSE 指的是什么？",
            [
                "预测值与真实值之差的绝对值的平均",
                "预测值与真实值之差的平方的平均",
                "模型里参数的个数",
                "训练样本的总数"
            ],
            1,
            "MSE 是均方误差：先把每个样本的残差平方，再取平均。平方让正负误差不会互相抵消。"),

        new QuizQuestion(
            2,
            ExperimentType.LinearFit,
            "线性拟合",
            "R²（决定系数）越接近 1，一般说明什么？",
            [
                "直线解释了数据中大部分波动",
                "模型用到的参数更多",
                "训练样本数量更大",
                "数据一定来自真实采集"
            ],
            0,
            "R² 接近 1 表示残差平方和相对总平方和很小，直线对数据波动的解释程度较高；它不说明参数多少或数据来源。"),

        new QuizQuestion(
            3,
            ExperimentType.TrainTestSplit,
            "训练集与测试集",
            "为什么要把数据分成训练集和测试集？",
            [
                "让可用的数据变得更多",
                "用没有参与拟合的数据检验模型的泛化表现",
                "保证 MSE 一定会变小",
                "减少数据集中字段的数量"
            ],
            1,
            "训练集负责拟合，测试集负责检验。测试集误差明显大于训练集时，往往提示模型在训练数据上过拟合。"),

        new QuizQuestion(
            4,
            ExperimentType.DecisionTreeSingleFeature,
            "辛味药材小树",
            "辛味小树只按四气分数分裂。阈值取 0.25 时，页面给出的准确率大约是多少？",
            [
                "约 50%",
                "约 62.6%",
                "约 75.3%",
                "约 95%"
            ],
            2,
            "阈值 0.25 时准确率约 75.3%，而全部判成非辛的基线约 62.6%。树比基线高，但仍会漏掉一部分辛味样本。"),

        new QuizQuestion(
            5,
            ExperimentType.DecisionTreeSingleFeature,
            "辛味药材小树",
            "混淆矩阵里的 FN（漏判）表示哪一种情况？",
            [
                "实际是辛味，却被判成非辛",
                "实际是非辛，却被判成辛味",
                "实际与预测都判成辛味",
                "实际与预测都判成非辛"
            ],
            0,
            "FN 是 false negative，即漏判：真正的辛味样本被树判成了非辛。漏判多时，要看看阈值是不是设得偏了。"),

        new QuizQuestion(
            6,
            ExperimentType.DecisionTreeTwoFeatures,
            "多一层会更好吗",
            "把剂量判断加到不同的叶子上，页面上的结果更接近哪一种？",
            [
                "不管切在哪，准确率都一定明显提升",
                "不管切在哪，准确率都一定比一层低",
                "切错叶子会大幅变差，切对叶子也只小幅提升",
                "加层后的准确率与层数无关"
            ],
            2,
            "切在非辛叶上，准确率从 75.3% 单调掉到 42.5%；切在辛味叶上，最佳 77.0%，只比一层高 1.7 个百分点。树不是越深越好，关键看切在哪片叶子、哪个位置。")
    ];

    // 版本一和二的前五题相同。历史回看使用提交时的版本。
    private static readonly IReadOnlyList<QuizQuestion> OriginalQuestions =
    [
        .. Questions.Take(5),
        new QuizQuestion(
            6,
            ExperimentType.DecisionTreeTwoFeatures,
            "多一层会更好吗",
            "给树再加一层（按剂量上限再分裂）后，页面上的结论更接近哪一种？",
            [
                "准确率一定明显提升",
                "通常只有约 74%，没有明显提升",
                "准确率必然达到 100%",
                "两层树和线性回归完全等价"
            ],
            1,
            "两层树通常只有约 74%，并不比一层高。树不是越深越好，样本少时层数多反而更容易过拟合。")
    ];

    public static IReadOnlyList<QuizQuestion>? ForVersion(int version) => version switch
    {
        OriginalVersion => OriginalQuestions,
        CurrentVersion => Questions,
        _ => null
    };

    public static QuizQuestion? Find(int id) => Questions.FirstOrDefault(item => item.Id == id);
}
