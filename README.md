# 一方数智 YiFangLab

面向医工交叉专业初学者的机器学习互动科普站，中医药资料只作为数据案例。课程大作业，采用 ASP.NET Core MVC（.NET 10）。

## 运行

需要先安装 .NET 10 SDK，以及 SQL Server（本机用 SQL Server Express LocalDB 即可）。项目不依赖密钥或外部服务，建好库后克隆即可直接运行。

```bash
git clone https://gitee.com/cloudborne/YiFangLab.git
cd YiFangLab
dotnet run
```

启动后打开终端里显示的地址：https 配置为 <https://localhost:7267>，http 配置为 <http://localhost:5025>。也可以用 Visual Studio 打开 `YiFangLab.slnx` 后按 F5。

`dotnet run` 和 Visual Studio 默认使用 Development 环境。页面样式（`YiFangLab.styles.css`）在这个环境下由构建清单提供；如果拿开发构建的产物用生产环境启动，样式会丢失。正式部署请先执行 `dotnet publish`，再运行发布产物。

## 演示账号

首次启动时 Development 环境会自动迁移数据库并写入种子数据，完成后可以直接用下面这些账号登录：

| 账号 | 密码 | 角色 | 说明 |
|---|---|---|---|
| `admin` | `Admin1234` | 管理员 | 昵称「管理员」，蓝色轨道头像，可进入 `/AdminDashboard` 等后台页面 |
| `admin2` | `Admin2` | 管理员 | 昵称「管理员二号」，玉窗头像，权限与 `admin` 相同 |
| `student1` | `Student1` | 学生 | 昵称「银杏」，带示例记录、笔记、评论和收藏 |
| `student2` | `Student2` | 学生 | 昵称「薄荷」，参与讨论区示例评论 |
| `student3` | `Student3` | 学生 | 昵称「荷花」，参与讨论区示例评论 |
| `student4` | `Student4` | 学生 | 昵称「枸杞」，参与讨论区示例评论 |
| `student5` | `Student5` | 学生 | 昵称「菊花」，参与讨论区示例评论 |
| `student6` | `Student6` | 学生 | 昵称「陈皮」，参与讨论区示例评论 |

## 当前进度

- 四个实验全部开放：「拟合一条直线」在 `/LinearFit`，「训练集与测试集」在 `/TrainTest`，「辛味药材小树」在 `/DecisionTree`，「多一层会更好吗」在 `/TreeDepth`。
- 31 个有效 Controller、114 个 Action。每个 Controller 至少 3 个 Action，至少 1 个与数据库交互，有对应视图和前端交互；逐项对照见 `docs/CONTROLLERS.md`。
- 社区与个人内容已接真实数据库：讨论区 `/Discussion`、评论管理 `/Comment`、学习笔记 `/Note`、收藏 `/Bookmark`、我的记录 `/Record`。个人空间的笔记和收藏不再是空状态。
- 管理后台已开放：`/AdminDashboard`、`/AdminUser`、`/AdminExperiment`、`/AdminDataset`、`/AuditLog`。
- 站点服务包括知识小测 `/Quiz`、学习轨迹 `/StudyLog`、学习排行 `/Leaderboard`、站点洞察 `/Insights`、全站搜索 `/Search`、术语表 `/Glossary`、帮助中心 `/Help`、站内公告 `/Notice`、意见反馈 `/Feedback`、数据导出 `/Export`。
- 数据库 14 张表；ER 图见 `docs/一方数智-数据库ER图.drawio` 和同名 PNG。
- 提供一键重置脚本 `scripts/reset-database.ps1`，删除本地库后重新迁移并写入种子数据。

## 账号与个人空间

- `/Auth/Login`、`/Auth/Register`：自建 Cookie 认证，密码用 ASP.NET Core 共享框架里的 `PasswordHasher` 做 PBKDF2 哈希，数据库不保存明文。
- `/PersonalSpace`：个人空间，显示头像、昵称、学院/专业/年级、简介，以及实验记录、笔记、收藏的统计和最近记录。
- `/Profile`：编辑资料和上传头像。头像限制 1MB 以内的 JPEG、PNG 或 WebP，浏览器先裁成 256×256，服务端再按文件头校验后存入 `varbinary(max)`；读取走 `/Profile/Avatar/{id}`，带 ETag 和缓存头。
- `/PersonalSpace/Records`：当前用户的实验记录；`/Record` 提供全部记录的筛选、详情和删除。
- `/PersonalSpace/Notes`、`/PersonalSpace/Bookmarks`：分别链接到真实的笔记列表和收藏列表，空状态里给出创建入口。
- 登录后才能进入个人空间、实验记录、笔记、收藏和反馈页；未登录访问会跳到登录页并在登录后回到原页面。

## 数据集

- `/Dataset`：数据集目录，显示真实资料/教学数据分类、记录数、字段数、来源数和关联实验。
- `/Dataset/Details/{id}`：散点图、统计摘要（均值、中位数、Pearson r、R²）、字段字典、前 20 条样本、来源和口径说明。
- `/DatasetDownload`：数据下载中心；CSV 走 `/DatasetDownload/Csv/{id}`，原始 JSON 走 `/DatasetDownload/Json/{id}`，CSV 带 UTF-8 BOM。

数据集列表和来源从数据库读取，样本与统计从 `Data/Labs/` 的 JSON 读取，两边共用同一份来源链。

## 数据库

连接串在 `appsettings.json` 的 `ConnectionStrings:Default`，默认指向本机 LocalDB 的 `YiFangLab` 库。Development 环境下 `dotnet run` 启动时会自动执行 `Database.Migrate()` 并写入参考数据，第一次启动就会建库、建表并生成数据集和实验记录所需的种子行。

手动执行迁移：

```bash
dotnet tool restore
dotnet ef database update
```

新增或修改实体后生成迁移：

```bash
dotnet ef migrations add <迁移名称> --output-dir Data/Migrations
```

14 个实体：用户、用户资料、数据集、资料来源、导入批次、实验、实验记录、实验点快照、实验笔记、实验评论、实验收藏、知识小测记录、意见反馈、审计日志。头像以 `varbinary(max)` 存在 `UserProfiles` 表；数据集文件仍放在磁盘上，库里只保存路径。

### 重置数据库

演示前或换机器时，可以一键回到干净的种子数据：

```powershell
powershell -ExecutionPolicy Bypass -File scripts/reset-database.ps1
```

脚本会删除 LocalDB 中的 `YiFangLab` 数据库，应用 `Data/Migrations/` 里的迁移，再以 `dotnet run -- --init-db` 写入种子数据。Windows 下也可以直接双击 `scripts/reset-database.bat`，它只是对 PowerShell 脚本的包装。

重置后保留的演示数据包括：`admin` / `Admin1234` 与 `admin2` / `Admin2` 两个管理员（各自带头像），`student1`–`student6` / `Student1`–`Student6` 六个演示同学账号（各自带头像），四个已发布实验，以及四个实验下的示例评论、`student1` 的公开笔记和收藏。

## 实验二：训练集与测试集

- `/TrainTest`：599 条记录按固定种子划分成 479 条训练、120 条测试，每次打开划分一致。
- 先用训练集拟合直线，再检验测试集；图上实心点是训练记录，空心点是测试记录，完成后并排显示两组 MSE。
- 直线只由训练集确定，测试集不参与拟合。两组 MSE 通常不会完全一样，测试集更小也可能出现，页面的知识卡对此有说明。

## 实验三：辛味药材小树

- `/DecisionTree`：使用 591 条药典记录，每条只取一个特征「四气评分」（寒 −2、凉/微寒 −1、平 0、微温 0.5、温 1、热 2）。
- 拖动阈值滑块（−2…2，步长 0.25），点「检验这棵树」，服务端按「四气评分 > 阈值 → 辛味」逐条重算准确率、基线和混淆矩阵，前端只显示服务端返回的数字。
- 官方阈值 0.25：准确率 75.3%，基线 62.6%（全判非辛味），混淆矩阵 tn=305、fp=65、fn=81、tp=140。页面要求把准确率与基线、漏判/误判放在一起看。
- 准确率严格高于基线才算完成；登录后可以把阈值和结果保存为实验记录（`ExperimentType.DecisionTreeSingleFeature`）。

## 实验四：多一层会更好吗

- `/TreeDepth`：第一层固定「四气评分 > 0.25 → 辛味」；对被第一层判成辛味的 205 条记录，再加一层「剂量上限 ≥ T → 非辛味」。
- 先点「加一层」，再拖动剂量阈值（1…20 g，步长 0.5，默认 8 g）；服务端逐条重算两层混淆矩阵，并与一层的结果并排比较。
- 阈值放到 1 g 会把整片辛味叶翻成非辛味，准确率跌到 63.5%；收到 10.5–12 g 时达到 77.0%，只比一层高 1.7 个百分点。旧版在非辛分支上做同样的切分会单调掉到 42.5%，页面用两版对照说明「加层是否有效取决于切在哪片叶子、哪个位置」，并解释过拟合。
- 登录后可以保存记录（`ExperimentType.DecisionTreeTwoFeatures`）。

## 决策树数据来源

`Data/Labs/pungency-tree-591.json` 保存 591 条样本，实验三和实验四共用。样本来自实验一/二的 599 条药典记录，剔除 8 条只有【性味】、没有【性味与归经】段落的词条；每条保留 `entryId`、药材名、四气评分、是否含辛、剂量下限/上限和药典原文链接，文件头同时给出单层/两层树的官方指标与计算方法。

- 药典在线库：<https://ydz.chp.org.cn/#/database?bookId=1>
- 单条 API：`https://ydz.chp.org.cn/front-api/entry/{entryId}`
- 出版公告：<https://www.nmpa.gov.cn/xxgk/ggtg/ypggtg/ypqtggtg/20200702151301219.html>
- 重建脚本：`docs/data-provenance/build-pungency-dataset.py`

在仓库根目录执行下面的命令可以只核对指标、不写文件：

```bash
python -X utf8 docs/data-provenance/build-pungency-dataset.py --check
```

标签口径：取第一个【性味与归经】段落，按第一个「归」字切成性味部分，含「辛」记为辛味，否则为非辛味。统计的只是药典文本属性，不涉及功效或临床结论。

## 讨论区、笔记与收藏

- `/Discussion`：四个实验的讨论入口、单实验讨论串、全站最新评论；登录后可发帖。
- `/Comment`：我的评论、编辑、软删除；回复通过 Ajax 写入子评论（`ParentId` 组成回复链）。
- `/Note`：公开笔记列表、详情、创建、编辑、删除；私有笔记只允许作者和管理员查看。
- `/Bookmark`：我的收藏和取消收藏。实验页统一的「收藏 / 写笔记 / 去讨论」操作条由 `ExperimentActions` ViewComponent 输出，收藏切换走 Ajax。
- 评论和笔记的删除都是软删除（`Status = Hidden`），管理员的隐藏操作会写入审计日志。

## 管理后台

- `/AdminDashboard`：用户、数据集、实验、记录、评论、笔记、反馈计数和最近审计；`/AdminDashboard/Health` 检查数据库连接与各表行数。
- `/AdminUser`：账号搜索、用户详情、停用/启用、学生/管理员角色切换。
- `/AdminExperiment`：实验标题、摘要、排序和发布状态。
- `/AdminDataset`：新建数据集元数据、上传并校验 CSV（≤2 MB）、查看导入批次。
- `/AuditLog`：审计日志筛选、详情和 CSV 导出。改角色、停用用户、改实验状态、上传数据等敏感操作统一写入 `AuditLogEntries`。

## 实验数据来源

`Data/Labs/linear-fit-pharmacopoeia-2020.json` 保存 599 条样本，实验一和实验二共用。横轴是剂量下限，纵轴是剂量上限，取自《中国药典》2020 年版一部「药材和饮片」的 616 个词条。程序启动时直接读取这个文件，运行不需要联网。

提取口径：取每个词条「用法与用量」里的第一个内服克数区间；炙甘草的条目写明同甘草，沿用甘草的区间；排除仅外用、以枚计等没有明确克数的 17 条。原文含多个克数区间的记录有 25 条，均保留首个区间。

来源链在 `docs/data-provenance/`，需要 Python 3.10 及以上：

| 文件 | 用途 |
|---|---|
| `collect-linear-fit.py` | 从国家药典委员会在线数据库逐条抓取词条（需联网，耗时数分钟） |
| `linear-fit-official-extract.jsonl` | 抓取结果，共 616 条 |
| `export-linear-fit.py` | 按上面的口径筛出 599 条，并计算拟合结果 |

在仓库根目录执行下面的命令可以复核：

```bash
# 只核对：输出样本数、拟合结果、被排除的条目
python -X utf8 docs/data-provenance/export-linear-fit.py

# 重新生成 Data/Labs/linear-fit-pharmacopoeia-2020.json
python -X utf8 docs/data-provenance/export-linear-fit.py --write
```

预期结果是 n=599，上限 ≈ 1.405 + 1.927 × 下限，R² ≈ 0.7812。拟合值描述的是药典文本的写法，不是临床用量。

## 目录结构

| 路径 | 内容 |
|---|---|
| `Controllers/` | 31 个控制器，按账户、实验、数据集、社区、个人内容、站点服务和后台拆分；`AccountPageBase.cs` 是账户页公共基类 |
| `Models/` | EF 实体、各模块视图模型，以及题库、术语、帮助、公告等只读目录 |
| `Views/` | 每个控制器一个目录的 Razor 视图，页面级样式用同目录的 `.cshtml.css` |
| `ViewComponents/` | `ExperimentActions`：实验页统一的收藏、写笔记、去讨论操作条 |
| `Services/` | 数据读取、指标重算、审计、头像校验、评论构建等可复用逻辑 |
| `Data/Labs/` | 实验数据文件：599 条线性拟合样本、591 条辛味决策树样本 |
| `Data/Migrations/` | EF Core 迁移，定义 14 张表的结构 |
| `scripts/` | `reset-database.ps1` 和 `.bat`：删除并重建本地数据库 |
| `wwwroot/` | 样式、脚本和图片，全部在本地，不使用 CDN |
| `docs/` | 数据库 ER 图（`.drawio` + `.png`）、`CONTROLLERS.md` 对照表和数据来源链 |
