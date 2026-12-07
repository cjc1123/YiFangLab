// 视觉与响应式门禁：逐页逐档检查横向滚动、脚本异常、同源 4xx/5xx 与关键元素。
// 用法：node scripts/visual-check.cjs [origin] [edgePath] [--report <file.json>]
// 退出码 0 表示零违规；非 0 表示有违规，输出会逐条列出。
const path = require('node:path');
const fs = require('node:fs/promises');
const { launch, login } = require('./lib/cdp.cjs');

const origin = process.argv[2] || 'http://localhost:5025';
const executable = process.argv[3] || 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';
const reportIndex = process.argv.indexOf('--report');
const reportPath = reportIndex > -1 ? process.argv[reportIndex + 1] : null;

const widths = [1440, 768, 390];

// selector 只用来确认"该页的核心东西还在"，防止空页被当成通过。
const anonymousPages = [
  ['/', 'h1'],
  ['/Home/Stats', 'h1'],
  ['/Home/About', 'h1'],
  ['/Dataset', '.dataset-catalog'],
  ['/Dataset/Details/1', 'svg'],
  ['/Dataset/Sources/1', 'h1'],
  ['/DatasetDownload', 'h1'],
  ['/Lab', '.lab-grid'],
  ['/Lab/Guide', 'h1'],
  ['/LinearFit', 'h1'],
  ['/TrainTest', 'h1'],
  ['/DecisionTree', '[data-dt-threshold]'],
  ['/TreeDepth', 'h1'],
  ['/Discussion', 'h1'],
  ['/Discussion/Experiment/1', '.community-callout, .community-composer'],
  ['/Discussion/Recent', 'h1'],
  ['/Note', 'h1'],
  ['/Note/Details/1', 'h1'],
  ['/Quiz', 'form'],
  ['/Leaderboard', 'h1'],
  ['/Leaderboard/ByExperiment?type=LinearFit', 'h1'],
  ['/Insights', 'h1'],
  ['/Insights/Experiments', 'h1'],
  ['/Insights/Datasets', 'h1'],
  ['/Search?q=%E5%89%82%E9%87%8F', 'h1'],
  ['/Glossary', '.community-grid'],
  ['/Glossary/Details/mse', 'h1'],
  ['/Help', 'h1'],
  ['/Help/Topic/start', 'h1'],
  ['/Notice', 'h1'],
  ['/Notice/Details/1', 'h1'],
  ['/Auth/Login', 'form'],
  ['/Auth/Register', 'form']
];

const studentPages = [
  ['/PersonalSpace', 'h1'],
  ['/PersonalSpace/Records', 'h1'],
  ['/PersonalSpace/Notes', 'h1'],
  ['/PersonalSpace/Bookmarks', 'h1'],
  ['/Notes', 'h1'],
  ['/Bookmarks', 'h1'],
  ['/Bookmark', 'h1'],
  ['/Comment/Mine', 'h1'],
  ['/Record', 'h1'],
  ['/Export', 'h1'],
  ['/Feedback', 'form'],
  ['/StudyLog', 'h1'],
  ['/StudyLog/Streak', 'h1'],
  ['/StudyLog/Timeline', 'h1'],
  ['/Quiz/History', 'h1'],
  ['/Leaderboard/MyRank', 'h1'],
  ['/Lab/Progress', 'h1'],
  ['/LinearFit/History', 'h1'],
  ['/TrainTest/History', 'h1'],
  ['/DecisionTree/History', 'h1'],
  ['/TreeDepth/History', 'h1']
];

const adminPages = [
  ['/AdminDashboard', 'h1'],
  ['/AdminDashboard/Health', 'h1'],
  ['/AdminDashboard/Recent', 'h1'],
  ['/AdminUser', 'h1'],
  ['/AdminUser/Details/2', 'h1'],
  ['/AdminExperiment', 'h1'],
  ['/AdminExperiment/Edit/4', 'form'],
  ['/AdminDataset', 'h1'],
  ['/AdminDataset/Batches', 'h1'],
  ['/AdminDataset/Create', 'form'],
  ['/AuditLog', 'h1'],
  ['/AuditLog/Details/1', 'h1']
];

async function inspect(page, pathname, selector, width) {
  const before = page.consoleErrors.length;
  const badBefore = page.badResponses.length;
  await page.go(pathname);

  const probe = await page.js(
    `(() => {
      const root = document.documentElement;
      const target = ${JSON.stringify(selector)};
      return {
        scrollWidth: root.scrollWidth,
        clientWidth: root.clientWidth,
        hasTarget: !!document.querySelector(target),
        isErrorPage: document.body.innerText.includes('An unhandled exception')
      };
    })()`
  );

  const violations = [];
  if (probe.scrollWidth > probe.clientWidth + 1) {
    violations.push(`横向滚动：scrollWidth ${probe.scrollWidth} > clientWidth ${probe.clientWidth}`);
  }
  if (!probe.hasTarget) {
    violations.push('关键元素缺失：' + selector);
  }
  if (probe.isErrorPage) {
    violations.push('落到 ASP.NET 英文异常页');
  }
  const scriptErrors = page.consoleErrors.slice(before);
  if (scriptErrors.length) {
    violations.push('脚本异常 ' + scriptErrors.length + ' 条：' + scriptErrors[0].slice(0, 160));
  }
  const bad = page.badResponses.slice(badBefore).filter(item => !item.includes('/favicon.ico'));
  if (bad.length) {
    violations.push('同源异常响应：' + bad.join(' | '));
  }

  return { pathname, width, violations };
}

async function runGroup(page, pages, label) {
  const results = [];
  for (const [pathname, selector] of pages) {
    for (const width of widths) {
      await page.viewport(width, width === 390 ? 844 : width === 768 ? 1024 : 1000);
      const result = await inspect(page, pathname, selector, width);
      if (result.violations.length) {
        results.push(Object.assign({ label }, result));
        console.log('FAIL ' + label + ' ' + pathname + ' @' + width + ' :: ' + result.violations.join(' / '));
      }
    }
  }
  return results;
}

// 审计详情页的记录号来自库里真实数据：库为空时这一页无从检查，跳过并写进报告。
async function resolveAuditDetail(page) {
  await page.viewport(1440, 1000);
  await page.go('/AuditLog');
  return page.js(
    `(() => {
      const link = document.querySelector('a[href*="/AuditLog/Details/"]');
      return link ? link.getAttribute('href') : null;
    })()`
  );
}

async function main() {
  const page = await launch({ origin, executable });
  const failures = [];
  const skipped = [];
  let adminChecked = adminPages.length;
  try {
    failures.push(...await runGroup(page, anonymousPages, '匿名'));
    await login(page, 'student', 'Student1234');
    failures.push(...await runGroup(page, studentPages, '学生'));
    await page.send('Network.clearBrowserCookies');
    await login(page, 'admin', 'Admin1234');

    const auditDetail = await resolveAuditDetail(page);
    const adminTargets = [];
    for (const [pathname, selector] of adminPages) {
      if (pathname !== '/AuditLog/Details/1') {
        adminTargets.push([pathname, selector]);
        continue;
      }
      if (auditDetail) {
        adminTargets.push([auditDetail, selector]);
      } else {
        adminChecked -= 1;
        skipped.push({ pathname, reason: '库中没有审计记录，详情页无从检查' });
        console.log('SKIP ' + pathname + ' :: 库中没有审计记录');
      }
    }
    failures.push(...await runGroup(page, adminTargets, '管理员'));

    // 未知路由必须是 404，不能是 500。
    await page.viewport(1440, 1000);
    const badBefore = page.badResponses.length;
    await page.go('/NoSuchPage');
    const notFound = page.badResponses.slice(badBefore).some(item => item.startsWith('404'));
    if (!notFound) {
      failures.push({ label: '未知路由', pathname: '/NoSuchPage', width: 1440, violations: ['未知路由没有返回 404'] });
      console.log('FAIL 未知路由 /NoSuchPage :: 未返回 404');
    }
  } finally {
    await page.close();
  }

  const summary = {
    origin,
    checkedAt: new Date().toISOString(),
    widths,
    pageCount: anonymousPages.length + studentPages.length + adminChecked,
    violationCount: failures.length,
    skipped,
    failures
  };
  if (reportPath) {
    await fs.mkdir(path.dirname(reportPath), { recursive: true });
    await fs.writeFile(reportPath, JSON.stringify(summary, null, 2), 'utf8');
  }
  console.log('检查 ' + summary.pageCount + ' 个页面 × ' + widths.length + ' 档，违规 ' + failures.length + ' 条');
  process.exit(failures.length ? 1 : 0);
}

main().catch(error => {
  console.error('FAIL ' + error.message);
  process.exit(2);
});
