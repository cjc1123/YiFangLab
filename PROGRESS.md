# 翻新进度（PROGRESS）

> 长程任务进度账。**上下文被压缩或会话中断后，第一动作是读本文件接续**，不依赖对话记忆，不重复已完成项。
> 状态：进行中 · 最后更新 2026-12-07 · 关联计划：docs/视觉翻新计划.md

## 当前里程碑

**M3 轨道一缺陷修复 —— 进行中（A3 已修，下一项 A4 数据集 FilePath 不校验）**

> 2026-12-07 修正：M2 的登录助手有 bug（密码框被填成账号名），学生页与后台页的基线此前拍到的都是登录页。
> 已修脚本（fb06021）并重拍基线、重跑门禁；本文件的门禁数据以修正后为准。

## 轨道一进度（A1–A14，每项一个提交）

| # | 缺陷 | 状态 | 提交 |
|---|---|---|---|
| A3 | 反馈缺字段直接 500 | 已修 | 1603424 |
| A4 | 管理端 FilePath 不校验（下载可回传任意文件字节） | 待修 | — |
| A2 | 生产环境不自动迁移 | 待裁决后修 | — |
| A1 | 降权后旧 Cookie 仍带 Admin 角色 | 待修 | — |
| A5–A14 | 应修级 | 待修 | — |

## 里程碑清单

| # | 里程碑 | 状态 | 证据 | 提交 |
|---|---|---|---|---|
| M0 | 现状体检 + 视觉基线（47 张，1440/768/390 三档） | 完成 | docs/renovation/baseline/ + baseline.json | c7e0589（已入库） |
| M1 | 翻新计划 + 决策固化 + 进度账 | 完成 | docs/视觉翻新计划.md、DECISIONS.md D-056~D-062 | dafc053 |
| M2 | 门禁固化：验收脚本与基线入库 + visual-check 自动检查 | 完成（证据已修正） | 登录助手修复后重拍 47 张基线；visual-check 65 页 × 3 档零违规 | c7e0589、fb06021 |
| M3 | 轨道一：缺陷修复 A1–A14 | 待办 | — | 每项一个提交 |
| M4 | 轨道二：代码整理（CSS / JS / C# 三批） | 待办 | — | 三批各一个提交 |
| M5 | 轨道三：设计地基 + 组件合并 | 待办 | — | 两个提交 |
| M6 | 轨道三：实验台共享层 | 待办 | — | 每实验页一个提交 |
| M7 | 轨道三：样板页（实验台 / 列表 / 首页 / 后台） | 待办 | — | 每页一个提交 |
| M8 | 轨道三：全站铺开 | 待办 | — | 每页面族一个提交 |
| M9 | 响应式与可访问性回归 | 待办 | — | 一个提交 |
| M10 | 文档与决策收尾（UI-SPEC / CONVENTIONS / README） | 待办 | — | 一个提交 |

## 下一步（接续点）

1. 读 DECISIONS.md 的 D-056 ~ D-062 —— 最高裁决依据
2. 读 docs/视觉翻新计划.md
3. 执行 **M3（轨道一）**：按计划文档「轨道一 · 缺陷修复」的 A1–A14 逐项修，
   **每修完一项立刻本地提交**。当前顺序：A3 → A4 → A2 → A1 → 其余应修级。
4. 每项缺陷修完跑 `node scripts/verify-defects.cjs`（服务端 POST 回归）+ `node scripts/visual-check.cjs`，
   附本次新生成的命令输出作为证据。
5. 两项**需用户裁决**（种子固定账号是否改为仅开发环境播种、生产建库方式）已发问卷，
   答案回来之前不动 A1/A2。

## 常用命令（可直接照抄）

```bash
# 启动开发实例（Development 会自动迁移并播种；数据在 SQL Server LocalDB 的 YiFangLab 库）
dotnet run --project YiFangLab.csproj
# 实例地址 http://localhost:5025 ，账号 admin/Admin1234 、student/Student1234

# 构建门禁
dotnet build -v q --nologo

# 视觉门禁（需要实例已启动）
node scripts/visual-check.cjs http://localhost:5025 "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe" --report docs/renovation/visual-check-report.json

# 重拍视觉基线
node scripts/capture-baseline.cjs http://localhost:5025 "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"

# 一键重置数据库
powershell -ExecutionPolicy Bypass -File scripts/reset-database.ps1
```

注意：实例运行期间 `dotnet build` 会因 exe 被占用而报 MSB3021/MSB3027，**先停实例再构建**。

`scripts/verify-defects.cjs` 会真实提交一条反馈（写 FeedbackEntries 与审计记录），跑完要清掉测试数据。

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
- wwwroot/lib 9.3MB / 60 个文件，实际只引用 5 个；jQuery 87KB 全局加载但零使用
- 89 个视图中 **54 个（61%）混用两套以上类名体系**
- 门禁现状：`node scripts/visual-check.cjs` 当前 **0 违规**；页面数在 65/66 之间随审计表是否有记录变化（脚本动态取真实审计记录号，库为空时跳过该页并写进报告）
- 审计日志表当前 **0 条**：`/AuditLog/Details/1` 返回 404 且响应体为空，用户看到的是浏览器自带错误页 —— A13（无友好 404 页）的直接证据
- 基线：`docs/renovation/baseline/` 47 张（1440 全量 29 张 + 768 九张 + 390 九张），4.6MB，已入库
