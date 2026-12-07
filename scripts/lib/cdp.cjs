// 最小 CDP 客户端：启动无头 Edge、提供导航/求值/截图/视口切换。
// 仅依赖 Node 内置模块与全局 fetch/WebSocket，不需要安装任何包。
const fs = require('node:fs/promises');
const path = require('node:path');
const os = require('node:os');
const { spawn } = require('node:child_process');

const wait = ms => new Promise(resolve => setTimeout(resolve, ms));

// 同一个进程里可能同时开多个浏览器会话，profile 目录必须互不相同。
let launchCount = 0;

async function launch(options = {}) {
  const executable = options.executable;
  const profile = path.join(os.tmpdir(), 'yifang-cdp-' + process.pid + '-' + (++launchCount));
  const browser = spawn(executable, [
    '--headless=new', '--disable-gpu', '--no-first-run', '--disable-extensions',
    '--remote-debugging-port=0', '--user-data-dir=' + profile, 'about:blank'
  ], { stdio: 'ignore', windowsHide: true });

  let socket;
  let pending = new Map();
  let serial = 0;
  let loaded = null;
  const consoleErrors = [];
  const badResponses = [];

  try {
    let port = null;
    for (let attempt = 0; attempt < 200 && !port; attempt++) {
      try {
        port = (await fs.readFile(path.join(profile, 'DevToolsActivePort'), 'utf8')).split('\n')[0].trim();
      } catch {
        await wait(100);
      }
    }
    if (!port) throw new Error('无法读取 DevTools 端口，Edge 可能未启动');

    const tabs = await (await fetch('http://127.0.0.1:' + port + '/json/list')).json();
    const page = tabs.find(tab => tab.type === 'page');
    socket = new WebSocket(page.webSocketDebuggerUrl);
    await new Promise((resolve, reject) => {
      socket.addEventListener('open', resolve, { once: true });
      socket.addEventListener('error', reject, { once: true });
    });

    socket.onmessage = event => {
      const message = JSON.parse(event.data);
      if (message.id && pending.has(message.id)) {
        const request = pending.get(message.id);
        pending.delete(message.id);
        message.error ? request.reject(new Error(message.error.message)) : request.resolve(message.result);
        return;
      }
      if (message.method === 'Page.loadEventFired' && loaded) {
        loaded();
        loaded = null;
        return;
      }
      if (message.method === 'Runtime.exceptionThrown') {
        consoleErrors.push(message.params.exceptionDetails?.exception?.description || message.params.exceptionDetails?.text);
        return;
      }
      if (message.method === 'Runtime.consoleAPICalled' && message.params.type === 'error') {
        consoleErrors.push((message.params.args || []).map(arg => arg.value ?? arg.description ?? '').join(' '));
        return;
      }
      if (message.method === 'Network.responseReceived') {
        const response = message.params.response;
        if (response.url.startsWith(options.origin) && response.status >= 400) {
          badResponses.push(response.status + ' ' + response.url);
        }
      }
    };

    const send = (method, params = {}) => new Promise((resolve, reject) => {
      const id = ++serial;
      pending.set(id, { resolve, reject });
      socket.send(JSON.stringify({ id, method, params }));
    });

    await send('Page.enable');
    await send('Runtime.enable');
    await send('Network.enable');

    return {
      send,
      consoleErrors,
      badResponses,
      async viewport(width, height) {
        await send('Emulation.setDeviceMetricsOverride', {
          width, height, deviceScaleFactor: 1, mobile: width < 500
        });
      },
      async go(pathname) {
        const done = new Promise(resolve => { loaded = resolve; });
        await send('Page.navigate', { url: options.origin + pathname });
        await Promise.race([done, wait(10000)]);
        await wait(500);
      },
      async js(expression) {
        const result = await send('Runtime.evaluate', {
          expression, returnByValue: true, awaitPromise: true
        });
        return result.result && result.result.value;
      },
      async shot(filePath) {
        const { data } = await send('Page.captureScreenshot', { format: 'png', captureBeyondViewport: true });
        await fs.mkdir(path.dirname(filePath), { recursive: true });
        await fs.writeFile(filePath, Buffer.from(data, 'base64'));
      },
      async close() {
        try { socket && socket.close(); } catch { /* 忽略关闭异常 */ }
        browser.kill();
      }
    };
  } catch (error) {
    browser.kill();
    throw error;
  }
}

// 登录并等待跳转完成；页面结构变化时在这里集中报错。
async function login(page, account, password) {
  await page.go('/Auth/Login');
  const done = await page.js(
    `(() => {
      const set = (id, value) => {
        const input = document.getElementById(id);
        if (!input) return false;
        input.focus();
        input.value = value;
        input.dispatchEvent(new Event('input', { bubbles: true }));
        input.dispatchEvent(new Event('change', { bubbles: true }));
        return true;
      };
      if (!set('Account', ${JSON.stringify(account)})) return false;
      if (!set('Password', ${JSON.stringify(password)})) return false;
      document.querySelector('.account-auth form').requestSubmit();
      return true;
    })()`
  );
  if (!done) throw new Error('登录表单结构变了：找不到账号或密码输入框');
  await wait(2500);

  // 提交后仍停在登录页说明凭据被拒；不拦住的话，后续页面会静默拍成登录页。
  const stillOnLogin = await page.js(
    `location.pathname.toLowerCase().startsWith('/auth/login')`
  );
  if (stillOnLogin) {
    const message = await page.js(
      `(document.querySelector('.account-validation')?.innerText || '').trim()`
    );
    throw new Error('登录失败：' + (message || '仍停留在登录页'));
  }
}

module.exports = { launch, login, wait };
