// 并发回归：A5 收藏 Toggle 与 A6 数据集重名同版本，高并发下不能出现 500。
// 用法：node scripts/verify-concurrency.cjs [origin] [edge 路径]
// 环境变量：SQLCMD、SQL_SERVER、SQL_DATABASE 同 verify-defects.cjs；PARALLEL 缺省 12。
// 依赖实例已启动，账号 student1 / Student1 与 admin / Admin1234。
// 脚本会写入临时数据集、收藏与审计记录，结束时自行清理。
const { execFileSync } = require('node:child_process');
const { launch, login, wait } = require('./lib/cdp.cjs');

const origin = process.argv[2] || 'http://localhost:5025';
const executable = process.argv[3] || 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';
const sqlcmd = process.env.SQLCMD || 'sqlcmd';
const sqlServer = process.env.SQL_SERVER || '(localdb)\\MSSQLLocalDB';
const sqlDatabase = process.env.SQL_DATABASE || 'YiFangLab';
const runStartedAt = new Date().toISOString().slice(0, 19).replace('T', ' ');
const perSession = Number(process.env.PARALLEL || 12);
const tempDatasetName = 'a6-concurrency-temp';
let touchedExperimentId = null;
let bookmarkExistedBefore = false;

const results = [];

function record(name, pass, detail) {
  results.push({ name, pass, detail });
  console.log((pass ? 'PASS ' : 'FAIL ') + name + (detail ? '  -> ' + detail : ''));
}

function runSql(sql) {
  execFileSync(sqlcmd, ['-S', sqlServer, '-d', sqlDatabase, '-E', '-W', '-Q', sql], { stdio: 'inherit' });
}

function querySql(sql) {
  return String(execFileSync(sqlcmd,
    ['-S', sqlServer, '-d', sqlDatabase, '-E', '-W', '-h', '-1', '-Q', sql],
    { encoding: 'utf8' })).trim();
}

// 在页面上下文里并发发 N 个同源 POST，共用当前页面的防伪令牌。
function burst(page, url, values, count) {
  const run = async (url, values, count) => {
    const tokenEl = document.querySelector('input[name="__RequestVerificationToken"]');
    if (!tokenEl) return { error: '页面里没有防伪令牌' };
    const send = async () => {
      const body = new URLSearchParams(
        Object.assign({ __RequestVerificationToken: tokenEl.value }, values));
      const response = await fetch(url, {
        method: 'POST',
        headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
        body,
        credentials: 'same-origin'
      });
      const text = await response.text();
      // 默认 HtmlEncoder 会把中文写成数字实体，断言前先解码成纯文本。
      const doc = new DOMParser().parseFromString(text, 'text/html');
      return { status: response.status, url: response.url, text, plain: doc.body ? doc.body.textContent : '' };
    };
    const all = await Promise.all(Array.from({ length: count }, send));
    return { all };
  };
  return page.js('(' + run.toString() + ')(' + JSON.stringify(url) + ',' + JSON.stringify(values) + ',' + count + ')');
}

async function verifyBookmarkToggle() {
  const experimentId = parseInt(querySql('SELECT TOP 1 Id FROM Experiments ORDER BY Id'), 10);
  if (!Number.isFinite(experimentId)) throw new Error('库里没有实验记录');
  touchedExperimentId = experimentId;
  bookmarkExistedBefore = parseInt(querySql(
    "SELECT COUNT(*) FROM ExperimentBookmarks WHERE ExperimentId = " + experimentId +
    " AND UserId = (SELECT Id FROM Users WHERE Account = N'student1')"), 10) > 0;

  const sessions = [await launch({ executable, origin }), await launch({ executable, origin })];
  try {
    for (const session of sessions) {
      await login(session, 'student1', 'Student1');
      await session.go('/LinearFit');
    }

    const batches = await Promise.all(
      sessions.map(session => burst(session, '/Bookmark/Toggle', { experimentId }, perSession)));
    const responses = batches.flatMap(item => (item && item.all) || []);
    if (responses.length === 0) throw new Error('并发请求没有发出去：' + JSON.stringify(batches));

    const serverErrors = responses.filter(item => item.status >= 500);
    record('A5 并发收藏切换不出现 500', serverErrors.length === 0,
      '请求数=' + responses.length + ' 5xx=' + serverErrors.length +
      ' 状态分布=' + JSON.stringify(responses.reduce((acc, item) => {
        acc[item.status] = (acc[item.status] || 0) + 1; return acc;
      }, {})));

    const notOk = responses.filter(item => {
      if (item.status !== 200) return true;
      try { return JSON.parse(item.text).ok !== true; } catch { return true; }
    });
    record('A5 每个并发响应都是 ok 的 JSON', notOk.length === 0,
      '异常数=' + notOk.length + (notOk.length ? ' 首个：' + notOk[0].status + ' ' + notOk[0].text.slice(0, 120) : ''));

    const rows = parseInt(querySql(
      "SELECT COUNT(*) FROM ExperimentBookmarks WHERE ExperimentId = " + experimentId +
      " AND UserId = (SELECT Id FROM Users WHERE Account = N'student1')"), 10);
    record('A5 并发后收藏表里同一实验只有 0 或 1 行', rows === 0 || rows === 1, '行数=' + rows);

    // 并发结束后再顺序点一次，正常的增删行为不能被这次修复改坏。
    const before = rows === 1;
    const single = await burst(sessions[0], '/Bookmark/Toggle', { experimentId }, 1);
    const one = single && single.all && single.all[0];
    let payload = null;
    try { payload = JSON.parse(one.text); } catch { payload = null; }
    record('A5 顺序切换仍然按相反状态生效',
      one && one.status === 200 && payload && payload.ok === true && payload.bookmarked === !before,
      '切换前=' + before + ' 返回=' + JSON.stringify(payload));
  } finally {
    for (const session of sessions) await session.close();
  }
}

async function verifyDatasetDuplicate() {
  const sessions = [await launch({ executable, origin }), await launch({ executable, origin })];
  try {
    for (const session of sessions) {
      await login(session, 'admin', 'Admin1234');
      await session.go('/AdminDataset/Create');
    }

    const values = {
      Name: tempDatasetName,
      Version: 'A6-' + Date.now().toString().slice(-6),
      FilePath: 'Data/Labs/linear-fit-pharmacopoeia-2020.json',
      Category: 'Teaching',
      Status: 'Draft'
    };

    const batches = await Promise.all(
      sessions.map(session => burst(session, '/AdminDataset/Create', values, perSession)));
    const responses = batches.flatMap(item => (item && item.all) || []);
    if (responses.length === 0) throw new Error('并发请求没有发出去：' + JSON.stringify(batches));

    const serverErrors = responses.filter(item => item.status >= 500);
    record('A6 并发登记同名同版本不出现 500', serverErrors.length === 0,
      '请求数=' + responses.length + ' 5xx=' + serverErrors.length +
      ' 状态分布=' + JSON.stringify(responses.reduce((acc, item) => {
        acc[item.status] = (acc[item.status] || 0) + 1; return acc;
      }, {})));

    const created = responses.filter(item => /\/AdminDataset$/.test(item.url || ''));
    const rejected = responses.filter(item =>
      item.status === 200 && /\/AdminDataset\/Create$/.test(item.url || ''));
    record('A6 只有一个请求登记成功', created.length === 1,
      '成功=' + created.length + ' 回到表单=' + rejected.length);

    const withHint = rejected.filter(item => item.plain.includes('同名同版本的数据集已经存在'));
    record('A6 其余请求都拿到中文提示',
      rejected.length === responses.length - 1 && withHint.length === rejected.length,
      '带提示=' + withHint.length + '/' + rejected.length);

    const rows = parseInt(querySql("SELECT COUNT(*) FROM Datasets WHERE Name = N'" + tempDatasetName + "'"), 10);
    record('A6 库里只落了一条同名数据集', rows === 1, '行数=' + rows);
  } finally {
    for (const session of sessions) await session.close();
  }
}

function cleanup() {
  runSql([
    "DELETE FROM Datasets WHERE Name = N'" + tempDatasetName + "'",
    // 把本次触达的收藏恢复成测试前的状态：原来有就补回去，原来没有才删。
    bookmarkExistedBefore
      ? "IF NOT EXISTS (SELECT 1 FROM ExperimentBookmarks WHERE ExperimentId = " + touchedExperimentId +
        " AND UserId = (SELECT Id FROM Users WHERE Account = N'student1'))" +
        " INSERT INTO ExperimentBookmarks (ExperimentId, UserId, CreatedAt) VALUES (" + touchedExperimentId +
        ", (SELECT Id FROM Users WHERE Account = N'student1'), SYSUTCDATETIME())"
      : "DELETE FROM ExperimentBookmarks WHERE ExperimentId = " + touchedExperimentId +
        " AND UserId = (SELECT Id FROM Users WHERE Account = N'student1')",
    "DELETE FROM AuditLogEntries WHERE CreatedAt >= '" + runStartedAt + "'"
  ].join('; '));
}

async function main() {
  try {
    await verifyBookmarkToggle();
    await verifyDatasetDuplicate();
  } finally {
    try {
      cleanup();
    } catch (error) {
      console.log('WARN 清理测试数据失败：' + error.message);
    }
  }

  const failed = results.filter(item => !item.pass);
  console.log('\n合计 ' + results.length + ' 项，失败 ' + failed.length + ' 项。');
  process.exitCode = failed.length === 0 ? 0 : 1;
}

main().catch(error => {
  console.error(error);
  process.exitCode = 1;
});
