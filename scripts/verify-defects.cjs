// 缺陷回归：绕开前端校验，直接向服务端发 POST / GET，验证修完之后的行为。
// 用法：node scripts/verify-defects.cjs [origin] [edge 路径]
// 环境变量：BAD_DATASET_ID —— 库里预置的越界路径数据集编号，用于验证读取侧守卫。
// 依赖实例已启动（dotnet run），账号 student / Student1234 与 admin / Admin1234。
const { launch, login } = require('./lib/cdp.cjs');

const origin = process.argv[2] || 'http://localhost:5025';
const executable = process.argv[3] || 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';
const badDatasetId = process.env.BAD_DATASET_ID || '';

const results = [];

function record(name, pass, detail) {
  results.push({ name, pass, detail });
  console.log((pass ? 'PASS ' : 'FAIL ') + name + (detail ? '  -> ' + detail : ''));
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
    return {
      status: response.status,
      url: response.url,
      type: response.headers.get('content-type') || '',
      length: text.length,
      head: text.slice(0, 120)
    };
  })()`);
}

const stayedOnForm = (result, formPath) => result.status === 200 && (result.url || '').endsWith(formPath);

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
  if (badDatasetId) {
    const json = await get(page, '/DatasetDownload/Json/' + badDatasetId);
    record('A4 越界路径的 JSON 下载返回 404', json.status === 404 && json.length === 0,
      'status=' + json.status + ' length=' + json.length);

    const csv = await get(page, '/DatasetDownload/Csv/' + badDatasetId);
    record('A4 越界路径的 CSV 下载返回 404', csv.status === 404 && csv.length === 0,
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

async function main() {
  const page = await launch({ executable, origin });
  try {
    await login(page, 'student', 'Student1234');
    await verifyFeedback(page);

    await page.send('Network.clearBrowserCookies');
    await login(page, 'admin', 'Admin1234');
    await verifyDatasetPath(page);
  } finally {
    await page.close();
  }

  const failed = results.filter(item => !item.pass);
  console.log('\n合计 ' + results.length + ' 项，失败 ' + failed.length + ' 项。');
  process.exitCode = failed.length === 0 ? 0 : 1;
}

main().catch(error => {
  console.error(error);
  process.exitCode = 1;
});
