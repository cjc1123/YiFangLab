// 资产加载门禁：确认 jQuery 只在带表单校验的页面按需加载，且客户端校验真的生效。
// 用法：node scripts/verify-assets.cjs [origin] [edge]
const { launch, login } = require('./lib/cdp.cjs');

const origin = process.argv[2] || 'http://localhost:5025';
const executable = process.argv[3] || 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';

const results = [];

function check(name, pass, detail) {
  results.push({ name, pass });
  console.log((pass ? 'PASS ' : 'FAIL ') + name + (detail ? '  -> ' + detail : ''));
}

// 这次导航里是否请求过名字里带某个片段的资源。
const loaded = pattern =>
  `performance.getEntriesByType('resource').some(entry => entry.name.includes(${JSON.stringify(pattern)}))`;

async function main() {
  const page = await launch({ executable, origin });
  try {
    // 1. 不带表单校验的页面不应再下载 jQuery。
    for (const pathname of ['/', '/Dataset', '/Lab']) {
      await page.go(pathname);
      const requested = await page.js(loaded('jquery'));
      const global = await page.js(`typeof window.jQuery !== 'undefined'`);
      check(pathname + ' 不下载 jQuery', !requested && !global,
        'resource=' + requested + ' global=' + global);
    }

    // 2. 表单页应当有 jQuery 与校验器，且校验真的生效。
    await page.go('/Auth/Login');
    const loginState = await page.js(`(() => {
      const form = document.querySelector('.account-auth form');
      const jq = window.jQuery;
      return {
        jq: typeof jq === 'function',
        validate: typeof (jq && jq.fn && jq.fn.validate) === 'function',
        unobtrusive: typeof (jq && jq.validator && jq.validator.unobtrusive) === 'object',
        dataVal: !!document.querySelector('.account-auth form [data-val]'),
        invalidWhenEmpty: form && typeof jq === 'function' ? jq(form).valid() : null
      };
    })()`);
    check('登录页加载了 jQuery', loginState.jq === true);
    check('登录页加载了 jquery.validate', loginState.validate === true);
    check('登录页加载了 unobtrusive 适配器', loginState.unobtrusive === true);
    check('登录页输入框带 data-val 规则', loginState.dataVal === true);
    check('空表单被客户端校验拦下', loginState.invalidWhenEmpty === false,
      'valid()=' + loginState.invalidWhenEmpty);

    const validWhenFilled = await page.js(`(() => {
      const set = (id, value) => {
        const input = document.getElementById(id);
        input.value = value;
        input.dispatchEvent(new Event('input', { bubbles: true }));
        input.dispatchEvent(new Event('change', { bubbles: true }));
      };
      set('Account', 'student');
      set('Password', 'Student1234');
      return window.jQuery(document.querySelector('.account-auth form')).valid();
    })()`);
    check('填好后客户端校验通过', validWhenFilled === true, 'valid()=' + validWhenFilled);

    // 3. 登录后的表单页同样按需加载。
    await login(page, 'student', 'Student1234');
    for (const pathname of ['/Note/Create', '/Profile/Index']) {
      await page.go(pathname);
      const state = await page.js(`(() => {
        const jq = window.jQuery;
        return {
          jq: typeof jq === 'function',
          validate: typeof (jq && jq.fn && jq.fn.validate) === 'function'
        };
      })()`);
      check(pathname + ' 按需加载了 jQuery 与校验器', state.jq === true && state.validate === true,
        JSON.stringify(state));
    }

    // 4. 色板唯一根定义：tokens.css 必须在每个页面加载，七个变量都要解析成预期色值。
    const palette = {
      '--ui-ink': '#18312c',
      '--ui-muted': '#51645d',
      '--ui-border': '#dce7e1',
      '--ui-green': '#126046',
      '--ui-green-dark': '#0c4935',
      '--ui-soft': '#edf7f3',
      '--ui-danger': '#a12d2d'
    };
    const expected = JSON.stringify(palette);
    async function checkPalette(pathname) {
      await page.go(pathname);
      const state = await page.js(`(() => {
        const style = getComputedStyle(document.documentElement);
        const names = Object.keys(${expected});
        return {
          tokens: performance.getEntriesByType('resource').some(entry => entry.name.includes('tokens.css')),
          values: Object.fromEntries(names.map(name => [name, style.getPropertyValue(name).trim().toLowerCase()]))
        };
      })()`);
      const wrong = Object.entries(palette).filter(([name, value]) => state.values[name] !== value);
      check(pathname + ' 色板解析正确', state.tokens === true && wrong.length === 0,
        'tokens.css=' + state.tokens + (wrong.length ? ' 不符：' + JSON.stringify(wrong) : ''));
    }
    for (const pathname of ['/', '/Dataset', '/Lab', '/Auth/Login', '/Profile/Index']) {
      await checkPalette(pathname);
    }
    // 已登录时 /Auth/Login 会直接跳走，先清掉会话才能换账号登录。
    await page.send('Network.clearBrowserCookies');
    await login(page, 'admin', 'Admin1234');
    await checkPalette('/AdminDashboard');

    // 5. 全程不应有 4xx/5xx 或脚本报错。
    check('没有 4xx/5xx 响应', page.badResponses.length === 0, page.badResponses.join(' | '));
    check('没有脚本报错', page.consoleErrors.length === 0, page.consoleErrors.join(' | '));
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
