// 缺陷回归：绕开前端校验，直接向服务端发 POST / GET，验证修完之后的行为。
// 用法：node scripts/verify-defects.cjs [origin] [edge 路径]
// 环境变量：
//   （A4 读取侧守卫用到的越界路径数据集由脚本自己建、自己删，不需要预置）
//   SQLCMD          sqlcmd 可执行文件路径（缺省用 PATH 里的 sqlcmd）
//   SQL_SERVER      缺省 (localdb)\\MSSQLLocalDB
//   SQL_DATABASE    缺省 YiFangLab
// 依赖实例已启动（dotnet run），账号 student / Student1234 与 admin / Admin1234。
// 脚本会自建临时账号并在结束时清理自己写入的测试数据。
const path = require('node:path');
const fs = require('node:fs');
const { execFileSync } = require('node:child_process');
const { launch, login, wait } = require('./lib/cdp.cjs');

const origin = process.argv[2] || 'http://localhost:5025';
const executable = process.argv[3] || 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';
const outOfBoundsName = 'a4-out-of-bounds-temp';
const sqlcmd = process.env.SQLCMD || 'sqlcmd';
const sqlServer = process.env.SQL_SERVER || '(localdb)\\MSSQLLocalDB';
const sqlDatabase = process.env.SQL_DATABASE || 'YiFangLab';
const runStartedAt = new Date().toISOString().slice(0, 19).replace('T', ' ');

const results = [];
const helperAccounts = [];

function record(name, pass, detail) {
  results.push({ name, pass, detail });
  console.log((pass ? 'PASS ' : 'FAIL ') + name + (detail ? '  -> ' + detail : ''));
}

function runSql(sql) {
  execFileSync(sqlcmd, ['-S', sqlServer, '-d', sqlDatabase, '-E', '-W', '-Q', sql], { stdio: 'inherit' });
}

// 在页面上下文里发同源 POST，自动带上当前会话的防伪令牌。
// fields 是要读取字段级错误的字段名（对应 data-valmsg-for）。
function post(page, url, values, fields) {
  return page.js(`(async () => {
    const tokenEl = document.querySelector('input[name="__RequestVerificationToken"]');
    if (!tokenEl) return { error: '页面里没有防伪令牌' };
    const body = new URLSearchParams(Object.assign(
      { __RequestVerificationToken: tokenEl.value },
      ${JSON.stringify(values)}));
    const response = await fetch(${JSON.stringify(url)}, {
      method: 'POST',
      headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
      body,
      credentials: 'same-origin'
    });
    const html = await response.text();
    const doc = new DOMParser().parseFromString(html, 'text/html');
    const fieldErrors = field => [...doc.querySelectorAll('[data-valmsg-for="' + field + '"]')]
      .map(el => el.textContent.trim())
      .filter(Boolean);
    const errors = {};
    for (const field of ${JSON.stringify(fields || [])}) {
      errors[field] = fieldErrors(field);
    }
    return {
      status: response.status,
      url: response.url,
      errors,
      summary: [...doc.querySelectorAll('.account-validation')].map(el => el.textContent.trim()).filter(Boolean)
    };
  })()`);
}

function get(page, url) {
  return page.js(`(async () => {
    const response = await fetch(${JSON.stringify(url)}, { credentials: 'same-origin' });
    const text = await response.text();
    // 默认 HtmlEncoder 会把中文写成数字实体，断言前先用 DOM 解码。
    const doc = new DOMParser().parseFromString(text, 'text/html');
    return {
      status: response.status,
      url: response.url,
      type: response.headers.get('content-type') || '',
      length: text.length,
      text,
      title: doc.title || ''
    };
  })()`);
}

const stayedOnForm = (result, formPath) => result.status === 200 && (result.url || '').endsWith(formPath);

async function registerAccount(page, account, password) {
  await page.go('/Auth/Register');
  const submitted = await page.js(`(() => {
    const set = (id, value) => {
      const el = document.getElementById(id);
      if (!el) return false;
      el.focus();
      el.value = value;
      el.dispatchEvent(new Event('input', { bubbles: true }));
      el.dispatchEvent(new Event('change', { bubbles: true }));
      return true;
    };
    if (!set('Account', ${JSON.stringify(account)})) return false;
    if (!set('DisplayName', '回归临时账号')) return false;
    if (!set('Password', ${JSON.stringify(password)})) return false;
    if (!set('ConfirmPassword', ${JSON.stringify(password)})) return false;
    document.querySelector('.account-auth form').requestSubmit();
    return true;
  })()`);
  if (!submitted) throw new Error('注册表单结构变了：找不到账号或密码输入框');
  await wait(2500);
}

async function verifyFeedback(page) {
  await page.go('/Feedback');

  const missing = await post(page, '/Feedback/Submit', { Category: '功能建议' }, ['Body']);
  record('A3 完全不带 Body 字段不 500', stayedOnForm(missing, '/Feedback/Submit'),
    'status=' + missing.status + ' url=' + missing.url);

  const empty = await post(page, '/Feedback/Submit', { Category: '功能建议', Body: '' }, ['Body']);
  record('A3 空 Body 不 500', stayedOnForm(empty, '/Feedback/Submit'),
    'status=' + empty.status + ' url=' + empty.url);
  record('A3 空 Body 只给一条提示', empty.errors.Body.length === 1 && empty.errors.Body[0].includes('请先写点内容再提交'),
    'Body 提示：' + JSON.stringify(empty.errors.Body));

  const blank = await post(page, '/Feedback/Submit', { Category: '功能建议', Body: '   ' }, ['Body']);
  record('A3 纯空白 Body 不 500', stayedOnForm(blank, '/Feedback/Submit'),
    'status=' + blank.status + ' url=' + blank.url);
  record('A3 纯空白 Body 只给一条提示', blank.errors.Body.length === 1 && blank.errors.Body[0].includes('请先写点内容再提交'),
    'Body 提示：' + JSON.stringify(blank.errors.Body));

  const short = await post(page, '/Feedback/Submit', { Category: '功能建议', Body: 'abc' }, ['Body']);
  record('A3 过短 Body 只给一条提示', short.errors.Body.length === 1 && short.errors.Body[0].includes('写 5 到 2000 字'),
    'Body 提示：' + JSON.stringify(short.errors.Body));

  const padded = await post(page, '/Feedback/Submit', { Category: '功能建议', Body: '  ab  ' }, ['Body']);
  record('A3 前后空格补足 5 字后按去空格长度提示', padded.errors.Body.length === 1 && padded.errors.Body[0].includes('至少写 5 个字'),
    'Body 提示：' + JSON.stringify(padded.errors.Body));

  const badCategory = await post(page, '/Feedback/Submit', {
    Category: '不存在的分类',
    Body: '这段反馈内容足够长，可以通过校验。'
  }, ['Category']);
  record('A3 非法分类被拦下', stayedOnForm(badCategory, '/Feedback/Submit') && badCategory.errors.Category.length === 1,
    'Category 提示：' + JSON.stringify(badCategory.errors.Category));

  const valid = await post(page, '/Feedback/Submit', {
    Category: '使用问题',
    Body: '回归脚本提交：验证正常反馈仍然可以保存。'
  }, ['Body']);
  record('A3 合法反馈仍能保存', valid.status === 200 && /\/Feedback\/Thanks$/.test(valid.url || ''),
    'status=' + valid.status + ' url=' + valid.url);
}

// A4 读取侧守卫需要一条「已发布、但 FilePath 指向站点外」的数据集。
// 脚本自己建，清理时自己删，这样检查不会因为夹具不在而空转。
function ensureOutOfBoundsDataset() {
  const version = 'A4-oob-' + Date.now().toString().slice(-6);
  runSql("INSERT INTO Datasets (Name, Version, FilePath, Category, Status, RecordCount, CreatedAt)" +
    " VALUES (N'" + outOfBoundsName + "', N'" + version + "', N'C:\\Windows\\win.ini', N'Teaching', N'Published', 0, SYSUTCDATETIME())");
  const id = parseInt(String(execFileSync(sqlcmd,
    ['-S', sqlServer, '-d', sqlDatabase, '-E', '-W', '-h', '-1', '-Q',
     "SELECT Id FROM Datasets WHERE Name = N'" + outOfBoundsName + "' AND Version = N'" + version + "'"],
    { encoding: 'utf8' })).trim(), 10);
  if (!Number.isFinite(id)) throw new Error('越界路径数据集没建成功');
  return id;
}

async function verifyDatasetPath(page) {
  await page.go('/AdminDataset/Create');

  const rejected = [
    ['绝对路径', 'C:\\Windows\\win.ini'],
    ['.. 逃逸', 'Data/Labs/../../../Windows/win.ini'],
    ['白名单外目录', 'appsettings.json'],
    ['非 json 扩展名', 'Data/Labs/notes.txt']
  ];

  for (const [label, filePath] of rejected) {
    const result = await post(page, '/AdminDataset/Create', {
      Name: 'A4回归临时数据集',
      Version: 'A4-' + Date.now().toString().slice(-6),
      FilePath: filePath,
      Category: 'Teaching',
      Status: 'Draft'
    }, ['FilePath']);
    const blocked = stayedOnForm(result, '/AdminDataset/Create') && result.errors.FilePath.length === 1;
    record('A4 登记被拒：' + label, blocked,
      'status=' + result.status + ' url=' + result.url + ' 提示：' + JSON.stringify(result.errors.FilePath));
  }

  const accepted = await post(page, '/AdminDataset/Create', {
    Name: 'A4回归临时数据集',
    Version: 'A4-' + Date.now().toString().slice(-6),
    FilePath: 'Data/Labs/linear-fit-pharmacopoeia-2020.json',
    Category: 'Teaching',
    Status: 'Draft'
  }, ['FilePath']);
  record('A4 白名单内路径仍可登记', accepted.status === 200 && /\/AdminDataset$/.test(accepted.url || ''),
    'status=' + accepted.status + ' url=' + accepted.url);

  // 读取侧守卫：库里预置一条越界路径的已发布数据集，下载接口必须 404 且不回传字节。
  const badDatasetId = ensureOutOfBoundsDataset();
  if (badDatasetId) {
    // 404 的响应体现在是中文状态码页（A13），关键是绝不回传目标文件的内容。
    const json = await get(page, '/DatasetDownload/Json/' + badDatasetId);
    record('A4 越界路径的 JSON 下载返回 404 且不回传文件内容',
      json.status === 404 && json.title.includes('找不到这个页面') && !json.text.startsWith(';'),
      'status=' + json.status + ' length=' + json.length);

    const csv = await get(page, '/DatasetDownload/Csv/' + badDatasetId);
    record('A4 越界路径的 CSV 下载返回 404 且不回传文件内容',
      csv.status === 404 && csv.title.includes('找不到这个页面') && !csv.text.startsWith(';'),
      'status=' + csv.status + ' length=' + csv.length);
  } else {
    console.log('SKIP A4 读取侧守卫 :: 未提供 BAD_DATASET_ID');
  }

  const normal = await get(page, '/DatasetDownload/Json/1');
  record('A4 正常数据集下载不受影响', normal.status === 200 && normal.type.includes('application/json'),
    'status=' + normal.status + ' type=' + normal.type + ' length=' + normal.length);

  const detail = await get(page, '/Dataset/Details/1');
  record('A4 数据集详情页不受影响', detail.status === 200,
    'status=' + detail.status);
}

// A1：改角色只写库，不动对方浏览器里的 Cookie；中间件必须比对角色并踢掉旧票据。
async function verifyRoleRevocation() {
  const account = 'a1helper' + Date.now().toString().slice(-6);
  const password = 'Verify1234';
  helperAccounts.push(account);

  const actor = await launch({ executable, origin });
  const target = await launch({ executable, origin });

  try {
    // 1) 注册临时账号（注册后自动登录为学生）
    await registerAccount(target, account, password);

    // 2) 把它提升为管理员，让它拿到带 Admin 角色的 Cookie
    runSql(`UPDATE Users SET Role = N'Admin' WHERE Account = N'${account}'`);
    await target.send('Network.clearBrowserCookies');
    await login(target, account, password);

    const before = await get(target, '/AdminDashboard');
    record('A1 提升为管理员后能进后台', before.status === 200 && /\/AdminDashboard$/.test(before.url || ''),
      'status=' + before.status + ' url=' + before.url);

    // 3) 由真实管理员走 SetRole 接口把它降回学生
    await login(actor, 'admin', 'Admin1234');
    await actor.go('/AdminUser');
    const targetId = await actor.js(`(() => {
      for (const row of document.querySelectorAll('tr')) {
        if (!row.innerText.includes(${JSON.stringify(account)})) continue;
        const link = row.querySelector('a[href*="/AdminUser/Details/"]');
        if (!link) continue;
        const match = link.getAttribute('href').match(/Details\\/(\\d+)/);
        if (match) return match[1];
      }
      return null;
    })()`);
    if (!targetId) throw new Error('在用户列表里找不到临时账号 ' + account);

    await actor.go('/AdminUser/Details/' + targetId);
    const demote = await post(actor, '/AdminUser/SetRole/' + targetId, { role: 'Student' }, []);
    record('A1 降权接口调用成功', demote.status === 200 && /\/AdminUser\/Details\//.test(demote.url || ''),
      'status=' + demote.status + ' url=' + demote.url);

    // 4) 目标浏览器里的旧 Cookie 仍带 Admin：再访问后台必须被踢回登录页
    const after = await get(target, '/AdminDashboard');
    record('A1 降权后旧 Cookie 立即失效', /\/Auth\/Login/.test(after.url || ''),
      'status=' + after.status + ' url=' + after.url);

    // 5) 重新登录后确实没有后台权限
    await target.send('Network.clearBrowserCookies');
    await login(target, account, password);
    const relogin = await get(target, '/AdminDashboard');
    record('A1 重新登录后没有后台权限', relogin.status === 403,
      'status=' + relogin.status + ' url=' + relogin.url);
  } finally {
    await actor.close();
    await target.close();
  }
}

// A9：导出的 CSV 里以 = + - @ 开头的单元格必须补前导单引号，Excel 才不会把它当成公式执行。
async function verifyCsvNotes(page) {
  await page.go('/Note/Create');
  const experimentId = await page.js('(() => { const el = document.querySelector(' + JSON.stringify('select[name="ExperimentId"]') + '); return el && el.value ? el.value : null; })()');
  if (!experimentId) throw new Error('笔记表单里没有可选的实验');

  const created = await post(page, '/Note/Create', {
    ExperimentId: experimentId,
    Title: '=1+1',
    Summary: '@SUM(A1)',
    Body: '回归脚本写入：验证导出 CSV 的公式注入防护，正文里带一个"引号"。'
  }, []);
  record('A9 危险前缀的笔记可以正常创建', created.status === 200 && /\/Note\/Details\//.test(created.url || ''),
    'status=' + created.status + ' url=' + created.url);

  const csv = await get(page, '/Export/Notes');
  const text = csv.text || '';
  record('A9 笔记导出返回 CSV', csv.status === 200 && (csv.type || '').includes('text/csv'),
    'status=' + csv.status + ' type=' + csv.type + ' length=' + csv.length);
  record('A9 标题 =1+1 被补前导单引号', text.includes('"\'=1+1"') && !text.includes(',"=1+1"'),
    '片段：' + JSON.stringify(text.slice(Math.max(0, text.indexOf('=1+1') - 4), text.indexOf('=1+1') + 6)));
  record('A9 摘要 @SUM(A1) 被补前导单引号', text.includes('"\'@SUM(A1)"'),
    '片段：' + JSON.stringify(text.slice(Math.max(0, text.indexOf('@SUM') - 4), text.indexOf('@SUM') + 10)));
  record('A9 正文里的引号仍然翻倍', text.includes('一个""引号'),
    '片段：' + JSON.stringify(text.slice(Math.max(0, text.indexOf('引号') - 8), text.indexOf('引号') + 4)));
}

async function verifyCsvAdmin(page) {
  // 1) 数据集 CSV：临时登记一个指向临时数据文件的数据集，条目名以 = 和 + 开头。
  const tempRelative = 'Data/Labs/zz-a9-formula-temp.json';
  const tempAbsolute = path.join(__dirname, '..', 'Data', 'Labs', 'zz-a9-formula-temp.json');
  fs.writeFileSync(tempAbsolute, JSON.stringify({
    scope: 'A9 回归临时数据',
    samples: [
      { entryId: 1, name: '=1+1', lower: 1, upper: 2 },
      { entryId: 2, name: '+cmd', lower: 2, upper: 3 }
    ]
  }), 'utf8');

  await page.go('/AdminDataset/Create');
  const created = await post(page, '/AdminDataset/Create', {
    Name: 'A9回归临时数据集',
    Version: 'A9-' + Date.now().toString().slice(-6),
    FilePath: tempRelative,
    Category: 'Teaching',
    Status: 'Published'
  }, ['FilePath']);
  record('A9 临时数据集登记成功', created.status === 200 && /\/AdminDataset$/.test(created.url || ''),
    'status=' + created.status + ' url=' + created.url + ' 提示：' + JSON.stringify(created.errors.FilePath));

  const idOut = execFileSync(sqlcmd,
    ['-S', sqlServer, '-d', sqlDatabase, '-E', '-W', '-h', '-1', '-Q',
     "SELECT Id FROM Datasets WHERE FilePath = N'" + tempRelative + "'"],
    { encoding: 'utf8' });
  const datasetId = parseInt(String(idOut).trim(), 10);
  if (!Number.isFinite(datasetId)) throw new Error('没查到临时数据集编号：' + idOut);

  const datasetCsv = await get(page, '/DatasetDownload/Csv/' + datasetId);
  const datasetText = datasetCsv.text || '';
  record('A9 数据集 CSV 里危险条目名被补前导单引号',
    datasetCsv.status === 200 && datasetText.includes('"\'=1+1"') && datasetText.includes('"\'+cmd"'),
    'status=' + datasetCsv.status + ' length=' + datasetCsv.length + ' 片段：' + JSON.stringify(datasetText.slice(0, 120)));

  // 2) 审计导出：直接插一条动作与详情都以危险前缀开头的记录。
  runSql("INSERT INTO AuditLogEntries (ActorId, Action, TargetType, TargetId, Detail, CreatedAt) VALUES (NULL, N'=1+1', N'Dataset', NULL, N'@SUM(A1)', SYSUTCDATETIME())");
  const auditCsv = await get(page, '/AuditLog/Export');
  const auditText = auditCsv.text || '';
  record('A9 审计导出里危险前缀被补前导单引号',
    auditCsv.status === 200 && auditText.includes('"\'=1+1"') && auditText.includes('"\'@SUM(A1)"'),
    'status=' + auditCsv.status + ' length=' + auditCsv.length);
}

// A12：只读查询补 AsNoTracking 之后，实验记录仍然要能正常保存（服务端重算 MSE 与 R²）。
async function verifyLinearFitSave(page) {
  await page.go('/LinearFit');
  const result = await page.js('(async () => {' +
    ' const tokenEl = document.querySelector(\'input[name="__RequestVerificationToken"]\');' +
    ' if (!tokenEl) return { error: "页面里没有防伪令牌" };' +
    ' const response = await fetch("/LinearFit/SaveRecord", {' +
    '   method: "POST",' +
    '   headers: { "Content-Type": "application/json", "X-Requested-With": "XMLHttpRequest", "RequestVerificationToken": tokenEl.value },' +
    '   body: JSON.stringify({ slope: 1.5, intercept: 0.5, durationSeconds: 12 }),' +
    '   credentials: "same-origin"' +
    ' });' +
    ' return { status: response.status, text: await response.text() };' +
    '})()');

  let payload = null;
  try { payload = JSON.parse(result.text); } catch { payload = null; }
  record('A12 实验记录仍能保存',
    result.status === 200 && payload && payload.ok === true && Number.isFinite(payload.recordId),
    'status=' + result.status + ' 返回=' + JSON.stringify(payload));
}

// A10：实验页的数据文件缺失时统一给 503 友好页（页面）或 503 JSON（接口），不能 500。
// 做法：把数据文件临时改名，跑完检查再改回来，并确认恢复后指标不变。
async function verifyDataUnavailable(page) {
  const datasetFile = path.join(__dirname, '..', 'Data', 'Labs', 'linear-fit-pharmacopoeia-2020.json');
  const backup = datasetFile + '.a10bak';

  await page.go('/Feedback');
  fs.renameSync(datasetFile, backup);
  try {
    await wait(1500);

    const index = await get(page, '/LinearFit');
    record('A10 实验一数据缺失返回 503 友好页',
      index.status === 503 && index.title.includes('实验数据暂时不可用'),
      'status=' + index.status + ' title=' + index.title);

    const trainTest = await get(page, '/TrainTest');
    record('A10 实验二数据缺失返回 503 友好页',
      trainTest.status === 503 && trainTest.title.includes('实验数据暂时不可用'),
      'status=' + trainTest.status + ' title=' + trainTest.title);

    const exportCsv = await get(page, '/TrainTest/Export');
    record('A10 实验二导出数据缺失返回 503 友好页',
      exportCsv.status === 503 && exportCsv.title.includes('实验数据暂时不可用'),
      'status=' + exportCsv.status + ' title=' + exportCsv.title);

    const save = await page.js('(async () => {' +
      ' const tokenEl = document.querySelector(\'input[name="__RequestVerificationToken"]\');' +
      ' if (!tokenEl) return { error: "页面里没有防伪令牌" };' +
      ' const response = await fetch("/LinearFit/SaveRecord", {' +
      '   method: "POST",' +
      '   headers: { "Content-Type": "application/json", "X-Requested-With": "XMLHttpRequest", "RequestVerificationToken": tokenEl.value },' +
      '   body: JSON.stringify({ slope: 1.5, intercept: 0.5, durationSeconds: 12 }),' +
      '   credentials: "same-origin"' +
      ' });' +
      ' return { status: response.status, text: await response.text() };' +
      '})()');
    let payload = null;
    try { payload = JSON.parse(save.text); } catch { payload = null; }
    record('A10 实验一保存接口数据缺失返回 503 JSON',
      save.status === 503 && payload && payload.ok === false,
      'status=' + save.status + ' 返回=' + JSON.stringify(payload));
  } finally {
    fs.renameSync(backup, datasetFile);
  }

  // 文件读回来后指标必须一字不差：479 训练、120 测试。
  await wait(6000);
  const restored = await get(page, '/TrainTest');
  record('A10 数据恢复后实验二正常且划分不变',
    restored.status === 200 && restored.text.includes('479') && restored.text.includes('120'),
    'status=' + restored.status + ' length=' + restored.length);

  const fit = await get(page, '/LinearFit');
  record('A10 数据恢复后实验一正常', fit.status === 200, 'status=' + fit.status);
}

// A10 续：实验三与实验四共用辛味数据文件，缺失时同样要给 503 友好页，而且必须走共享的那一张。
async function verifyPungencyUnavailable(page) {
  const datasetFile = path.join(__dirname, '..', 'Data', 'Labs', 'pungency-tree-591.json');
  const backup = datasetFile + '.a10bak';

  await page.go('/Feedback');
  fs.renameSync(datasetFile, backup);
  try {
    await wait(1500);

    const single = await get(page, '/DecisionTree');
    record('A10 实验三数据缺失返回 503 友好页',
      single.status === 503 && single.title.includes('实验数据暂时不可用'),
      'status=' + single.status + ' title=' + single.title);

    const depth = await get(page, '/TreeDepth');
    record('A10 实验四数据缺失返回 503 友好页',
      depth.status === 503 && depth.title.includes('实验数据暂时不可用'),
      'status=' + depth.status + ' title=' + depth.title);

    // 四个实验必须共用同一张 503 页：通用文案在，且不能再出现写死「实验三 / 实验四」的旧页。
    const sharedCopy = '这个实验的数据文件暂时读不出来';
    record('A10 实验三走的是共享 503 页',
      single.text.includes(sharedCopy) && !single.text.includes('实验三无法开始'),
      'length=' + single.length);
    record('A10 实验四走的是共享 503 页',
      depth.text.includes(sharedCopy) && !depth.text.includes('实验四无法开始'),
      'length=' + depth.length);
  } finally {
    fs.renameSync(backup, datasetFile);
  }

  // 文件读回来后指标必须一字不差：591 条样本、准确率 75.3%、基线 62.6%。
  await wait(6000);
  const restoredSingle = await get(page, '/DecisionTree');
  record('A10 数据恢复后实验三正常且指标不变',
    restoredSingle.status === 200 && restoredSingle.text.includes('591')
      && restoredSingle.text.includes('75.3') && restoredSingle.text.includes('62.6'),
    'status=' + restoredSingle.status + ' length=' + restoredSingle.length);

  const restoredDepth = await get(page, '/TreeDepth');
  record('A10 数据恢复后实验四正常',
    restoredDepth.status === 200 && restoredDepth.text.includes('591'),
    'status=' + restoredDepth.status + ' length=' + restoredDepth.length);
}


// A14：头像入库前要确认图片真的能打开。只过魔数的截断图、改坏一个字节的图、只有文件头的 JPEG 都必须被拒。
function uploadAvatar(page, bytes, fileName) {
  const base64 = Buffer.from(bytes).toString('base64');
  return page.js('(async () => {' +
    ' const tokenEl = document.querySelector(\'input[name="__RequestVerificationToken"]\');' +
    ' if (!tokenEl) return { error: "页面里没有防伪令牌" };' +
    ' const binary = atob(' + JSON.stringify(base64) + ');' +
    ' const bytes = new Uint8Array(binary.length);' +
    ' for (let index = 0; index < binary.length; index++) bytes[index] = binary.charCodeAt(index);' +
    ' const form = new FormData();' +
    ' form.append("file", new Blob([bytes]), ' + JSON.stringify(fileName) + ');' +
    ' const response = await fetch("/Profile/Avatar", {' +
    '   method: "POST",' +
    '   headers: { "X-Requested-With": "XMLHttpRequest", "RequestVerificationToken": tokenEl.value },' +
    '   body: form,' +
    '   credentials: "same-origin"' +
    ' });' +
    ' return { status: response.status, text: await response.text() };' +
    '})()');
}

// 结构完整但像素极小的 JPEG：SOI、APP0、SOF0（16×16）、SOS、少量熵数据、EOI。
function buildMinimalJpeg() {
  return Buffer.from([
    0xFF, 0xD8,
    0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01, 0x01, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00,
    0xFF, 0xC0, 0x00, 0x11, 0x08, 0x00, 0x10, 0x00, 0x10, 0x03, 0x01, 0x11, 0x00, 0x02, 0x11, 0x01, 0x03, 0x11, 0x01,
    0xFF, 0xDA, 0x00, 0x0C, 0x03, 0x01, 0x00, 0x02, 0x11, 0x03, 0x11, 0x00, 0x3F, 0x00,
    0x00, 0x00, 0x00,
    0xFF, 0xD9
  ]);
}

// 1×1 的无损 WebP：RIFF 容器 + VP8L 块。
function buildMinimalWebp() {
  return Buffer.from([
    0x52, 0x49, 0x46, 0x46, 0x11, 0x00, 0x00, 0x00, 0x57, 0x45, 0x42, 0x50,
    0x56, 0x50, 0x38, 0x4C, 0x05, 0x00, 0x00, 0x00, 0x2F, 0x00, 0x00, 0x00, 0x00
  ]);
}

async function verifyAvatarUpload(page) {
  await page.go('/Profile');
  const imagesDir = path.join(__dirname, '..', 'wwwroot', 'images');

  const accepted = ['yifang-default-user-avatar.png', 'single-feature-tree-preview.png',
    'train-test-preview.png', 'two-feature-tree-preview.png', 'linear-regression-preview.png'];
  for (const name of accepted) {
    const bytes = fs.readFileSync(path.join(imagesDir, name));
    const result = await uploadAvatar(page, bytes, name);
    let payload = null;
    try { payload = JSON.parse(result.text); } catch { payload = null; }
    record('A14 完好的 PNG 可以上传：' + name,
      result.status === 200 && payload && payload.ok === true,
      'status=' + result.status + ' 返回=' + JSON.stringify(payload));
  }

  const full = fs.readFileSync(path.join(imagesDir, 'single-feature-tree-preview.png'));
  const truncated = full.subarray(0, Math.floor(full.length * 0.6));
  const corrupted = Buffer.from(full);
  corrupted[Math.floor(corrupted.length / 2)] ^= 0xFF;
  const headerOnlyJpeg = Buffer.from([0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46,
    0x00, 0x01, 0x01, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00]);
  const truncatedWebp = buildMinimalWebp().subarray(0, 21);

  const rejected = [
    ['截断的 PNG', truncated, 'cut.png'],
    ['改坏一个字节的 PNG', corrupted, 'bad.png'],
    ['只有文件头的 JPEG', headerOnlyJpeg, 'head.jpg'],
    ['被截断的 WebP', truncatedWebp, 'cut.webp']
  ];
  for (const [label, bytes, fileName] of rejected) {
    const result = await uploadAvatar(page, bytes, fileName);
    let payload = null;
    try { payload = JSON.parse(result.text); } catch { payload = null; }
    record('A14 被拒：' + label,
      result.status === 400 && payload && payload.ok === false,
      'status=' + result.status + ' 返回=' + JSON.stringify(payload));
  }

  for (const [label, bytes, fileName] of [
    ['结构完整的 JPEG', buildMinimalJpeg(), 'ok.jpg'],
    ['结构完整的 WebP', buildMinimalWebp(), 'ok.webp']
  ]) {
    const result = await uploadAvatar(page, bytes, fileName);
    let payload = null;
    try { payload = JSON.parse(result.text); } catch { payload = null; }
    record('A14 可以上传：' + label,
      result.status === 200 && payload && payload.ok === true,
      'status=' + result.status + ' 返回=' + JSON.stringify(payload));
  }
}

// A7：上传通过后，数据集的记录数要按数据文件里的样本条数回填，不能停在登记时的 0，
// 也不能拿上传 CSV 的行数顶替（详情页自己会读文件算统计，两个数不一致会互相打架）。
const a7DatasetName = 'a7-temp-dataset';
let importsBefore = null;

function uploadCsv(page, url, fields, text, fileName) {
  return page.js('(async () => {' +
    ' const tokenEl = document.querySelector(\'input[name="__RequestVerificationToken"]\');' +
    ' if (!tokenEl) return { error: "页面里没有防伪令牌" };' +
    ' const form = new FormData();' +
    ' const fields = ' + JSON.stringify(fields) + ';' +
    ' for (const key of Object.keys(fields)) form.append(key, fields[key]);' +
    ' form.append("Upload.File", new Blob([' + JSON.stringify(text) + '], { type: "text/csv" }), ' + JSON.stringify(fileName) + ');' +
    ' const response = await fetch(' + JSON.stringify(url) + ', {' +
    '   method: "POST",' +
    '   headers: { "X-Requested-With": "XMLHttpRequest", "RequestVerificationToken": tokenEl.value },' +
    '   body: form,' +
    '   credentials: "same-origin"' +
    ' });' +
    ' const html = await response.text();' +
    ' const doc = new DOMParser().parseFromString(html, "text/html");' +
    ' return { status: response.status, url: response.url, plain: doc.body ? doc.body.textContent : "" };' +
    '})()');
}

async function verifyUploadRecordCount(page) {
  const version = 'A7-' + Date.now().toString().slice(-6);
  const importsDir = path.join(__dirname, '..', 'App_Data', 'imports');
  importsBefore = fs.existsSync(importsDir) ? new Set(fs.readdirSync(importsDir)) : new Set();

  await page.go('/AdminDataset/Create');
  const created = await post(page, '/AdminDataset/Create', {
    Name: a7DatasetName,
    Version: version,
    FilePath: 'Data/Labs/linear-fit-pharmacopoeia-2020.json',
    Category: 'Teaching',
    Status: 'Draft'
  }, ['Name']);
  record('A7 登记数据集成功', created.status === 200 && /\/AdminDataset$/.test(created.url || ''),
    'status=' + created.status + ' url=' + created.url);

  const datasetId = parseInt(String(execFileSync(sqlcmd,
    ['-S', sqlServer, '-d', sqlDatabase, '-E', '-W', '-h', '-1', '-Q',
     "SELECT Id FROM Datasets WHERE Name = N'" + a7DatasetName + "' AND Version = N'" + version + "'"],
    { encoding: 'utf8' })).trim(), 10);
  if (!Number.isFinite(datasetId)) throw new Error('没查到 A7 临时数据集编号');

  const afterCreate = parseInt(String(execFileSync(sqlcmd,
    ['-S', sqlServer, '-d', sqlDatabase, '-E', '-W', '-h', '-1', '-Q',
     'SELECT RecordCount FROM Datasets WHERE Id = ' + datasetId],
    { encoding: 'utf8' })).trim(), 10);
  record('A7 登记时记录数已按数据文件回填', afterCreate === 599, 'RecordCount=' + afterCreate);

  await page.go('/AdminDataset');
  const uploaded = await uploadCsv(page, '/AdminDataset/Upload',
    { 'Upload.DatasetId': String(datasetId) },
    '药材,剂量下限,剂量上限\n甘草,3,9\n人参,3,9\n', 'a7.csv');
  record('A7 上传通过并给出识别行数',
    uploaded.status === 200 && /\/AdminDataset\/Batches/.test(uploaded.url || '') &&
    (uploaded.plain || '').includes('共识别 2 行数据'),
    'status=' + uploaded.status + ' url=' + uploaded.url);

  const rowCount = parseInt(String(execFileSync(sqlcmd,
    ['-S', sqlServer, '-d', sqlDatabase, '-E', '-W', '-h', '-1', '-Q',
     'SELECT TOP 1 [RowCount] FROM ImportBatches WHERE DatasetId = ' + datasetId + ' ORDER BY Id DESC'],
    { encoding: 'utf8' })).trim(), 10);
  record('A7 导入批次记下的是 CSV 行数', rowCount === 2, 'RowCount=' + rowCount);

  const afterUpload = parseInt(String(execFileSync(sqlcmd,
    ['-S', sqlServer, '-d', sqlDatabase, '-E', '-W', '-h', '-1', '-Q',
     'SELECT RecordCount FROM Datasets WHERE Id = ' + datasetId],
    { encoding: 'utf8' })).trim(), 10);
  record('A7 上传后记录数仍是数据文件的样本数', afterUpload === 599, 'RecordCount=' + afterUpload);
}

function cleanupTestData() {
  const statements = [
    "DELETE FROM FeedbackEntries WHERE Body LIKE N'%回归脚本提交%'",
    "DELETE FROM Datasets WHERE Name = N'A4回归临时数据集'",
    "DELETE FROM Datasets WHERE Name = N'" + outOfBoundsName + "'",
    "DELETE FROM ImportBatches WHERE DatasetId IN (SELECT Id FROM Datasets WHERE Name = N'" + a7DatasetName + "')",
    "DELETE FROM Datasets WHERE Name = N'" + a7DatasetName + "'",
    "DELETE FROM Datasets WHERE FilePath = N'Data/Labs/zz-a9-formula-temp.json'",
    "DELETE FROM ExperimentNotes WHERE Title = N'=1+1'",
    `DELETE FROM ExperimentRecords WHERE CreatedAt >= '${runStartedAt}'`,
    "UPDATE UserProfiles SET AvatarData = NULL, AvatarContentType = NULL, AvatarUpdatedAt = NULL" +
    " WHERE UserId = (SELECT Id FROM Users WHERE Account = N'student')",
    `DELETE FROM AuditLogEntries WHERE CreatedAt >= '${runStartedAt}'`
  ];
  for (const account of helperAccounts) {
    statements.push(
      `DELETE FROM UserProfiles WHERE UserId IN (SELECT Id FROM Users WHERE Account = N'${account}')`,
      `DELETE FROM Users WHERE Account = N'${account}'`
    );
  }
  runSql(statements.join('; '));

  // 上传时落盘的 CSV 不真删，移进 .trash/。
  const importsDir = path.join(__dirname, '..', 'App_Data', 'imports');
  if (importsBefore && fs.existsSync(importsDir)) {
    const trash = path.join(__dirname, '..', '.trash');
    fs.mkdirSync(trash, { recursive: true });
    for (const name of fs.readdirSync(importsDir)) {
      if (importsBefore.has(name)) continue;
      fs.renameSync(path.join(importsDir, name), path.join(trash, name));
    }
  }

  // 临时数据文件不真删，移进 .trash/。
  const tempAbsolute = path.join(__dirname, '..', 'Data', 'Labs', 'zz-a9-formula-temp.json');
  if (fs.existsSync(tempAbsolute)) {
    const trash = path.join(__dirname, '..', '.trash');
    fs.mkdirSync(trash, { recursive: true });
    fs.renameSync(tempAbsolute, path.join(trash, 'zz-a9-formula-temp.json'));
  }
}

// A13：4xx/5xx 且没有响应体时必须给出中文状态码页，状态码保持不变。
async function verifyStatusPages(page) {
  // 先落到同源页面，否则 about:blank 上发不了相对地址的 fetch。
  await page.go('/');

  const unknown = await get(page, '/NoSuchPage');
  record('A13 未知路由返回 404 且是中文页', unknown.status === 404 && unknown.title.includes('找不到这个页面'),
    'status=' + unknown.status + ' length=' + unknown.length);

  const missingDataset = await get(page, '/Dataset/Details/9999');
  record('A13 不存在的数据集详情返回 404 且是中文页',
    missingDataset.status === 404 && missingDataset.title.includes('找不到这个页面'),
    'status=' + missingDataset.status + ' length=' + missingDataset.length);

  const home = await get(page, '/');
  record('A13 正常页面不受影响', home.status === 200 && home.length > 1000,
    'status=' + home.status + ' length=' + home.length);

  // 留一张 404 页截图作为视觉证据。
  await page.viewport(1440, 1000);
  await page.go('/NoSuchPage');
  await page.shot(path.join(__dirname, '..', 'docs', 'renovation', 'a13-404-1440.png'));
}

async function main() {
  const page = await launch({ executable, origin });
  try {
    await verifyStatusPages(page);

    await login(page, 'student', 'Student1234');
    await verifyFeedback(page);
    await verifyCsvNotes(page);
    await verifyLinearFitSave(page);
    await verifyAvatarUpload(page);

    await page.send('Network.clearBrowserCookies');
    await login(page, 'admin', 'Admin1234');
    await verifyDatasetPath(page);
    await verifyCsvAdmin(page);
    await verifyDataUnavailable(page);
    await verifyPungencyUnavailable(page);
    await verifyUploadRecordCount(page);
  } finally {
    await page.close();
  }

  try {
    await verifyRoleRevocation();
  } catch (error) {
    record('A1 角色吊销流程跑通', false, error.message);
  }

  try {
    cleanupTestData();
  } catch (error) {
    console.log('WARN 清理测试数据失败：' + error.message);
  }

  const failed = results.filter(item => !item.pass);
  console.log('\n合计 ' + results.length + ' 项，失败 ' + failed.length + ' 项。');
  process.exitCode = failed.length === 0 ? 0 : 1;
}

main().catch(error => {
  console.error(error);
  process.exitCode = 1;
});
