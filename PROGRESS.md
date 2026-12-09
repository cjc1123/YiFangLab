# 翻新进度（PROGRESS）

> 长程任务进度账。**上下文被压缩或会话中断后，第一动作是读本文件接续**，不依赖对话记忆，不重复已完成项。
> 状态：进行中 · 最后更新 2026-12-10 00:10 · 关联计划：**docs/项目重整计划.md（执行版）** · docs/视觉翻新计划.md（12-07 分析底稿）

## 当前里程碑

**M3 轨道一缺陷修复已收尾：A1–A14 里除 A11（本轮不做）外 13 项全部已修并各自提交；夜间任务书的 must / should / nice 全部完成。下一步是 M4 轨道二（CSS / JS / C# 三批代码整理）**

> 2026-12-07 修正：M2 的登录助手有 bug（密码框被填成账号名），学生页与后台页的基线此前拍到的都是登录页。
> 已修脚本（fb06021）并重拍基线、重跑门禁；本文件的门禁数据以修正后为准。

> 2026-12-09 复检：会话恢复时仓库已领先 9 个提交（A8 / 一键自检 / lib 清理 / tokens.css / 晨间报告 / 终检），
> 本轮只做两件事——清掉健壮性测试留下的残留、把四道门禁在当前 HEAD 上重跑一遍（见下节）。

## 2026-12-09 复检（会话恢复后）

| 项目 | 结果 | 证据 |
|---|---|---|
| 构建 | 通过 | `dotnet build --no-incremental`，0 警告 0 错误 |
| 缺陷回归 | 62 项全绿 | `scripts/verify-defects.cjs` |
| 并发回归 | 8 项全绿 | `scripts/verify-concurrency.cjs` |
| 资产门禁 | 19 项全绿 | `scripts/verify-assets.cjs` |
| 视觉门禁 | 0 违规 | 65 页 × 1440 / 768 / 390 三档 |
| 数据库 | 回到基线 | 逐表计数与夜报基线逐项一致 |
| A8 指标红线 | 15 页逐字一致 | 2ab05fc（A8 前）对当前 HEAD 真实 A/B，同一份夹具数据同一时刻 |

**清掉的残留**（都不属于基线；删除按 D-061 走 `.trash/` 或直接删库里的行）：

- 库里的 `robusttest` 账号（健壮性测试建的）与它留下的 5 条反馈 / 16 条审计 / 8 个导入批次
- 15 条 A8 对比用的临时完成记录（`ParametersJson = '{"a8temp":true}'`）
- `App_Data/imports/` 里 2 个 2026-12-08 的上传 CSV → `.trash/residue-imports/`
- 根目录 `.artifacts/`（健壮性测试的构建与素材输出）→ `.trash/artifacts-20261208/`，并加进 `.gitignore`（`50272c3`）

**新增提交**：`50272c3` 忽略 `.artifacts/`；视觉门禁报告的时间戳刷新到 2026-12-09（违规数仍为 0）。

> 一键自检这一次以**退出码 1** 结束：视觉门禁那一步撞上无头 Edge 偶发的 `fetch failed`（CDP 端口瞬时不可用），单独重跑即通过（65 页 × 3 档 0 违规）；不是代码问题。构建、缺陷回归、并发回归、资产门禁四步在同一次运行里都是 PASS。

**A8 的红线独立复验**：把 `2ab05fc`（A8 之前）与当前 HEAD 各编译一版，同一份夹具数据、同一时刻各抓一遍 15 个页面 → **逐字完全一致**；再把两次的 EF Core SQL 日志对比，确认聚合确实在数据库端（详见 `DECISIONS.md` D-069 的补充验收）。留档在 `.trash/a8-verify-*.json`、`.trash/log-*-a8.txt`、`.trash/a8-sql-evidence.txt`。

## 2026-12-09 视觉修复（用户手工审阅夜间成果后提出）

用户审阅后提了两项：① 鼠标掠过按钮时按钮会浮起移动，这个位移删掉、强调效果保留；② 后面两个实验的「参考资料」布局不对，应为左文右图（链接），以实验一为正确参照。

| 项 | 改法 | 涉及文件 |
|---|---|---|
| 入口卡悬停 | 去掉 `transform: translateY(-2px)` 与 `transition` 里的 `transform`，保留边框变绿 + 投影 | `Views/Home/Index.cshtml.css` |
| 实验二参考资料 | 知识区改命名区域 `"copy" "resource"`，`.exp-resource` 归入 `resource`；≥992px 两栏 `minmax(0,1fr) clamp(18rem,30vw,28rem)` + `column-gap:1.5rem` | `Views/TrainTest/Index.cshtml.css` |
| 实验三参考资料 | 同上（类名 `.dt-knowledge` / `.dt-knowledge-copy`） | `Views/DecisionTree/Index.cshtml.css` |

实验一（`Views/LinearFit/Index.cshtml.css`）与实验四（`Views/TreeDepth/Index.cshtml.css`）本来就是左文右图，未改。

**实测**（本次新生成，CDP）：四个实验页的 copy / resource 相对位置——实验二、三改动后与实验一完全一致（文案宽 790px、资源卡左沿 904px、同行且在右），实验四 757px / 862px 保持原样；首页 `.home-hub-card` 悬停前后 `transform` 由 `matrix(1,0,0,1,0,-2)` 变为 `none`、位移 dy 由 -2 变为 0，首页其余主按钮 / 统计区链接 / 「更多」链接 / 对照标题悬停均无位移。截图留档 `.trash/before-exp1..4.png` 与 `.trash/after-exp1..4.png`（`.trash/` 不入库）。

## 轨道一进度（A1–A14，每项一个提交）

| # | 缺陷 | 状态 | 提交 |
|---|---|---|---|
| A3 | 反馈缺字段直接 500 | 已修 | 4d48afb |
| A4 | 管理端 FilePath 不校验（下载可回传任意文件字节） | 已修 | ef75d62 |
| A1 | 降权后旧 Cookie 仍带 Admin 角色 | 已修 | 736c243 |
| A2 | 生产环境不自动迁移 → 启动探测 + 中文提示后退出 | 已修 | 91d4f22 |
| A13 | 无友好 404 / 错误页 | 已修 | 9bc14a3 |
| A9 | 导出 CSV 未防公式注入 | 已修 | 6d48e93 |
| A5 | 收藏 Toggle 并发撞复合主键 → 500 | 已修 | 7f30cb5 |
| A6 | 数据集重名同版本未捕获唯一键冲突 → 500 | 已修 | aa6b244 |
| A12 | 只读查询缺 AsNoTracking | 已修 | 9739bfd |
| A10 | 实验页数据文件缺失直接 500（四个实验统一 503 页） | 已修 | fc5562f、1436c9e |
| A14 | 头像只验魔数，坏图也能入库 | 已修 | f5eef62 |
| A7 | CSV 上传通过后不回填 RecordCount | 已修 | 2ab05fc |
| A8 | 排行/洞察整表读进内存 | 已修 | 45f48a8 |
| A11 | 每个已登录请求多一次 DB 往返 | **本轮不做** | 与 A1 的安全目标冲突（缓存会延迟吊销生效） |

## 夜间任务书 2026-12-08（起点 00:11，用户明示夜间不提问）

**工作区**：D:\Project\YiFangLab / main；绝不 push；删除一律移入 `.trash/`。
**时间预算**：至少 3 小时，至多 6 小时（06:00 前收尾）。
**禁问规则**：低置信决策自行执行最优选项，记入 NIGHT-REPORT「待裁决」区。

**must（10 项，全部完成）**

1. A4 管理端 FilePath 不校验 → 限制到 `Data/Labs` 相对路径（写入与下载两侧）✅ ef75d62
2. A1 降权后旧 Cookie 仍带 Admin 角色 → 中间件同时比对 Role ✅ 736c243
3. A2 生产环境不自动迁移 → 非 Development 启动检测「库未建」后中文提示并退出 ✅ 91d4f22
4. A13 无友好 404 / 错误页 → 中文状态码页 ✅ 9bc14a3
5. A9 导出 CSV 未防公式注入 ✅ 6d48e93
6. A5 收藏 Toggle 并发撞复合主键 → 不 500 ✅ 7f30cb5
7. A6 数据集重名同版本未捕获唯一键冲突 → 不 500 ✅ aa6b244
8. A12 只读查询补 AsNoTracking ✅ 9739bfd
9. A14 头像只验魔数 → 入库前试解码 ✅ f5eef62
10. A10 实验页数据文件缺失处理不一致 → 统一 503 友好页 ✅ fc5562f、1436c9e

**should（2 项，全部完成）**

11. A7 CSV 上传通过后回填 RecordCount，并在页面写清生效范围 ✅ 2ab05fc
12. A8 排行/洞察整表读内存 → SQL 端聚合（指标逐字不变）✅ 45f48a8

**nice（2 项，全部完成）**

13. 清理 `wwwroot/lib` 未引用资产（删 49 个 / 8.04MB，保留 11 个；jQuery 改按需加载）✅ e2b9e51；12-09 按用户裁决再删 6 个到 5 个
14. 轨道二第一刀：抽 `tokens.css` 唯一根变量（4 份重复色板 → 1 份，172 处引用统一）✅ 4d94fbd

**验收门**：每项独立提交 + 本次新生成的命令输出 ✅；收尾派只读子代理对照 must 清单与 DECISIONS 终检；产出 `NIGHT-REPORT.html` 与一键自检脚本 ✅（`scripts/selfcheck.cjs` 已入库）。

## 里程碑清单

| # | 里程碑 | 状态 | 证据 | 提交 |
|---|---|---|---|---|
| M0 | 现状体检 + 视觉基线（47 张，1440/768/390 三档） | 完成 | docs/renovation/baseline/ + baseline.json | c7e0589 |
| M1 | 翻新计划 + 决策固化 + 进度账 | 完成 | docs/视觉翻新计划.md、DECISIONS.md D-056~D-062 | dafc053 |
| M2 | 门禁固化：验收脚本与基线入库 + visual-check 自动检查 | 完成（证据已修正） | 登录助手修复后重拍 47 张基线 | c7e0589、fb06021 |
| M3 | 轨道一：缺陷修复 A1–A14 | **完成**（A11 本轮不做） | 缺陷回归 56 项、并发回归 8 项、资产门禁 19 项、视觉门禁 65 页 × 3 档 0 违规 | 见上表 |
| M4 | 轨道二：代码整理（CSS / JS / C# 三批） | **已并入执行版 S2–S5**（见 `docs/项目重整计划.md`） | 已开第一刀：`tokens.css` | 三批各一个提交 |
| M5 | 轨道三：设计地基 + 组件合并 | 待办 | — | 两个提交 |
| M6 | 轨道三：实验台共享层 | 待办 | — | 每实验页一个提交 |
| M7 | 轨道三：样板页（实验台 / 列表 / 首页 / 后台） | 待办 | — | 每页一个提交 |
| M8 | 轨道三：全站铺开 | 待办 | — | 每页面族一个提交 |
| M9 | 响应式与可访问性回归 | 待办 | — | 一个提交 |
| M10 | 文档与决策收尾（UI-SPEC / CONVENTIONS / README） | 待办 | — | 一个提交 |

## 下一步（接续点）

1. 读 **docs/项目重整计划.md**（执行版，2026-12-10 重整）—— 接下来唯一的执行依据
2. 读 DECISIONS.md 的 D-056 ~ D-074 —— 最高裁决依据；需要原始缺陷分析 / 审美准则 / 风险表时再翻 docs/视觉翻新计划.md（12-07 底稿）
3. 门禁不用重跑：最近一次一键自检 2026-12-09 23:48，6 步全绿、退出码 0（`node scripts/selfcheck.cjs`）
4. **下一步是 S2 设计地基**：4 个实验页 scoped CSS 的本地令牌（164 个定义 / 289 处引用，零 `--ui-` 使用）并入 `tokens.css`，色值逐字不变；随后建 `wwwroot/css/base.css`
5. 之后 S3 组件合并 → S4 JS 工具层 → S5 C# 整洁 → S6 实验台共享层 → S7 样板页 → S8 铺开 + 响应式 + 收尾

> **2026-12-09 22:27 用户选择「先自己看看」，M4 轨道二尚未开始。** 五项待裁决（D-063 / D-064 / D-065 / D-070 + 仓库外临时目录）已全部拍板落地，D-070 最终是「`wwwroot/lib` 删到 5 个」——已知取舍：不再附带上游库的 MIT 版权声明，且两个 min 文件末尾的 `sourceMappingURL` 注释被去掉（选项之外我加的，理由见 D-070）。

## 常用命令（可直接照抄）

```bash
# 一键自检：构建 → 起实例 → 缺陷回归 + 并发回归 + 资产门禁 + 视觉门禁 → 收尾
node scripts/selfcheck.cjs

# 启动开发实例（Development 会自动迁移并播种；数据在 SQL Server LocalDB 的 YiFangLab 库）
dotnet run --project YiFangLab.csproj
# 实例地址 http://localhost:5025 ，账号 admin/Admin1234 、student/Student1234

# 构建门禁（实例运行时会报 MSB3021/MSB3027，先停实例再构建）
dotnet build -v q --nologo
# 从 .trash/ 恢复过文件、或用 Copy-Item 改过源码之后，必须全量重建，否则增量构建可能不重编：
dotnet build --no-incremental -v q --nologo

# 缺陷回归（需要实例已启动；环境变量 SQLCMD 指向 sqlcmd.exe）
node scripts/verify-defects.cjs http://localhost:5025 "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"

# 并发回归（A5/A6；两路浏览器会话各发 12 个并发请求）
node scripts/verify-concurrency.cjs http://localhost:5025 "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"

# 资产门禁（jQuery 按需加载 + tokens.css 色板解析）
node scripts/verify-assets.cjs http://localhost:5025 "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"

# 视觉门禁（需要实例已启动）
node scripts/visual-check.cjs http://localhost:5025 "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe" --report docs/renovation/visual-check-report.json

# 页面可见文本快照：改动前后逐字对比（指标不变类改动的验收手段）
node scripts/snapshot-pages.cjs .trash/before.json http://localhost:5025 "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
node scripts/snapshot-pages.cjs .trash/after.json  http://localhost:5025 "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
node -e "const a=require('./.trash/before.json'),b=require('./.trash/after.json'); for (const k of Object.keys(a)) if (a[k]!==b[k]) console.log('DIFF '+k);"

# 重拍视觉基线
node scripts/capture-baseline.cjs http://localhost:5025 "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"

# 一键重置数据库
powershell -ExecutionPolicy Bypass -File scripts/reset-database.ps1
```

`scripts/verify-defects.cjs` 与 `scripts/verify-concurrency.cjs` 都会往库里写临时数据（反馈、审计、临时账号、临时数据集、收藏、头像、实验记录），跑完自带清理；夹具现在由脚本自建自删，不需要手工预置。

## 已锁定的裁决（摘要）

| 条目 | 裁决 |
|---|---|
| D-056 | 不加产品功能；三轨并行：修缺陷 / 整代码 / 换外观 |
| D-057 | 方向 A 的版式纪律 + 保留现有浅绿浅蓝配色 + 标题保持无衬线 |
| D-058 | 保留 bootstrap CSS，仅由 base.css 接管排版与控件外观 |
| D-059 | 卡片弱化：去边框去阴影，靠留白与分隔线分层 |
| D-060 | 授权删除 wwwroot/lib 未引用文件（约 9MB），移入 .trash/ |
| D-061 | 长程任务：每到里程碑立即本地提交，不 push；不真删文件，移入 .trash/ |
| D-062 | 维护 PROGRESS.md 作为恢复接续点 |
| D-063 | 生产环境不自动迁移，改为启动探测 + 中文提示后退出（待用户确认） |
| D-064 | 种子固定账号保持现状，继续全环境播种（待用户确认） |
| D-065 | A14 不引入图像库：用内置类型做结构化校验（CRC32 + zlib 解压 + 段结构） |
| D-066 | 并发写冲突统一走 Services/DbConflict，冲突后给真实状态或中文提示，不 500 |
| D-067 | 回归脚本自建自删夹具；并发回归独立成脚本 |
| D-068 | 记录数 = 数据文件里 samples 的条数；不用上传 CSV 的行数顶替 |
| D-069 | 排行/洞察统计一律 SQL 端聚合；指标逐字不变是验收红线 |
| D-070 | wwwroot/lib 先删 49 留 11（jQuery 改按需加载）；12-09 用户裁决再删到 5 个（2 个 map + 4 个 LICENSE），并去掉 min 文件末尾的 sourceMappingURL 注释 |
| D-071 | 色板收敛到 tokens.css 的 --ui-* 唯一根定义，色值不变 |
| D-072 | 12-09 复检：夜里的报告与提交原样保留，只清残留（三处移入 .trash/）+ 忽略 .artifacts/ |
| D-073 | 12-09 用户裁决：D-063 / D-064 / D-065 均保持现状；仓库外 hashcheck 临时目录删除；D-070 保留数量仍待定 |
| D-074 | 入口卡悬停只留强调去掉位移；四个实验页「参考资料」统一左文右图，以实验一为基准 |

## 工作纪律

- 每完成一个里程碑立即本地 commit，提交信息用中文写清做了什么；**绝不 push**
- 删除或覆盖不真删：移入项目根 .trash/
- 任何"已验证"必须附**本次新生成**的截图或命令输出，禁止引用旧截图
- 小步视觉循环：改动 → 跑起来 → 截图看 → 满意才进下一项
- 收尾三行：改了什么 / 怎么验证的 / 有什么没做
- 审美判据见计划文档的「审美准则落地」一节；尺寸结论必须实测 DOM，不目测

## 关键实测数据（供后续复用）

- 全站 h1 有 **5 种尺寸、3 种字重**：首页 40px/500、hero 页 50.4px/700、实验页 48px/750、社区页 35.2px/750
- Lab 四张卡外框等宽 636px，内部「文案 / 绿条 / 插画」三等分各 317px
- 数据集页容器占 90.9%，内容网格只占 58.4%，右侧 464px 空置
- 决策树页左右卡高度差 53px（427×597 vs 853×650），留白在右侧卡内部
- 实验页 scoped CSS 71.5KB，占自定义 CSS 137.5KB 的 53%
- 89 个视图中 **54 个（61%）混用两套以上类名体系**
- `wwwroot/lib`：**9.3MB / 60 个文件 → 1.30MB / 11 个文件 → 0.41MB / 5 个文件**（先删 49 个共 8.04MB，12-09 按用户裁决再删 2 个 map 与 4 个 LICENSE，全部移入 `.trash/lib-unreferenced/`；两个 min 文件末尾的 `sourceMappingURL` 注释一并去掉，不留悬空引用）
- jQuery（87KB）不再全局加载，只在 10 个带表单校验的页面按需加载
- 色板：4 份前缀定义（account / community / admin / dataset）→ `tokens.css` 唯一根定义，172 处引用统一成 `--ui-*`
- **2026-12-10 实测补充（重整计划的依据）**：令牌只收敛了一半——`--ui-*` 只被 4 个共享 CSS 使用（172 处），**4 个实验页 scoped CSS 零使用**，各自定义本地令牌 164 个、引用 289 处（dt 55 / fit 40 / td 36 / fit 33）
- **CSS 重复实测**：admin ↔ community **45 条逐字相同**（admin 81 条中）；account ↔ community 仅 **1** 条、account ↔ admin **4** 条、community ↔ dataset **1** 条 → 组件合并的真实对象只有 admin + community，比原计划小
- **实验页 CSS 重复**：TrainTest ↔ LinearFit **115 条规则里 95 条逐字相同**；DecisionTree ↔ TreeDepth 交集 **63 条**；scoped CSS 合计 **85KB**
- **JS 重复实测**：decision-tree ↔ tree-depth **54 行**相同；linear-fit ↔ train-test **80 行**相同；`showToast` 4 份、`CurrentUserId` 9 份实现、内联 `style` 23 处
- **模板残留仍在**：`_Layout.cshtml.css` 5 处（`#0077cc` / `#1b6ec2` ×2 / `#e5e5e5` / `button.accept-policy`）+ 第 7 行 `word-break: break-all`
- 门禁现状（本次新生成）：
  - 缺陷回归 `verify-defects.cjs` **62 项全绿**（A13 三、A3 九、A9 八、A12 一、A14 十一、A4 九、A10 十二、A7 五、A1 四）
  - 并发回归 `verify-concurrency.cjs` **8 项全绿**；修复前同一套测试 A5 有 13/24 个 500、A6 有 8/24 个 500
  - 资产门禁 `verify-assets.cjs` **19 项全绿**
  - 视觉门禁 `visual-check.cjs` **65 页 × 3 档、0 违规**（审计表为空时跳过 `/AuditLog/Details/1` 并写进报告）
- 数据库基准状态：**1 数据集（RecordCount=599）/ 0 反馈 / 0 审计 / 0 导入批次 / 3 用户（admin、student、qwert）/ 2 笔记 / 2 收藏**；头像只有 admin 有（实验记录数见下条偏差说明）
- **数据库基线有一处偏差（2026-12-09 23:5x 复核时发现，未擅自删除）**：`ExperimentRecords` 里多 1 行 Id 1045（UserId=1 admin / ExperimentId=1 / Status=Completed / DurationSeconds=4 / ParametersJson=`{"slope":1,"intercept":10.1}` / ResultJson 含 MSE 45.9077、R² 0.4637 / CreatedAt 2026-12-09 14:30:54）。这是有人在实验一页面拖动滑块后**手动保存**的真实操作记录，不是门禁夹具（A12 夹具是 slope 1.5 / intercept 0.5，门禁自己那条 Id 1046 已自清），所以**保留未删**；要回到账面基线「0 实验记录」就删这一行，但内容不可恢复，删前需备份。

## 踩过的坑（别重试）

- **增量构建会骗人**：用 Copy-Item 把文件恢复回去（时间戳比上一次编译还早）之后，`dotnet build` 报成功但没重编，跑起来仍是旧代码。改了源码时间戳不可信时用 `dotnet build --no-incremental`。
- **库里存的是 UTC**：手工写清理 SQL 时按本地日期删会漏干净。脚本里的 `runStartedAt` 用 `toISOString()`（UTC）才对得上。
- **HTML 中文会被编成数字实体**：断言页面文案前先 `DOMParser` 解码，否则永远匹配不到。
- **并发测试要先看数据**：回归脚本的清理语句不能删掉种子数据（本次误删过 student 的收藏，已改成「恢复成测试前状态」）。
- **ASP.NET Core 的 `data-val` 标在输入框上，不在 `<form>` 上**：判断「表单接了客户端校验」要看 `$.validator.unobtrusive` 是否存在、输入框有没有 `data-val`，不要去查 form 的属性。
- **已登录时访问 `/Auth/Login` 会被直接跳走**：脚本里要换账号登录，必须先 `Network.clearBrowserCookies` 清会话，否则找不到账号密码输入框。
- **`sourceMappingURL` 也算引用**：清理 vendored 库时，min 文件末尾指向的 `.map` 要一并保留，否则开发者工具里会留下悬空引用；MIT 库的 LICENSE 也要留。
- **顶层语句里一旦出现带值的 `return`，所有代码路径都必须返回值**：只想改退出码时用 `Environment.ExitCode = 1;` 配 `return;`，不要写 `return 1;`，否则会连带把 `--init-db` 的成功路径也逼出编译错误。
- **PowerShell 控制台回显 UTF-8 中文会变乱码**：判断文件内容用 `tools.read` 或 `[System.IO.File]::ReadAllText`，不要相信 `Get-Content` 的回显；改写文件用 `ReadAllText` + `WriteAllText(UTF8 无 BOM)` 才不会破坏中文注释。
- `Remove-Item` 被 hard safety policy 拦截 → 用顶层 `rm "路径"` 走 mavis-trash；`Move-Item` / `Copy-Item` 可用。
- `tools.write` 覆盖已存在文件前必须先 `tools.read`；`.cs` 是 LF、`.md`/`.cjs` 是 CRLF（`wwwroot/css` 下两种都有）。
- 实例运行期间 `dotnet build` 报 MSB3021/MSB3027（exe 被占用），不是代码错误；构建前先停实例。
- 无头 Edge 偶发 `ECONNREFUSED`（CDP 端口），重跑即可；按 `--user-data-dir` 含 `yifang-cdp-` 精确清理自己拉起的无头进程。
