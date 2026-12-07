# 验收与视觉基线

本目录存放翻新的客观对照物。所有截图由 `scripts/capture-baseline.cjs` 从运行中的实例生成，
不是手工挑选的"好看的那张"。

## 目录内容

| 路径 | 内容 |
|---|---|
| `baseline/` | 47 张视觉基线截图 + `baseline.json`（含关键容器的实测尺寸） |
| `visual-check-report.json` | 最近一次门禁检查的报告 |

## 基线覆盖

| 档位 | 页面数 | 说明 |
|---|---|---|
| 1440 | 18 匿名 + 7 学生 + 4 管理员 | 全量 |
| 768 | 9 关键页 | 断点最常见的位置 |
| 390 | 9 关键页 | 手机档 |

`baseline.json` 里的 `measurements` 记录了以下容器的实测矩形（用于证明"布局不整齐"这类结论，
不允许用目测代替）：

| 页面 | 量了什么 | 结论 |
|---|---|---|
| /Lab | `.lab-entry` / `.lab-entry-copy` / `.lab-entry-art` | 四张卡外框等宽 636px，内部文案/绿条/插画三等分各 317px，文案列过窄 |
| /Dataset | `.dataset-page` / `.dataset-grid` | 容器占 90.9%，内容网格只占 58.4%，右侧 464px 空置 |
| /DecisionTree | `.dt-workspace` / `.dt-controls` / `.dt-figure` | 左右卡高度差 53px（427×597 vs 853×650） |
| /PersonalSpace | `.account-stats` / `.account-stat` | 统计卡尺寸 |
| /Glossary | `.community-grid` / `.community-card` | 4 列每卡 312px |

## 怎么用

### 重拍基线

```bash
dotnet run --project YiFangLab.csproj
node scripts/capture-baseline.cjs http://localhost:5025 "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
```

### 跑门禁

```bash
node scripts/visual-check.cjs http://localhost:5025 "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe" --report docs/renovation/visual-check-report.json
```

检查项（66 个页面 × 3 档 = 198 次检查）：

1. 无页面级横向滚动（`scrollWidth <= clientWidth + 1`）
2. 无脚本异常（console error / 未捕获异常）
3. 无同源 4xx/5xx（除故意测的 404）
4. 关键元素存在（每页一个 selector）
5. 未知路由返回 404 而不是 500

退出码 0 表示零违规。任何一条违规都会打印 `FAIL <身份> <路径> @<宽度> :: <原因>`。

## 约定

- 基线截图随视觉改动一起更新，**一次提交只改视觉、不改基线**，避免无法分辨差异来源。
- 判断"改好了没有"必须同时看：本轮新截图 vs 基线截图 + 门禁报告，不接受目测结论。
