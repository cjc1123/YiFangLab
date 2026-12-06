# 一方数智 YiFangLab

面向医工交叉专业初学者的机器学习互动科普站，中医药资料只作为数据案例。课程大作业，采用 ASP.NET Core MVC（.NET 10）。

## 运行

需要先安装 .NET 10 SDK，以及 SQL Server（本机用 SQL Server Express LocalDB 即可）。项目不依赖密钥或外部服务，建好库后克隆即可直接运行。

```bash
git clone https://gitee.com/cloudborne/YiFangLab.git
cd YiFangLab
dotnet run
```

启动后打开 <https://localhost:7267>。也可以用 Visual Studio 打开 `YiFangLab.slnx` 后按 F5。

`dotnet run` 和 Visual Studio 默认使用 Development 环境。页面样式（`YiFangLab.styles.css`）在这个环境下由构建清单提供；如果拿开发构建的产物用生产环境启动，样式会丢失。正式部署请先执行 `dotnet publish`，再运行发布产物。

## 当前进度

- 一级页面：首页、数据集、实验工作台、个人空间。数据集页已实现目录、详情和下载；个人空间已接通登录、资料和实验记录。
- 实验工作台规划了四个实验，前两个已经完成：「拟合一条直线」在 `/LinearFit`，「训练集与测试集」在 `/TrainTest`；其余两个显示「待开放」。
- 控制器按账户、实验、数据集和平台页面拆分，目前有 9 个 Controller，每个都包含至少 3 个 Action 并与数据库交互。
- 数据库层已建立：EF Core + SQL Server，11 张表，关系图见 `docs/一方数智-数据库ER图.drawio`。
- 登录、注册、注销、头像上传和实验记录已实现；笔记和收藏目前是空状态，下一轮开放。

## 账号与个人空间

- `/Auth/Login`、`/Auth/Register`：自建 Cookie 认证，密码用 ASP.NET Core 共享框架里的 `PasswordHasher` 做 PBKDF2 哈希，数据库不保存明文。
- `/PersonalSpace`：个人空间，显示头像、昵称、学院/专业/年级、简介，以及实验记录、笔记、收藏的统计和最近记录。
- `/Profile`：编辑资料和上传头像。头像限制 1MB 以内的 JPEG、PNG 或 WebP，浏览器先裁成 256×256，服务端再按文件头校验后存入 `varbinary(max)`；读取走 `/Profile/Avatar/{id}`，带 ETag 和缓存头。
- `/PersonalSpace/Records`：当前用户的实验记录。登录后在实验一提交成功，会由服务端重新计算 MSE 和 R² 并写入数据库；匿名提交只提示登录，不写库。
- 登录后才能进入个人空间和实验记录，未登录访问会跳到登录页并在登录后回到原页面。

首次启动会自动写入数据集、来源和两个实验四条参考数据，不需要手动导入。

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

11 个实体：用户、用户资料、数据集、资料来源、导入批次、实验、实验记录、实验点快照、实验笔记、实验评论、实验收藏。头像以 `varbinary(max)` 存在 `UserProfiles` 表；数据集文件仍放在磁盘上，库里只保存路径。

## 第二个实验：训练集与测试集

- `/TrainTest`：599 条记录按固定种子划分成 479 条训练、120 条测试，每次打开划分一致。
- 先用训练集拟合直线，再检验测试集；图上实心点是训练记录，空心点是测试记录，完成后并排显示两组 MSE。
- 直线只由训练集确定，测试集不参与拟合。两组 MSE 通常不会完全一样，测试集更小也可能出现，页面的知识卡对此有说明。

## 实验数据来源

`Data/Labs/linear-fit-pharmacopoeia-2020.json` 保存 599 条样本，两个实验共用。横轴是剂量下限，纵轴是剂量上限，取自《中国药典》2020 年版一部「药材和饮片」的 616 个词条。程序启动时直接读取这个文件，运行不需要联网。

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
| `Controllers/`、`Models/`、`Views/` | MVC 的控制器、模型和 Razor 视图 |
| `Data/Labs/` | 实验用的数据文件 |
| `Data/Migrations/` | EF Core 迁移，定义数据库结构 |
| `Services/` | 头像校验、实验记录摘要等可复用逻辑 |
| `wwwroot/` | 样式、脚本和图片，全部在本地，不使用 CDN |
| `docs/` | 数据库 ER 图和数据来源链 |
| `DECISIONS.md` | 决策账本，记录已确认的设计裁决 |
