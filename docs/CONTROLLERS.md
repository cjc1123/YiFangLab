# 控制器对照表

课程要求对照表：当前共 **31 个有效 Controller、114 个 Action**。每个控制器都满足「至少 3 个 Action、至少 1 个数据库读写、至少 1 个对应视图、至少 1 处前端交互」。`Controllers/AccountPageBase.cs` 是账户页公共基类，提供 `Db`、`CurrentUserId` 等成员，不计入 31 个控制器。

「Action 数」按方法计：同名的 GET / POST 算两个方法，例如 `Note/Create` 的 GET 和 POST。数据库表列的是该控制器实际读写的表；账户页通过基类读取 `Users` 的情况也已计入。

| # | Controller | Action 数 | 主要 Action | 数据库表 | 视图 | 前端交互 |
|---:|---|---:|---|---|---|---|
| 1 | `AdminDashboardController` | 3 | `Index` / `Health` / `Recent` | 全部 14 张表；`Health` 另查 `db.Database` | `AdminDashboard/Index`、`Health`、`Recent` | 统计卡跳转、刷新数据、数据库检查、审计入口 |
| 2 | `AdminDatasetController` | 6 | `Index` / `Create`（GET+POST）/ `Upload` / `Batches` / `Batch` | `Datasets`、`ImportBatches`、`Users`、`UserProfiles` | `AdminDataset/Index`、`Create`、`Batches`、`Batch` | 新建数据集表单、CSV 文件上传与服务端表头校验、批次筛选 |
| 3 | `AdminExperimentController` | 4 | `Index` / `Edit`（GET+POST）/ `TogglePublish` | `Experiments`、`ExperimentRecords`、`ExperimentComments` | `AdminExperiment/Index`、`Edit` | 编辑表单、发布/撤回确认 |
| 4 | `AdminUserController` | 4 | `Index` / `Details` / `ToggleStatus` / `SetRole` | `Users`、`UserProfiles`、`ExperimentRecords`、`ExperimentNotes`、`ExperimentComments`、`ExperimentBookmarks` | `AdminUser/Index`、`Details` | 账号搜索、停用/启用、学生/管理员角色切换（均 POST） |
| 5 | `AuditLogController` | 3 | `Index` / `Details` / `Export` | `AuditLogEntries`、`Users`、`UserProfiles` | `AuditLog/Index`、`Details` | 操作者/动作筛选、分页、CSV 导出 |
| 6 | `AuthController` | 5 | `Login`（GET+POST）/ `Register`（GET+POST）/ `Logout` | `Users` | `Auth/Login`、`Register` | 登录/注册表单、`returnUrl` 回跳、退出 POST |
| 7 | `BookmarkController` | 4 | `Index` / `Toggle` / `Status` / `Remove` | `Experiments`、`ExperimentBookmarks` | `Bookmark/Index` | 收藏列表、实验页 Ajax 收藏切换、取消收藏表单 |
| 8 | `CommentController` | 5 | `Mine` / `Edit`（GET+POST）/ `Delete` / `Reply` | `Users`、`UserProfiles`、`Experiments`、`ExperimentComments` | `Comment/Mine`、`Edit` | 我的评论筛选、编辑表单、删除确认、Ajax 回复 |
| 9 | `DatasetController` | 3 | `Index` / `Details` / `Sources` | `Datasets`、`DataSources`、`Experiments` | `Dataset/Index`、`Details`、`Sources` | 目录卡片、详情页服务端 SVG 散点、来源链、下载入口 |
| 10 | `DatasetDownloadController` | 3 | `Index` / `Csv` / `Json` | `Datasets` | `DatasetDownload/Index` | CSV / JSON 下载按钮 |
| 11 | `DecisionTreeController` | 4 | `Index` / `Evaluate` / `SaveRecord` / `History` | `Experiments`、`ExperimentRecords` | `DecisionTree/Index`、`History`、`Unavailable` | 四气阈值滑块、实时预览、检验 Ajax、样本筛选、保存记录、情景播放 |
| 12 | `DiscussionController` | 4 | `Index` / `Experiment` / `Post` / `Recent` | `Users`、`UserProfiles`、`Experiments`、`ExperimentComments` | `Discussion/Index`、`Experiment`、`Recent`、`_CommentItem` | 四实验入口、讨论串、发帖表单、最新评论 |
| 13 | `ExportController` | 3 | `Index` / `Records` / `Notes` | `Experiments`、`ExperimentRecords`、`ExperimentNotes` | `Export/Index` | 记录 CSV、笔记 CSV 导出按钮 |
| 14 | `FeedbackController` | 3 | `Index` / `Submit` / `Thanks` | `FeedbackEntries`、`AuditLogEntries` | `Feedback/Index`、`Thanks` | 分类反馈表单、正文字数计数、提交成功页 |
| 15 | `GlossaryController` | 3 | `Index` / `Details` / `Random` | `Experiments` | `Glossary/Index`、`Details` | 分类筛选、随机术语跳转 |
| 16 | `HelpController` | 3 | `Index` / `Topic` / `Check` | `Experiments`、`ExperimentRecords`、`ExperimentNotes`、`ExperimentComments`、`ExperimentBookmarks` | `Help/Index`、`Topic`、`Check` | FAQ 折叠、主题导航、学习自查进度 |
| 17 | `HomeController` | 4 | `Index` / `Stats` / `About` / `Error` | `Datasets`、`Experiments`、`ExperimentRecords` | `Home/Index`、`Stats`、`About`；`Views/Shared/Error` | 首页入口卡、站点统计、关于页链接 |
| 18 | `InsightsController` | 3 | `Index` / `Experiments` / `Datasets` | `Experiments`、`ExperimentRecords`、`ExperimentNotes`、`ExperimentComments`、`Datasets`、`DataSources`、`Users` | `Insights/Index`、`Experiments`、`Datasets` | 7/30/90 天切换、表格排序（query） |
| 19 | `LabController` | 3 | `Index` / `Guide` / `Progress` | `Experiments`、`ExperimentRecords` | `Lab/Index`、`Guide`、`Progress` | 四张实验卡、实验指南、我的进度 |
| 20 | `LeaderboardController` | 3 | `Index` / `ByExperiment` / `MyRank` | `Experiments`、`ExperimentRecords`、`Users`、`UserProfiles` | `Leaderboard/Index`、`ByExperiment`、`MyRank`、`_RankTable` | 总榜/单实验标签切换、我的排名 |
| 21 | `LinearFitController` | 3 | `Index` / `History` / `SaveRecord` | `Experiments`、`ExperimentRecords` | `LinearFit/Index`、`History` | 斜率/截距滑块、重置确认、最小二乘开关、Ajax 保存、情景播放 |
| 22 | `NoteController` | 7 | `Index` / `Details` / `Create`（GET+POST）/ `Edit`（GET+POST）/ `Delete` | `Experiments`、`ExperimentNotes`、`Users`、`UserProfiles` | `Note/Index`、`Details`、`Create`、`Edit`、`_Form` | 公开笔记筛选、创建/编辑表单、公开/私有选择、删除确认 |
| 23 | `NoticeController` | 3 | `Index` / `Details` / `Latest` | `Experiments`、`ExperimentRecords`、`ExperimentNotes`、`ExperimentComments` | `Notice/Index`、`Details`、`_Latest` | 分类筛选、公告详情、最新公告 partial |
| 24 | `PersonalSpaceController` | 4 | `Index` / `Records` / `Notes` / `Bookmarks` | `Users`、`Experiments`、`ExperimentRecords`、`ExperimentNotes`、`ExperimentBookmarks` | `PersonalSpace/Index`、`Records`、`Notes`、`Bookmarks` | 统计卡、记录/笔记/收藏列表、各模块入口 |
| 25 | `ProfileController` | 4 | `Index`（GET+POST）/ `Avatar`（GET+POST） | `Users`、`UserProfiles` | `Profile/Index` | 资料表单、头像文件选择、canvas 裁剪与 Ajax 上传、预览 |
| 26 | `QuizController` | 4 | `Index` / `Submit` / `Result` / `History` | `QuizAttempts` | `Quiz/Index`、`Result`、`History` | 单选题选项、Ajax 提交、逐题对错与解析、历史记录 |
| 27 | `RecordController` | 3 | `Index` / `Details` / `Delete` | `Experiments`、`ExperimentRecords`、`RecordPoints` | `Record/Index`、`Details` | 实验类型筛选、参数/结果详情、删除确认 |
| 28 | `SearchController` | 3 | `Index` / `Results` / `Suggest` | `Experiments`、`Datasets`、`ExperimentNotes`、`ExperimentComments`、`Users`、`UserProfiles` | `Search/Index`、`_Results` | 搜索框、输入即时建议、分组结果局部刷新 |
| 29 | `StudyLogController` | 3 | `Index` / `Streak` / `Timeline` | `Experiments`、`ExperimentRecords`、`ExperimentNotes`、`ExperimentComments` | `StudyLog/Index`、`Streak`、`Timeline`、`_ActivityList` | 最近 30 天/本月/上一月切换、活动热力图、时间线筛选 |
| 30 | `TrainTestController` | 3 | `Index` / `History` / `Export` | `Experiments`、`ExperimentRecords` | `TrainTest/Index`、`History` | 拟合/检验两步操作、训练/测试点展示、情景播放、CSV 导出 |
| 31 | `TreeDepthController` | 4 | `Index` / `Compare` / `SaveRecord` / `History` | `Experiments`、`ExperimentRecords` | `TreeDepth/Index`、`History`、`Unavailable` | 「加一层」按钮、剂量阈值滑块、对比 Ajax、双层树与对比条、保存记录 |

## 汇总

| 指标 | 数值 |
|---|---:|
| 有效 Controller | 31 |
| Action 总数 | 114 |
| 含后台权限（`[Authorize(Roles = "Admin")]`）的 Controller | 5（AdminDashboard、AdminDataset、AdminExperiment、AdminUser、AuditLog） |
| 含 Ajax / `fetch` 交互的 Controller | 9（Bookmark、Comment、DecisionTree、Discussion、LinearFit、Profile、Quiz、Search、TreeDepth） |
| 新增表 | `QuizAttempts`、`FeedbackEntries`、`AuditLogEntries` |

## 拆分原则

- **账户与个人内容**：Auth、Profile、PersonalSpace、Record、Export；共用 `AccountPageBase` 读取当前用户。
- **实验工作台与四个实验**：Lab 负责工作台、指南和进度；LinearFit、TrainTest、DecisionTree、TreeDepth 分别对应四关，实验指标全部由服务端重算。
- **数据集**：Dataset 负责目录/详情/来源，DatasetDownload 负责 CSV/JSON 下载。
- **社区**：Discussion 负责列表与发帖，Comment 负责编辑/删除/回复，Note 负责笔记 CRUD，Bookmark 负责收藏。
- **站点服务**：Quiz、StudyLog、Leaderboard、Insights、Search、Glossary、Help、Notice、Feedback。
- **管理后台**：AdminDashboard、AdminUser、AdminExperiment、AdminDataset、AuditLog；敏感操作写 `AuditLogEntries`。
- **首页**：Home 负责首页、统计、关于和错误页。
