// 视觉基线采集：把 1440 / 768 / 390 三档的页面截图与关键布局尺寸写入 docs/renovation/baseline/。
// 用法：node scripts/capture-baseline.cjs [origin] [edgePath]
// 依赖：无头 Edge（本机默认路径可用）。需要 .NET 10 SDK 与本地 SQL Server。
const path = require('node:path');
const fs = require('node:fs/promises');
const { launch, login } = require('./lib/cdp.cjs');

const origin = process.argv[2] || 'http://localhost:5025';
const executable = process.argv[3] || 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';
const outputDir = path.join(__dirname, '..', 'docs', 'renovation', 'baseline');

const anonymousPages = [
  ['home', '/'],
  ['dataset', '/Dataset'],
  ['dataset-detail', '/Dataset/Details/1'],
  ['lab', '/Lab'],
  ['linearfit', '/LinearFit'],
  ['traintest', '/TrainTest'],
  ['decisiontree', '/DecisionTree'],
  ['treedepth', '/TreeDepth'],
  ['discussion', '/Discussion'],
  ['discussion-recent', '/Discussion/Recent'],
  ['glossary', '/Glossary'],
  ['search', '/Search?q=%E5%89%82%E9%87%8F'],
  ['quiz', '/Quiz'],
  ['help', '/Help'],
  ['leaderboard', '/Leaderboard'],
  ['notice', '/Notice'],
  ['login', '/Auth/Login'],
  ['register', '/Auth/Register']
];

const studentPages = [
  ['student-personalspace', '/PersonalSpace'],
  ['student-discussion-exp', '/Discussion/Experiment/1'],
  ['student-note', '/Note'],
  ['student-record', '/Record'],
  ['student-studylog', '/StudyLog'],
  ['student-insights', '/Insights'],
  ['student-myrank', '/Leaderboard/MyRank']
];

const adminPages = [
  ['admin-dashboard', '/AdminDashboard'],
  ['admin-user', '/AdminUser'],
  ['admin-auditlog', '/AuditLog'],
  ['admin-dataset', '/AdminDataset']
];

// 1440 档拍全量；768 与 390 档拍关键页面，控制仓库体积同时保住断点最常见的位置。
const keyPages = [
  ['home', '/'],
  ['lab', '/Lab'],
  ['linearfit', '/LinearFit'],
  ['traintest', '/TrainTest'],
  ['decisiontree', '/DecisionTree'],
  ['treedepth', '/TreeDepth'],
  ['discussion', '/Discussion'],
  ['dataset', '/Dataset'],
  ['glossary', '/Glossary']
];

const widths = [
  [1440, 1000],
  [768, 1024],
  [390, 844]
];

// 需要量尺寸的关键容器；这些数字是"拼凑感"的客观依据，不能靠目测。
const measurements = {
  '/Lab': '.lab-entry, .lab-entry-copy, .lab-entry-art, .lab-toolbar',
  '/Dataset': '.dataset-page, .dataset-grid, .dataset-legend',
  '/DecisionTree': '.dt-workspace, .dt-controls, .dt-figure',
  '/PersonalSpace': '.account-stats, .account-stat',
  '/Glossary': '.community-grid, .community-card'
};

async function measure(page, selector) {
  return page.js(
    `(() => {
      const viewport = document.documentElement.clientWidth;
      const elements = [...document.querySelectorAll(${JSON.stringify(selector)})];
      return {
        viewport,
        items: elements.map(element => {
          const rect = element.getBoundingClientRect();
          return {
            cls: element.className.toString().slice(0, 60),
            x: Math.round(rect.x),
            w: Math.round(rect.width),
            h: Math.round(rect.height),
            pct: +(rect.width / viewport * 100).toFixed(1)
          };
        })
      };
    })()`
  );
}

async function main() {
  await fs.mkdir(outputDir, { recursive: true });
  const page = await launch({ origin, executable });
  const report = { origin, capturedAt: new Date().toISOString(), shots: [], measurements: {} };
  try {
    for (const [width, height] of widths) {
      await page.viewport(width, height);
      const suffix = width === 1440 ? '' : '-' + width;
      const pages = width === 1440 ? anonymousPages : keyPages;
      for (const [name, pathname] of pages) {
        await page.go(pathname);
        const file = path.join(outputDir, 'base-' + name + suffix + '.png');
        await page.shot(file);
        report.shots.push(path.relative(path.join(__dirname, '..'), file));
        console.log('shot ' + path.basename(file));
      }
    }

    await page.viewport(1440, 1000);
    await login(page, 'student', 'Student1234');
    for (const [name, pathname] of studentPages) {
      await page.go(pathname);
      const file = path.join(outputDir, 'base-' + name + '-1440.png');
      await page.shot(file);
      report.shots.push(path.relative(path.join(__dirname, '..'), file));
      console.log('shot ' + path.basename(file));
    }

    await page.send('Network.clearBrowserCookies');
    await login(page, 'admin', 'Admin1234');
    for (const [name, pathname] of adminPages) {
      await page.go(pathname);
      const file = path.join(outputDir, 'base-' + name + '-1440.png');
      await page.shot(file);
      report.shots.push(path.relative(path.join(__dirname, '..'), file));
      console.log('shot ' + path.basename(file));
    }

    for (const [pathname, selector] of Object.entries(measurements)) {
      await page.go(pathname);
      report.measurements[pathname] = await measure(page, selector);
    }
  } finally {
    await page.close();
  }

  await fs.writeFile(
    path.join(outputDir, 'baseline.json'),
    JSON.stringify(report, null, 2),
    'utf8'
  );
  console.log('DONE ' + report.shots.length + ' 张');
}

main().catch(error => {
  console.error('FAIL ' + error.message);
  process.exit(1);
});
