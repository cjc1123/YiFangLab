# 数据中心：数据来源与重建脚本

本目录保存各实验数据集的「从公开来源重建」脚本，用于审计数据不是手工编造的。
每个脚本都可重复运行：默认写数据文件，`--check` 只核对指标、不写文件。

- [`collect-linear-fit.py`](collect-linear-fit.py) / [`export-linear-fit.py`](export-linear-fit.py)：实验一/二线性拟合数据。
- [`build-pungency-dataset.py`](build-pungency-dataset.py)：实验三「辛味药材小树」与实验四「多一层会更好吗」共用的 591 条数据集。

---

## 辛味决策树数据集（实验三 / 实验四）

### 产物与运行

| 项目 | 内容 |
|---|---|
| 脚本 | `docs/data-provenance/build-pungency-dataset.py` |
| 输出 | `Data/Labs/pungency-tree-591.json` |
| 输入 | `Data/Labs/linear-fit-pharmacopoeia-2020.json` 的 599 个 `entryId` |
| 只核对 | `python docs/data-provenance/build-pungency-dataset.py --check` |
| 生成 | `python docs/data-provenance/build-pungency-dataset.py` |

脚本只用 Python 标准库 + numpy + scikit-learn（本机实测 Python 3.10.6、numpy 2.2.6、
scikit-learn 1.7.2）。原始 API 响应按 `entry-{id}.json` 缓存在系统临时目录
`%TEMP%/yifanglab-chp-2020-entry-cache`，不写入仓库；缓存齐全后重跑不再访问网络。
脚本对每条响应校验 `data.entryId` 与请求 id 一致、`bookId == 1`。

> 抓取注意：药典接口的部分响应虽然带 `Transfer-Encoding: chunked`，却可能缺少结尾的
> 0-chunk，直接 `read()` 会一直阻塞到超时。脚本改为分块 `read1()` 并逐次尝试
> `json.loads`，JSON 一完整就停止读取；同时带 UA、15 秒超时、最多 5 次退避重试、
> 请求间隔 0.15 秒、`Accept-Encoding: gzip, deflate`。

### 数据来源

- 《中国药典》2020 年版一部在线库：<https://ydz.chp.org.cn/#/database?bookId=1>
- 单条 API：`https://ydz.chp.org.cn/front-api/entry/{entryId}`
- 单条页面：`https://ydz.chp.org.cn/#/item?bookId=1&entryId={entryId}`
- 出版公告（国家药监局，2020-07-02）：
  <https://www.nmpa.gov.cn/xxgk/ggtg/ypggtg/ypqtggtg/20200702151301219.html>

口径与主分析样本一致：从 616 条「药材和饮片」得到 599 条有可用内服克数区间的样本，
再剔除 8 条没有 `【性味与归经】` 段落的词条，最终 591 条。`entryId` 与 `sourceUrl`
逐条保留，可点回药典原文。

### 标签与四气口径

1. 取 `htmlContent` 中第一个 `【性味与归经】` 段落，去标签、HTML 实体反转义、
   NFKC 规范化、压缩空白。
2. 按第一个「归」字切成性味部分（「归经」里的字不算）：含「辛」→ `isPungent = 1`，
   否则 `0`。
3. 四气按以下**顺序**匹配，先「微寒」再「寒」、先「微温」再「温」，避免被吞：

   | 原文 | 分值 |
   |---|---:|
   | 微寒 | −1 |
   | 寒 / 大寒 | −2 |
   | 凉 | −1 |
   | 平 | 0 |
   | 微温 | 0.5 |
   | 温 | 1 |
   | 热 / 大热 | 2 |

4. 只保留 `qiScore` 一个特征。模型
   `DecisionTreeClassifier(max_depth=1, min_samples_leaf=10, class_weight='balanced', random_state=42)`；
   验证 `StratifiedKFold(n_splits=5, shuffle=True, random_state=42)`；accuracy/AUC 取
   5 折均值，混淆矩阵用 `cross_val_predict` 的样本外预测。

### 8 条被剔除的条目

| entryId | 药材 | 实际 `【性味】` 段落 | 若放宽口径 |
|---:|---|---|---|
| 60 | 广枣 | 甘、酸，平 | 平 |
| 64 | 小叶莲 | 甘，平；有小毒 | 平 |
| 76 | 天山雪莲 | 维吾尔医：性质，二级湿热。中医：微苦，温 | 温 |
| 106 | 毛诃子 | 甘、涩，平 | 平 |
| 174 | 冬葵果 | 甘、涩，凉 | 凉 |
| 576 | 裸花紫珠 | 苦、微辛，平 | 平（含辛） |
| 606 | 藏菖蒲 | 苦、辛，温、燥、锐 | 温（含辛） |
| 609 | 翼首草 | 苦，寒；有小毒 | 寒 |

这 8 条**并非没有性味/四气信息**，而是只有 `【性味】` 标题、没有合并的
`【性味与归经】` 标题。交接文档写的是「原文无性味与归经」——按标题字面成立，
按「四气是否可读」则不成立。脚本严格只用 `【性味与归经】`，所以这 8 条自然缺失，
复现出 n=591、辛味 221；若改成 `【性味】` 也接收，会得到 599 条、辛味 223 条，
指标随之改变，不能混用。

### 两层树（实验四）的额外方法

第一层固定为 `qiScore > 0.25 → 辛味`，第二层只在 `qiScore > 0.25` 的「辛味」分支
（205 条：140 辛、65 非辛）内，用 `doseUpper` 作为唯一特征拟合深度 1 的 CART 决策树桩：

```python
DecisionTreeClassifier(
    max_depth=1,
    min_samples_leaf=10,
    class_weight="balanced",
    random_state=42,
)
```

阈值按**加权基尼不纯度下降最大**搜索，左右叶各至少 10 条，叶节点判加权多数类。
全量数据上的切分为：

```text
doseUpper <= 11.0 → 辛味（161 条：123 辛、38 非）
doseUpper >  11.0 → 非辛味（44 条：17 辛、27 非）
```

`depth2.doseThreshold` 保存全量数据上学得的 CART 切点 `11.0` g。页面滑块默认从 `8` g 开始，按「剂量上限 ≥ 滑块阈值」改判为非辛味。由于该分支没有剂量上限落在 10–12 g 之间的样本，滑块在 `10.5` 到 `12` g 时与 CART 切分等价。
全量训练准确率 0.7699，混淆矩阵 tn=332 / fp=38 / fn=98 / tp=123。

5 折 CV 固定第一层阈值和加层分支，只在每折训练集重新拟合第二层树桩，再预测验证集。`depth2.accuracy` 是 5 折
平均准确率，`depth2.confusion` 是同一批样本外预测的合并混淆矩阵。5 折阈值均为
11.0，各折准确率 0.6891 / 0.8051 / 0.8136 / 0.7627 / 0.7797，平均 **0.7700**；
样本外合并后的准确率与混淆矩阵同全量一致。

**结论：切对位置才可能略高，而且只是薄利。** 这个规则随阈值先升后降：阈值放到
1 g 会把整片辛味叶翻成非辛味，准确率跌到 0.6345；阈值收到 10.5–12 g 时达到
0.7699，只比单层 0.7530 高 1.7 个百分点。旧版把同一规则放在「非辛」分支，每个
剂量段都是非辛药更多，准确率只能从 0.7530 单调掉到 0.4247，两层必然更低。两版
对照正好说明：加层的效果取决于切在哪片叶子、切在哪个位置，而不是层数本身。

### 与交接文档的差异

- **官方单层指标完全一致**（本机独立复算）：
  n=591、辛味 221、非辛 370、阈值 0.25、baseline 0.626058、
  accuracy 0.753027 ± 0.040131、AUC 0.729132 ± 0.044317、
  混淆矩阵 tn=305 / fp=65 / fn=81 / tp=140、
  组均值 辛味 0.357466 / 非辛 −0.754054。
  与文档第 6 节的验收清单逐项相符，无 ±0.01 级别的版本差异。
- **8 条「缺失」的原因描述不准确**：文档称「原文无性味与归经」，实际是只有
  `【性味】`、没有 `【性味与归经】`；这 8 条的四气都能读出来（见上表）。按段落标题
  口径剔除后指标仍与文档一致。
- **depth2 的规则调整**：交接文档里的「深 2 层约 74%」对应旧版在非辛分支上的切法
  （阈值 1.35，CV 0.7378）。现在实验四在辛味分支加层，CART 阈值 11.0 g，页面起始阈值 8 g，CV 0.7700；旧版结论作为「切错叶子」的反例保留在页面
  说明里。脚本按新规则生成，不硬编码阈值。
- **运行环境不同**：文档为 Python 3.12.11 / numpy 1.26.4 / scikit-learn 1.4.0；
  本次为 Python 3.10.6 / numpy 2.2.6 / scikit-learn 1.7.2，单层指标仍逐位一致。
- **数值精度**：`samples` 内 `qiScore`、`lower`、`upper` 保留 3 位小数；
  `official` 的 accuracy/baseline/auc 保留 4 位、groupMeans 保留 6 位，
  与文档展示口径一致。
