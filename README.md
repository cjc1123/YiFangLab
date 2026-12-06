# 一方数智 YiFangLab

面向医工交叉专业初学者的机器学习互动科普站，中医药资料只作为数据案例。课程大作业，采用 ASP.NET Core MVC（.NET 10）。

## 运行

需要先安装 .NET 10 SDK。项目没有数据库，也不依赖密钥或外部服务，克隆后可以直接运行。

```bash
git clone https://gitee.com/cloudborne/YiFangLab.git
cd YiFangLab
dotnet run
```

启动后打开 <https://localhost:7267>。也可以用 Visual Studio 打开 `YiFangLab.slnx` 后按 F5。

`dotnet run` 和 Visual Studio 默认使用 Development 环境。页面样式（`YiFangLab.styles.css`）在这个环境下由构建清单提供；如果拿开发构建的产物用生产环境启动，样式会丢失。正式部署请先执行 `dotnet publish`，再运行发布产物。

## 当前进度

- 一级页面：首页、数据集、实验工作台、个人空间。数据集和个人空间目前是占位页。
- 实验工作台规划了四个实验，第一个「拟合一条直线」已完成，地址是 `/Lab/LinearFit`；其余三个显示「待开放」。
- 数据库、登录、文件上传和实验记录尚未开始。

## 第一个实验的数据来源

`Data/Labs/linear-fit-pharmacopoeia-2020.json` 保存 599 条样本，横轴是剂量下限，纵轴是剂量上限，取自《中国药典》2020 年版一部「药材和饮片」的 616 个词条。程序启动时直接读取这个文件，运行不需要联网。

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
| `wwwroot/` | 样式、脚本和图片，全部在本地，不使用 CDN |
| `docs/` | 数据库 ER 图和数据来源链 |
| `DECISIONS.md` | 决策账本，记录已确认的设计裁决 |
