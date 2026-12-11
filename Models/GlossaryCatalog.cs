namespace YiFangLab.Models;

/// <summary>
/// 一个术语的静态内容。相关实验只存类型，标题与链接由控制器读数据库后补齐，
/// 这样实验改名或下线时术语页不会带着旧标题。
/// </summary>
public sealed record GlossaryTerm(
    string Slug,
    string Term,
    string English,
    string Category,
    string Summary,
    IReadOnlyList<string> Paragraphs,
    IReadOnlyList<ExperimentType> RelatedTypes);

/// <summary>
/// 术语表的静态只读内容。文案只解释方法和指标，不涉及功效、诊疗或用药结论。
/// </summary>
public static class GlossaryCatalog
{
    public const string CategoryRegression = "回归基础";
    public const string CategorySplit = "数据划分";
    public const string CategoryTree = "树模型";
    public const string CategoryEvaluation = "模型评估";

    public static IReadOnlyList<string> Categories { get; } =
    [
        CategoryRegression,
        CategorySplit,
        CategoryTree,
        CategoryEvaluation
    ];

    public static IReadOnlyList<GlossaryTerm> Terms { get; } =
    [
        new(
            "linear-regression",
            "线性回归",
            "Linear Regression",
            CategoryRegression,
            "用一条直线描述两个数值变量之间的大致关系。",
            [
                "线性回归假设目标值大致随特征线性变化，写成 ŷ = a·x + b，其中 a 是斜率、b 是截距。",
                "实验一里 x 是剂量下限，y 是剂量上限。拖动斜率和截距，就是在找让残差平方和最小的那组参数。",
                "线性回归给出的是数据里的近似趋势，不代表因果。换一个数据范围，斜率和截距都可能变。"
            ],
            [ExperimentType.LinearFit, ExperimentType.TrainTestSplit]),
        new(
            "mse",
            "均方误差（MSE）",
            "Mean Squared Error",
            CategoryRegression,
            "预测值与真实值之差的平方的平均数，数值越小说明预测越贴近数据。",
            [
                "先算每个样本的残差，再把残差平方、求平均，就得到均方误差（MSE）。平方可以避免正负误差互相抵消，也会放大较大的误差。",
                "实验一拖动直线时，MSE 会实时变化；实验三和实验四则用它比较不同阈值下规则的好坏。",
                "MSE 只能在同一份数据、同一套口径下比较。换了样本范围，数值大小不再可比。"
            ],
            [ExperimentType.LinearFit, ExperimentType.DecisionTreeSingleFeature]),
        new(
            "r2",
            "决定系数（R²）",
            "Coefficient of Determination",
            CategoryRegression,
            "模型解释了目标值波动中的多大比例，通常写作 R²。",
            [
                "R² 等于 1 减去残差平方和与总平方和的比值。越接近 1，说明直线解释的波动越多；接近 0 时，效果和直接用平均值预测差不多。",
                "如果 R² 是负数，说明模型的预测比直接用平均值还差。",
                "R² 高只代表对这份数据拟合得好，不代表换一批数据还能预测准。判断模型仍要结合测试集或交叉验证的结果。"
            ],
            [ExperimentType.LinearFit]),
        new(
            "training-set",
            "训练集",
            "Training Set",
            CategorySplit,
            "用来拟合参数的那部分样本。",
            [
                "把样本分成训练集和测试集时，训练集负责让模型学习参数或规则。",
                "实验二里，训练集用来找直线；实验三、四里，训练集用来挑阈值。",
                "训练集上的误差通常会比测试集小，因为它参与了参数选择。只看训练集结果容易高估模型。"
            ],
            [ExperimentType.TrainTestSplit, ExperimentType.LinearFit]),
        new(
            "test-set",
            "测试集",
            "Test Set",
            CategorySplit,
            "不参与拟合、只用来检验效果的那部分样本。",
            [
                "测试集在训练过程中保持不动，用来模拟模型遇到新数据时的表现。",
                "实验二用测试集计算预测误差，再和训练集对比。两者差距过大，往往是在提醒过拟合。",
                "划分要尽量随机，并且固定随机种子，这样多次实验之间才方便对比。"
            ],
            [ExperimentType.TrainTestSplit]),
        new(
            "decision-tree",
            "决策树",
            "Decision Tree",
            CategoryTree,
            "用一连串是或否的判断，把样本分到不同叶子的模型。",
            [
                "决策树的每个内部节点做一次特征阈值判断，样本沿分支往下走，最后到达叶子得到类别。",
                "实验三的树只分裂一次：四气评分是否大于阈值。规则少，所以一眼能看懂，也容易在课堂上讨论。",
                "实验四在辛味分支再加一层剂量判断：剂量上限超过阈值就改判非辛味。切错叶子会更差，切对也只是小幅提升。"
            ],
            [ExperimentType.DecisionTreeSingleFeature, ExperimentType.DecisionTreeTwoFeatures]),
        new(
            "threshold",
            "阈值",
            "Threshold",
            CategoryTree,
            "把连续数值切成两类的分界点。",
            [
                "实验三拖动四气评分阈值：评分超过阈值判为辛味，否则判为非辛。阈值左右移动，会同时改变漏判和误判的数量。",
                "选阈值不能只看准确率。若两类样本数量悬殊，准确率会被多数类撑高，这时更要看混淆矩阵和两类错误的比例。",
                "阈值是一条人为划定的线，数据换了，最佳阈值也可能跟着变。"
            ],
            [ExperimentType.DecisionTreeSingleFeature, ExperimentType.DecisionTreeTwoFeatures]),
        new(
            "confusion-matrix",
            "混淆矩阵",
            "Confusion Matrix",
            CategoryEvaluation,
            "把预测结果和真实类别交叉计数得到的表格。",
            [
                "二分类的混淆矩阵有四个格子：真阳性 TP、假阳性 FP、真阴性 TN、假阴性 FN。",
                "实验三的官方结果是 [[305, 65], [81, 140]]，意思是 81 个辛味样本被漏判，65 个非辛样本被误判。",
                "只看一个准确率数字，很难知道错在哪一类；把矩阵读一遍，才知道下一步该往哪个方向调。"
            ],
            [ExperimentType.DecisionTreeSingleFeature, ExperimentType.DecisionTreeTwoFeatures]),
        new(
            "overfitting",
            "过拟合",
            "Overfitting",
            CategoryEvaluation,
            "模型把训练数据里的偶然细节也学了进去，换新数据就变差。",
            [
                "常见表现是训练集误差很小、测试集误差明显更大。树越深、参数越多、样本越少，越容易出现。",
                "实验四加一层之后，准确率并没有明显提高，这提醒我们：结构更复杂不等于效果更好。",
                "缓解办法包括增加样本、用交叉验证评估、限制模型复杂度，以及不要在测试集上反复调参。"
            ],
            [ExperimentType.TrainTestSplit, ExperimentType.DecisionTreeTwoFeatures]),
        new(
            "cross-validation",
            "交叉验证",
            "Cross-Validation",
            CategoryEvaluation,
            "把数据轮流切块，每次留一块做检验，减少单次划分的偶然性。",
            [
                "k 折交叉验证把样本分成 k 份，轮流用其中一份做测试、其余做训练，最后把 k 次结果取平均。",
                "实验三、四数据文件里的官方指标，就是用固定随机种子的 5 折交叉验证得到的。",
                "交叉验证不会创造新数据，只是让评估更稳定。反复用同一份数据调参，结果仍会偏乐观。"
            ],
            [ExperimentType.DecisionTreeSingleFeature, ExperimentType.DecisionTreeTwoFeatures])
    ];

    public static GlossaryTerm? Find(string? slug) =>
        Terms.FirstOrDefault(term =>
            string.Equals(term.Slug, slug, StringComparison.OrdinalIgnoreCase));

    public static GlossaryTerm Random() =>
        Terms[System.Random.Shared.Next(Terms.Count)];
}
