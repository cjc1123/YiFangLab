// 抓一组页面的可见文本并归一化，用于改动前后的逐字对比。
// 用法：node scripts/snapshot-pages.cjs <输出 json> [origin] [edge]
// 依赖实例已启动；MyRank 需要登录，统一用 student / Student1234。
const fs = require('node:fs');
const { launch, login } = require('./lib/cdp.cjs');

const outFile = process.argv[2];
const origin = process.argv[3] || 'http://localhost:5025';
const executable = process.argv[4] || 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';

if (!outFile) {
  console.error('请给出输出文件路径。');
  process.exit(1);
}

const pages = [
  '/Leaderboard',
  '/Leaderboard/ByExperiment?type=LinearFit',
  '/Leaderboard/ByExperiment?type=TrainTestSplit',
  '/Leaderboard/ByExperiment?type=DecisionTreeSingleFeature',
  '/Leaderboard/ByExperiment?type=DecisionTreeTwoFeatures',
  '/Leaderboard/MyRank',
  '/Insights',
  '/Insights?days=7',
  '/Insights?days=90',
  '/Insights/Experiments',
  '/Insights/Experiments?sort=records&dir=desc',
  '/Insights/Experiments?sort=average&dir=asc',
  '/Insights/Experiments?sort=participants&dir=desc',
  '/Insights/Datasets',
  '/Insights/Datasets?sort=samples&dir=desc'
];

async function main() {
  const page = await launch({ executable, origin });
  const result = {};
  try {
    await login(page, 'student', 'Student1234');
    for (const path of pages) {
      await page.go(path);
      result[path] = await page.js('(() => {' +
        ' const body = document.body;' +
        ' return body ? body.innerText.replace(/\\s+/g, " ").trim() : "";' +
        '})()');
    }
  } finally {
    await page.close();
  }

  fs.writeFileSync(outFile, JSON.stringify(result, null, 2), 'utf8');
  console.log('已写入 ' + outFile + '（' + Object.keys(result).length + ' 个页面）');
}

main().catch(error => {
  console.error(error);
  process.exitCode = 1;
});
