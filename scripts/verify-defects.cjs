// 缺陷回归：绕开前端校验，直接向服务端发 POST，验证修完之后的行为。
// 用法：node scripts/verify-defects.cjs [origin] [edge 路径]
// 依赖实例已启动（dotnet run），账号 student / Student1234。
const { launch, login } = require('./lib/cdp.cjs');

const origin = process.argv[2] || 'http://localhost:5025';
const executable = process.argv[3] || 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';

const results = [];

function record(name, pass, detail) {
  results.push({ name, pass, detail });
  console.log((pass ? 'PASS ' : 'FAIL ') + name + (detail ? '  -> ' + detail : ''));
}

// 在页面上下文里发同源 POST，自动带上当前会话的防伪令牌。
// 返回状态码、最终地址，以及服务端回填的字段级错误（按 data-valmsg-for 精确取）。
function post(page, url, fields) {
  return page.js(`(async () => {
    const tokenEl = document.querySelector('input[name="__RequestVerificationToken"]');
    if (!tokenEl) return { error: '页面里没有防伪令牌' };
    const body = new URLSearchParams(Object.assign(
      { __RequestVerificationToken: tokenEl.value },
      ${JSON.stringify(fields)}));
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
    return {
      status: response.status,
      url: response.url,
      body: fieldErrors('Body'),
      category: fieldErrors('Category'),
      summary: [...doc.querySelectorAll('.account-validation')].map(el => el.textContent.trim()).filter(Boolean)
    };
  })()`);
}

const stayedOnForm = result => result.status === 200 && /\/Feedback\/Submit$/.test(result.url || '');

async function main() {
  const page = await launch({ executable, origin });
  try {
    await login(page, 'student', 'Student1234');
    await page.go('/Feedback');

    // ---- A3 反馈缺字段 ----
    const missing = await post(page, '/Feedback/Submit', { Category: '功能建议' });
    record('A3 完全不带 Body 字段不 500', stayedOnForm(missing),
      'status=' + missing.status + ' url=' + missing.url);

    const empty = await post(page, '/Feedback/Submit', { Category: '功能建议', Body: '' });
    record('A3 空 Body 不 500', stayedOnForm(empty),
      'status=' + empty.status + ' url=' + empty.url);
    record('A3 空 Body 只给一条提示', empty.body.length === 1 && empty.body[0].includes('请先写点内容再提交'),
      'Body 提示：' + JSON.stringify(empty.body));

    const blank = await post(page, '/Feedback/Submit', { Category: '功能建议', Body: '   ' });
    record('A3 纯空白 Body 不 500', stayedOnForm(blank),
      'status=' + blank.status + ' url=' + blank.url);
    record('A3 纯空白 Body 只给一条提示', blank.body.length === 1 && blank.body[0].includes('请先写点内容再提交'),
      'Body 提示：' + JSON.stringify(blank.body));

    const short = await post(page, '/Feedback/Submit', { Category: '功能建议', Body: 'abc' });
    record('A3 过短 Body 只给一条提示', short.body.length === 1 && short.body[0].includes('写 5 到 2000 字'),
      'Body 提示：' + JSON.stringify(short.body));

    const padded = await post(page, '/Feedback/Submit', { Category: '功能建议', Body: '  ab  ' });
    record('A3 前后空格补足 5 字后按去空格长度提示', padded.body.length === 1 && padded.body[0].includes('至少写 5 个字'),
      'Body 提示：' + JSON.stringify(padded.body));

    const badCategory = await post(page, '/Feedback/Submit', { Category: '不存在的分类', Body: '这段反馈内容足够长，可以通过校验。' });
    record('A3 非法分类被拦下', stayedOnForm(badCategory) && badCategory.category.length === 1,
      'Category 提示：' + JSON.stringify(badCategory.category));

    const valid = await post(page, '/Feedback/Submit', {
      Category: '使用问题',
      Body: '回归脚本提交：验证正常反馈仍然可以保存。'
    });
    record('A3 合法反馈仍能保存', valid.status === 200 && /\/Feedback\/Thanks$/.test(valid.url || ''),
      'status=' + valid.status + ' url=' + valid.url);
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
