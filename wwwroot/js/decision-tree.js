(() => {
    'use strict';

    const root = document.querySelector('.dt-lab');
    if (!root) {
        return;
    }

    const find = selector => root.querySelector(selector);
    const findAll = selector => [...root.querySelectorAll(selector)];

    const evaluateUrl = root.dataset.dtEvaluateUrl;
    const saveUrl = root.dataset.dtSaveUrl;
    const authenticated = root.dataset.dtAuthenticated === 'true';
    const officialThreshold = Number(root.dataset.dtOfficialThreshold);

    const tokenInput = root.querySelector('input[name="__RequestVerificationToken"]');
    const requestToken = tokenInput ? tokenInput.value : '';

    const threshold = find('[data-dt-threshold]');
    const thresholdOutput = find('[data-dt-threshold-output]');
    const officialBadge = find('[data-dt-official-badge]');
    const ruleGt = find('[data-dt-rule-gt]');
    const ruleLte = find('[data-dt-rule-lte]');
    const levelItems = findAll('[data-dt-level]');
    const flowPungent = find('[data-dt-flow-pungent]');
    const flowPlain = find('[data-dt-flow-plain]');
    const flowBarPungent = find('[data-dt-flow-bar-pungent]');
    const flowBarPlain = find('[data-dt-flow-bar-plain]');
    const previewHint = find('[data-dt-preview-hint]');
    const treeThreshold = find('[data-dt-tree-threshold]');
    const treeCountPlain = find('[data-dt-tree-count-plain]');
    const treeCountPungent = find('[data-dt-tree-count-pungent]');
    const treeMixPlain = find('[data-dt-tree-mix-plain]');
    const treeMixPungent = find('[data-dt-tree-mix-pungent]');
    const treeDesc = find('[data-dt-tree-desc]');
    const result = find('[data-dt-result]');
    const accuracyLabel = find('[data-dt-accuracy]');
    const baselineLabel = find('[data-dt-baseline]');
    const diffLabel = find('[data-dt-diff]');
    const correctLabel = find('[data-dt-correct]');
    const tpLabel = find('[data-dt-tp]');
    const fpLabel = find('[data-dt-fp]');
    const fnLabel = find('[data-dt-fn]');
    const tnLabel = find('[data-dt-tn]');
    const missLabel = find('[data-dt-miss]');
    const falseAlarmLabel = find('[data-dt-false-alarm]');
    const gateNote = find('[data-dt-gate-note]');
    const staleNote = find('[data-dt-stale-note]');
    const guide = find('[data-dt-guide]');
    const action = find('[data-dt-action]');
    const completion = find('[data-dt-completion]');
    const knowledge = find('[data-dt-knowledge]');
    const finalAccuracy = find('[data-dt-final-accuracy]');
    const finalBaseline = find('[data-dt-final-baseline]');
    const finalDiff = find('[data-dt-final-diff]');
    const finalMiss = find('[data-dt-final-miss]');
    const saveButton = find('[data-dt-save]');
    const saveMessage = find('[data-dt-save-message]');
    const loginLink = find('[data-dt-login-link]');
    const filters = findAll('[data-dt-filter]');
    const rowElements = findAll('[data-dt-row]');
    const tableStatus = find('[data-dt-table-status]');
    const tableMore = find('[data-dt-table-more]');
    const tableEmpty = find('[data-dt-table-empty]');
    const announcement = find('[data-dt-announcement]');
    const toastElement = find('[data-dt-toast]');
    const toastTitle = find('[data-dt-toast-title]');
    const toastDetail = find('[data-dt-toast-detail]');
    const toast = bootstrap.Toast.getOrCreateInstance(toastElement, { animation: false, delay: 5500 });

    const duplicateMessage = '这个阈值的结果已经保存过。换一个阈值再检验，可以再保存一条。';
    const previewRowLimit = 40;
    const startedAt = performance.now();

    let levels = [];
    try {
        levels = JSON.parse(document.getElementById('dt-level-counts').textContent);
    } catch {
        levels = [];
    }
    const total = levels.reduce((sum, level) => sum + level.count, 0) || rowElements.length;

    const rows = rowElements.map(element => ({
        element,
        qi: Number(element.dataset.qi),
        pungent: element.dataset.pungent === '1',
        predCell: element.querySelector('[data-dt-cell-pred]'),
        verdictCell: element.querySelector('[data-dt-cell-verdict]')
    }));

    const nameMap = new Map([[-2, '寒'], [-1, '凉、微寒'], [0, '平'], [0.5, '微温'], [1, '温'], [2, '热']]);

    const filterState = { mode: 'all', expanded: false };
    let lastResult = null;
    let lastEvaluatedThreshold = null;
    let hasEvaluated = false;
    let completed = false;
    let saving = false;
    const savedThresholds = new Set();

    function formatScore(value) {
        return (Math.round(value * 100) / 100).toString().replace('-', '−');
    }

    function formatPercent(value) {
        return `${(value * 100).toFixed(1)}%`;
    }

    function diffText(value) {
        const points = value * 100;
        if (Math.abs(points) < 0.05) {
            return { text: '和基线持平', tone: 'even' };
        }
        const sign = points > 0 ? '+' : '−';
        return {
            text: `${sign}${Math.abs(points).toFixed(1)} 个百分点`,
            tone: points > 0 ? 'up' : 'down'
        };
    }

    function keyOf(value) {
        return Number(value).toFixed(2);
    }

    function flowCounts(value) {
        const pungent = levels
            .filter(level => level.score > value + 1e-9)
            .reduce((sum, level) => sum + level.count, 0);
        return { pungent, plain: total - pungent };
    }

    function hintFor(value, pungent, plain) {
        if (Math.abs(value - 2) < 1e-9) {
            return '阈值在 2 时，没有药材能超过它——相当于把 591 条全判成非辛味。';
        }
        if (value >= 1) {
            return `只有“热”性药能超过这个阈值：判为辛味的只有 ${pungent} 条，其余 ${plain} 条都判成非辛味。`;
        }
        if (value <= -1.25) {
            return `阈值这么低，只有“寒”性药留在非辛味一边，其余 ${pungent} 条全被判成辛味。`;
        }
        if (Math.abs(value - 0.25) < 1e-9) {
            return '0.25 落在“平”和“微温”之间，这是算法自己找到的位置。';
        }
        if (Math.abs(value) < 1e-9) {
            return '四气评分没有 0 到 0.5 之间的取值，所以 0 和 0.25 分出来的结果完全一样。';
        }
        return '换一个位置，分到两边的药材数量就会变；准不准，要检验了才知道。';
    }

    function ariaValueText(value) {
        if (Math.abs(value - 0.25) < 1e-9) {
            return '0.25，平与微温之间';
        }
        for (const [score, name] of nameMap) {
            if (Math.abs(value - score) < 1e-9) {
                return `${formatScore(score)}，${name}`;
            }
        }
        return formatScore(value);
    }

    function renderPreview() {
        const value = Number(threshold.value);
        const { pungent, plain } = flowCounts(value);

        thresholdOutput.textContent = formatScore(value);
        ruleGt.textContent = `> ${formatScore(value)}`;
        ruleLte.textContent = `≤ ${formatScore(value)}`;
        threshold.setAttribute('aria-valuetext', ariaValueText(value));
        threshold.style.setProperty('--dt-fill', `${((value + 2) / 4) * 100}%`);

        for (const item of levelItems) {
            item.classList.toggle('is-pungent', Number(item.dataset.dtLevel) > value + 1e-9);
        }

        flowPungent.textContent = pungent;
        flowPlain.textContent = plain;
        flowBarPungent.style.width = `${(pungent / total) * 100}%`;
        flowBarPlain.style.width = `${(plain / total) * 100}%`;
        previewHint.textContent = hintFor(value, pungent, plain);

        officialBadge.hidden = Math.abs(value - officialThreshold) > 1e-6;

        treeThreshold.textContent = formatScore(value);
        treeCountPlain.textContent = plain;
        treeCountPungent.textContent = pungent;
        treeDesc.textContent =
            `阈值 ${formatScore(value)}：四气评分大于 ${formatScore(value)} 判为辛味，共 ${pungent} 条；其余 ${plain} 条判为非辛味。`;
    }

    function matchesFilter(row, verdict) {
        switch (filterState.mode) {
            case 'pungent':
                return row.pungent;
            case 'plain':
                return !row.pungent;
            case 'hit':
                return verdict === '对';
            case 'miss':
                return verdict === '漏判';
            case 'false':
                return verdict === '误判';
            default:
                return true;
        }
    }

    function renderTable() {
        const value = Number(threshold.value);
        let matched = 0;

        for (const row of rows) {
            const predicted = row.qi > value + 1e-9;
            const verdict = predicted === row.pungent
                ? '对'
                : row.pungent ? '漏判' : '误判';

            row.predCell.textContent = predicted ? '辛味' : '非辛味';
            row.verdictCell.textContent = verdict;
            row.verdictCell.dataset.verdict = verdict;

            const isMatch = matchesFilter(row, verdict);
            if (isMatch) {
                matched += 1;
            }
            row.element.hidden = !isMatch || (!filterState.expanded && matched > previewRowLimit);
        }

        if (tableEmpty) {
            tableEmpty.hidden = matched > 0;
        }
        if (tableMore) {
            tableMore.hidden = matched <= previewRowLimit;
            tableMore.textContent = filterState.expanded
                ? '只看前 40 条'
                : `展开全部 ${matched} 条`;
        }

        const shown = filterState.expanded ? matched : Math.min(matched, previewRowLimit);
        const nextStatus = matched === 0
            ? '没有符合条件的药材。'
            : `显示 ${shown} 条，共 ${matched} 条符合条件。`;
        if (tableStatus.textContent !== nextStatus) {
            tableStatus.textContent = nextStatus;
        }
    }

    function setMix(element, parts) {
        element.replaceChildren();
        parts.forEach((part, index) => {
            if (index > 0) {
                element.append(document.createTextNode(' · '));
            }
            const tspan = document.createElementNS('http://www.w3.org/2000/svg', 'tspan');
            tspan.textContent = `${part.label} ${part.value}`;
            if (part.wrong) {
                tspan.classList.add('dt-tree-mix-wrong');
            }
            element.append(tspan);
        });
    }

    function showToast(tone, title, detail = '') {
        toastElement.dataset.tone = tone;
        toastTitle.textContent = title;
        toastDetail.textContent = detail;
        toastDetail.hidden = !detail;
        toast.show();
    }

    function updateSaveAvailability() {
        if (!completed || !lastResult) {
            saveButton.disabled = true;
            return;
        }

        const key = keyOf(lastEvaluatedThreshold);
        const saved = savedThresholds.has(key);
        const same = Math.abs(Number(threshold.value) - lastEvaluatedThreshold) < 1e-6;
        saveButton.disabled = saving || saved || !same;

        if (!saving) {
            saveButton.textContent = same && saved ? '已保存' : '保存记录';
        }
        if (!same && (saveMessage.textContent === duplicateMessage
            || saveMessage.textContent === '已保存到实验记录。')) {
            saveMessage.textContent = '';
            loginLink.hidden = true;
        }
    }

    function markStale(stale) {
        if (!lastResult) {
            return;
        }
        result.classList.toggle('is-stale', stale);
        staleNote.hidden = !stale;
        updateSaveAvailability();
    }

    function updateCompletionNumbers(data) {
        const diff = diffText(data.accuracy - data.baseline);
        finalAccuracy.textContent = formatPercent(data.accuracy);
        finalBaseline.textContent = formatPercent(data.baseline);
        finalDiff.textContent = diff.text;
        finalMiss.textContent = data.fn;
    }

    function renderResult(data) {
        lastResult = data;
        lastEvaluatedThreshold = data.threshold;
        hasEvaluated = true;

        result.hidden = false;
        result.classList.remove('is-stale');
        staleNote.hidden = true;
        guide.hidden = true;

        const diff = diffText(data.accuracy - data.baseline);
        accuracyLabel.textContent = formatPercent(data.accuracy);
        baselineLabel.textContent = formatPercent(data.baseline);
        diffLabel.textContent = diff.text;
        diffLabel.classList.remove('is-up', 'is-down', 'is-even');
        diffLabel.classList.add(`is-${diff.tone}`);
        correctLabel.textContent = data.correct;
        tpLabel.textContent = data.tp;
        fpLabel.textContent = data.fp;
        fnLabel.textContent = data.fn;
        tnLabel.textContent = data.tn;
        missLabel.textContent = data.fn;
        falseAlarmLabel.textContent = data.fp;

        setMix(treeMixPungent, [
            { label: '辛', value: data.tp, wrong: false },
            { label: '非辛', value: data.fp, wrong: true }
        ]);
        setMix(treeMixPlain, [
            { label: '辛', value: data.fn, wrong: true },
            { label: '非辛', value: data.tn, wrong: false }
        ]);

        const passed = data.accuracy > data.baseline + 1e-12;
        const tied = Math.abs(data.accuracy - data.baseline) < 1e-9;

        if (tied) {
            gateNote.hidden = false;
            gateNote.textContent = '这棵树把所有药材都判成了非辛味，和不做判断一样。把阈值往左拖一点，再检验一次。';
        } else if (!passed) {
            gateNote.hidden = false;
            gateNote.textContent = '这棵树还不如“全部判成非辛味”准。把阈值往中间拖一拖，再检验一次。';
        } else {
            gateNote.hidden = true;
        }

        announcement.textContent =
            `检验完成：阈值 ${formatScore(data.threshold)}，准确率 ${formatPercent(data.accuracy)}，基线 ${formatPercent(data.baseline)}，漏判 ${data.fn}，误判 ${data.fp}。`;

        if (passed) {
            const firstTime = completion.hidden;
            completion.hidden = false;
            knowledge.hidden = false;
            completed = true;
            updateCompletionNumbers(data);

            if (firstTime) {
                const points = Math.abs((data.accuracy - data.baseline) * 100).toFixed(1);
                showToast('success', '实验完成',
                    `这棵树的准确率 ${formatPercent(data.accuracy)}，比基线高 ${points} 个百分点。`);
            }
        } else if (completed) {
            updateCompletionNumbers(data);
        }

        updateSaveAvailability();

        if (savedThresholds.has(keyOf(lastEvaluatedThreshold))) {
            saveMessage.textContent = duplicateMessage;
        }

        if (!passed && !completed) {
            const detail = `准确率超过基线 ${formatPercent(data.baseline)} 才算完成实验。`;
            if (tied) {
                showToast('warning', '这棵树把所有药都判成了非辛味，和不做判断一样。', detail);
            } else {
                showToast('warning', '小芳：“这棵树还不如全判非辛味准，再调调阈值？”', detail);
            }
        }
    }

    async function evaluate() {
        const value = Number(threshold.value);
        action.disabled = true;
        action.setAttribute('aria-busy', 'true');
        action.textContent = '检验中…';

        try {
            const response = await fetch(evaluateUrl, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'Accept': 'application/json',
                    'X-Requested-With': 'XMLHttpRequest',
                    'RequestVerificationToken': requestToken
                },
                body: JSON.stringify({
                    threshold: value,
                    durationSeconds: Math.round((performance.now() - startedAt) / 1000)
                })
            });

            if (!response.ok) {
                const failure = await response.json().catch(() => null);
                showToast('warning', failure?.message ?? '检验没有成功，请稍后再试。');
                return;
            }

            renderResult(await response.json());
        } catch {
            showToast('warning', '检验没有成功，请稍后再试。');
        } finally {
            action.disabled = false;
            action.removeAttribute('aria-busy');
            action.textContent = hasEvaluated ? '重新检验' : '检验这棵树';
        }
    }

    async function saveRecord() {
        if (!authenticated) {
            saveMessage.textContent = '保存记录需要登录。登录后回到本页重新检验一次就能保存。';
            loginLink.hidden = false;
            showToast('warning', '请先登录');
            return;
        }

        if (!lastResult || saving) {
            return;
        }

        saving = true;
        saveButton.disabled = true;
        saveButton.textContent = '保存中…';
        loginLink.hidden = true;

        try {
            const response = await fetch(saveUrl, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'Accept': 'application/json',
                    'X-Requested-With': 'XMLHttpRequest',
                    'RequestVerificationToken': requestToken
                },
                body: JSON.stringify({
                    threshold: lastEvaluatedThreshold,
                    durationSeconds: Math.round((performance.now() - startedAt) / 1000)
                })
            });

            if (response.status === 401) {
                saving = false;
                saveMessage.textContent = '登录状态已过期，请重新登录后再保存。';
                loginLink.hidden = false;
                saveButton.textContent = '保存记录';
                updateSaveAvailability();
                return;
            }

            if (!response.ok) {
                throw new Error('save failed');
            }

            await response.json();
            savedThresholds.add(keyOf(lastEvaluatedThreshold));
            saveMessage.textContent = '已保存到实验记录。';
            saveButton.textContent = '已保存';
            saveButton.disabled = true;
        } catch {
            showToast('warning', '保存没有成功，请稍后再试。');
            saveButton.textContent = '保存记录';
        } finally {
            saving = false;
            updateSaveAvailability();
        }
    }

    action.addEventListener('click', evaluate);
    saveButton.addEventListener('click', saveRecord);

    let frame = 0;
    threshold.addEventListener('input', () => {
        if (frame) {
            return;
        }
        frame = requestAnimationFrame(() => {
            frame = 0;
            renderPreview();
            renderTable();
            if (lastResult) {
                markStale(Math.abs(Number(threshold.value) - lastEvaluatedThreshold) > 1e-6);
            }
        });
    });

    let announceTimer = 0;
    threshold.addEventListener('change', () => {
        window.clearTimeout(announceTimer);
        announceTimer = window.setTimeout(() => {
            const value = Number(threshold.value);
            const { pungent, plain } = flowCounts(value);
            renderPreview();
            renderTable();
            if (lastResult) {
                markStale(Math.abs(value - lastEvaluatedThreshold) > 1e-6);
            }
            announcement.textContent =
                `四气阈值 ${formatScore(value)}：评分大于 ${formatScore(value)} 判为辛味，共 ${pungent} 条；其余 ${plain} 条判为非辛味。`;
        }, 300);
    });

    for (const button of filters) {
        button.addEventListener('click', () => {
            filterState.mode = button.dataset.dtFilter;
            filterState.expanded = false;
            for (const other of filters) {
                other.setAttribute('aria-pressed', String(other === button));
            }
            renderTable();
        });
    }

    if (tableMore) {
        tableMore.addEventListener('click', () => {
            filterState.expanded = !filterState.expanded;
            renderTable();
        });
    }

    renderPreview();
    renderTable();
})();
