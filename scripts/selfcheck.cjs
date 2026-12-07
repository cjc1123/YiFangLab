// 一键自检：构建 → 起实例（已在跑就复用）→ 缺陷回归 + 并发回归 + 资产门禁 + 视觉门禁 → 汇总。
// 用法：node scripts/selfcheck.cjs [origin]
// 环境变量：
//   SKIP_BUILD=1   跳过构建（实例已在运行时也会自动跳过）
//   SQLCMD         sqlcmd 可执行文件路径（缺省用常见安装路径，找不到就用 PATH 里的 sqlcmd）
// 脚本自己拉起的实例会在结束时关掉；本来就在跑的实例不会被动。
const path = require('node:path');
const fs = require('node:fs');
const { spawn, execFileSync } = require('node:child_process');

const root = path.join(__dirname, '..');
const origin = process.argv[2] || 'http://localhost:5025';
const edge = process.env.EDGE || 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';

const sqlcmdCandidates = [
  'C:\\Program Files\\Microsoft SQL Server\\Client SDK\\ODBC\\180\\Tools\\Binn\\SQLCMD.EXE',
  'C:\\Program Files\\Microsoft SQL Server\\Client SDK\\ODBC\\170\\Tools\\Binn\\SQLCMD.EXE'
];
const sqlcmd = process.env.SQLCMD || sqlcmdCandidates.find(item => fs.existsSync(item)) || 'sqlcmd';

const steps = [];

function log(message) {
  console.log(message);
}

async function isUp() {
  try {
    const response = await fetch(origin + '/', { signal: AbortSignal.timeout(3000) });
    return response.ok;
  } catch {
    return false;
  }
}

async function waitUntilUp(attempts) {
  for (let index = 0; index < attempts; index++) {
    if (await isUp()) return true;
    await new Promise(resolve => setTimeout(resolve, 2000));
  }
  return false;
}

// dotnet run 会再拉起一个子进程，Windows 上必须连进程树一起关，否则会留下孤儿实例占着端口。
function stopSpawned(child) {
  if (!child || child.killed) return;
  try {
    if (process.platform === 'win32') {
      execFileSync('taskkill', ['/PID', String(child.pid), '/T', '/F'], { stdio: 'ignore' });
    } else {
      child.kill();
    }
  } catch {
    child.kill();
  }
}

function runStep(name, command, args, env) {
  log('\n=== ' + name + ' ===');
  try {
    execFileSync(command, args, { cwd: root, stdio: 'inherit', env: Object.assign({}, process.env, env || {}) });
    steps.push({ name, pass: true });
  } catch (error) {
    steps.push({ name, pass: false, detail: error.message });
  }
}

async function main() {
  log('仓库：' + root);
  try {
    log('HEAD：' + execFileSync('git', ['log', '--oneline', '-1'], { cwd: root, encoding: 'utf8' }).trim());
    const dirty = execFileSync('git', ['status', '--porcelain'], { cwd: root, encoding: 'utf8' }).trim();
    log(dirty ? '工作区有未提交改动：\n' + dirty : '工作区干净。');
  } catch (error) {
    log('读取 git 状态失败：' + error.message);
  }

  let spawned = null;
  const alreadyUp = await isUp();

  if (alreadyUp) {
    log('检测到实例已在运行，直接复用（跳过构建）。');
  } else {
    if (process.env.SKIP_BUILD === '1') {
      log('按 SKIP_BUILD=1 跳过构建。');
    } else {
      runStep('构建', 'dotnet', ['build', '--no-incremental', '-v', 'q', '--nologo']);
      if (!steps[steps.length - 1].pass) {
        summarize();
        return;
      }
    }

    log('\n启动实例…');
    spawned = spawn('dotnet', ['run', '--project', 'YiFangLab.csproj', '--no-build'], { cwd: root, stdio: 'ignore' });
    if (!(await waitUntilUp(45))) {
      log('实例在 90 秒内没有就绪。');
      stopSpawned(spawned);
      steps.push({ name: '启动实例', pass: false });
      summarize();
      return;
    }
    steps.push({ name: '启动实例', pass: true });
  }

  const env = { SQLCMD: sqlcmd };
  runStep('缺陷回归', process.execPath, ['scripts/verify-defects.cjs', origin, edge], env);
  runStep('并发回归', process.execPath, ['scripts/verify-concurrency.cjs', origin, edge], env);
  runStep('资产门禁', process.execPath, ['scripts/verify-assets.cjs', origin, edge], env);
  runStep('视觉门禁', process.execPath,
    ['scripts/visual-check.cjs', origin, edge, '--report', 'docs/renovation/visual-check-report.json'], env);

  if (spawned) {
    stopSpawned(spawned);
    log('\n已关闭本次拉起的实例。');
  }

  summarize();
}

function summarize() {
  log('\n=== 自检汇总 ===');
  for (const step of steps) {
    log((step.pass ? 'PASS ' : 'FAIL ') + step.name + (step.detail ? '  -> ' + step.detail : ''));
  }
  const failed = steps.filter(step => !step.pass);
  log('\n共 ' + steps.length + ' 步，失败 ' + failed.length + ' 步。');
  process.exitCode = failed.length === 0 ? 0 : 1;
}

main().catch(error => {
  console.error(error);
  process.exitCode = 1;
});
