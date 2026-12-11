(() => {
    const lab = document.querySelector('.td-lab');
    if (!lab) {
        return;
    }

    const find = selector => lab.querySelector(selector);
    const findAll = selector => [...lab.querySelectorAll(selector)];

    const compareUrl = lab.dataset.tdCompareUrl;
    const saveUrl = lab.dataset.tdSaveUrl;
    const loginUrl = lab.dataset.tdLoginUrl || '/Auth/Login';
    const authenticated = lab.dataset.tdAuthenticated === 'true';
    const baseline = Number(lab.dataset.tdBaseline || '0.626');
    const requestToken = find('input[name="__RequestVerificationToken"]')?.value ?? '';

    const slider = find('[data-td-dose]');
    const output = find('[data-td-dose-output]');
    const flowFlipped = find('[data-td-flow-flipped]');
    const flowKept = find('[data-td-flow-kept]');
    const quick = find('[data-td-quick]');
    const addButton = find('[data-td-add]');
    const tree = find('[data-td-tree]');
    const treeDesc = find('[data-td-tree-desc]');
    const treeDose = find('[data-td-tree-dose]');
    const treeCountFlipped = find('[data-td-tree-count-flipped]');
    const treeCountKept = find('[data-td-tree-count-kept]');
    const mixFlippedPungent = find('[data-td-mix-flipped-pungent]');
    const mixFlippedNot = find('[data-td-mix-flipped-not]');
    const mixKeptPungent = find('[data-td-mix-kept-pungent]');
    const mixKeptNot = find('[data-td-mix-kept-not]');
    const compare = find('[data-td-compare]');
    const treeTab = find('#td-tree-tab');
    const scoreTab = find('#td-score-tab');
    const scorePlaceholder = find('[data-td-score-placeholder]');
    const summaryDouble = find('[data-td-summary-double]');
    const summaryDiff = find('[data-td-summary-diff]');
    const barSingle = find('[data-td-bar-single]');
    const barDouble = find('[data-td-bar-double]');
    const barGhost = find('[data-td-bar-ghost]');
    const singleValue = find('[data-td-single-accuracy]');
    const doubleValue = find('[data-td-double-accuracy]');
    const diffLine = find('[data-td-diff]');
    const chartAxes = find('[data-td-chart-axes]');
    const chartCurve = find('[data-td-chart-curve]');
    const chartObservations = find('[data-td-chart-observations]');
    const chartPrompt = find('[data-td-chart-prompt]');
    const chartDescription = find('[data-td-chart-description]');
    const conclusionTitle = find('[data-td-conclusion-title]');
    const conclusionDetail = find('[data-td-conclusion-detail]');
    const completion = find('[data-td-completion]');
    const knowledge = find('[data-td-knowledge]');
    const saveButton = find('[data-td-save]');
    const saveStatus = find('[data-td-save-status]');
    const announcement = find('[data-td-announcement]');
    const toastElement = find('[data-td-toast]');
    const toastTitle = find('[data-td-toast-title]');
    const toastDetail = find('[data-td-toast-detail]');
    const toast = bootstrap.Toast.getOrCreateInstance(toastElement, { animation: false, delay: 5500 });

    const uppersElement = document.getElementById('td-right-uppers');
    const uppers = uppersElement ? JSON.parse(uppersElement.textContent) : [];
    const rightCount = uppers.length;
    const accuracyCurve = JSON.parse(document.getElementById('td-accuracy-curve').textContent);
    const observations = new Set();
    const revealPointCount = 4;
    const chartBounds = { left: 42, right: 346, top: 21, bottom: 116 };
    const minAccuracy = Math.min(...accuracyCurve.map(point => point.accuracy)) * 100;
    const maxAccuracy = Math.max(...accuracyCurve.map(point => point.accuracy)) * 100;
    const yMin = Math.min(90, Math.floor(minAccuracy / 10) * 10);
    const yMax = Math.max(yMin + 10, Math.ceil(maxAccuracy / 10) * 10);
    const minDose = Number(slider.min);
    const maxDose = Number(slider.max);

    const filterButtons = findAll('[data-td-filter]');
    const rows = findAll('[data-td-row]');
    const moreButton = find('[data-td-table-more]');
    const tableStatus = find('[data-td-table-status]');
    const emptyRow = find('[data-td-table-empty]');

    const startedAt = performance.now();
    const oneDecimal = new Intl.NumberFormat('zh-CN', {
        minimumFractionDigits: 1,
        maximumFractionDigits: 1
    });
    const plainNumber = new Intl.NumberFormat('zh-CN', { maximumFractionDigits: 2 });
    const pageSize = 40;

    let added = false;
    let completed = false;
    let recalculating = false;
    let lastEvaluatedDose = null;
    let lastResult = null;
    let requestSequence = 0;
    let debounceTimer = 0;
    let observationTimer = 0;
    let observationDose = null;
    let currentChartDot = null;
    let activeFilter = 'all';
    let showAllRows = false;
    const savedDoses = new Set();

    const pct = fraction => `${oneDecimal.format(fraction * 100)}%`;
    const doseText = value => plainNumber.format(value);
    const ppText = difference => oneDecimal.format(Math.abs(difference) * 100);

    function diffSentence(difference) {
        if (Math.abs(difference) * 100 < 0.05) {
            return '两层和一层持平';
        }

        return difference < 0
            ? `两层比一层低 ${ppText(difference)} 个百分点`
            : `两层比一层高 ${ppText(difference)} 个百分点`;
    }

    function countUppersAtLeast(dose) {
        let low = 0;
        let high = uppers.length;
        while (low < high) {
            const middle = (low + high) >> 1;
            if (uppers[middle] < dose - 1e-9) {
                low = middle + 1;
            } else {
                high = middle;
            }
        }
        return uppers.length - low;
    }

    function chartX(dose) {
        return chartBounds.left + (dose - minDose) / (maxDose - minDose) * (chartBounds.right - chartBounds.left);
    }

    function chartY(percent) {
        return chartBounds.bottom - (percent - yMin) / (yMax - yMin) * (chartBounds.bottom - chartBounds.top);
    }

    function appendSvg(parent, name, attributes, text = '') {
        const element = document.createElementNS('http://www.w3.org/2000/svg', name);
        for (const [key, value] of Object.entries(attributes)) {
            element.setAttribute(key, value);
        }
        element.textContent = text;
        parent.append(element);
        return element;
    }

    function drawAccuracyChart() {
        const { left, right, top, bottom } = chartBounds;
        for (let percent = yMin; percent <= yMax; percent += 10) {
            const y = chartY(percent);
            appendSvg(chartAxes, 'line', { x1: left, x2: right, y1: y, y2: y, class: 'td-chart-grid' });
            appendSvg(chartAxes, 'text', { x: left - 7, y: y + 4, 'text-anchor': 'end' }, String(percent));
        }
        appendSvg(chartAxes, 'path', { d: `M${left} ${top} V${bottom} H${right}`, class: 'td-chart-axis' });

        const doseTicks = [minDose];
        for (let dose = Math.ceil(minDose / 5) * 5; dose <= maxDose; dose += 5) {
            if (dose > minDose) doseTicks.push(dose);
        }
        for (const dose of doseTicks) {
            const x = chartX(dose);
            appendSvg(chartAxes, 'text', { x, y: bottom + 15, 'text-anchor': 'middle' }, String(dose));
        }
    }

    function updateChartDot(dose) {
        if (!currentChartDot) {
            return;
        }

        const point = accuracyCurve.find(point => point.doseThreshold === dose);
        if (!point) {
            return;
        }

        const label = `${doseText(dose)} g，准确率 ${pct(point.accuracy)}`;
        currentChartDot.setAttribute('cx', chartX(dose));
        currentChartDot.setAttribute('cy', chartY(point.accuracy * 100));
        currentChartDot.firstElementChild.textContent = label;
        chartDescription.textContent =
            `已显示完整准确率折线。当前剂量阈值 ${label}。拖动滑块时，坐标点实时移动。`;
    }

    function recordObservation(data) {
        if (currentChartDot || !data || data.doseThreshold !== observationDose || observations.has(observationDose)) {
            return;
        }

        const dose = data.doseThreshold;
        observations.add(dose);
        if (observations.size < revealPointCount) {
            const accuracy = data.double.accuracy;
            const dot = appendSvg(chartObservations, 'circle', { cx: chartX(dose), cy: chartY(accuracy * 100), r: 3.6 });
            appendSvg(dot, 'title', {}, `${doseText(dose)} g，准确率 ${pct(accuracy)}`);
            chartDescription.textContent =
                `已记录 ${observations.size} 个阈值。继续调整阈值，记录四个不同的点后显示完整折线。`;
            return;
        }

        chartCurve.setAttribute('points', accuracyCurve.map(point =>
            `${chartX(point.doseThreshold)},${chartY(point.accuracy * 100)}`).join(' '));
        chartCurve.removeAttribute('hidden');
        chartPrompt.setAttribute('hidden', '');
        chartObservations.replaceChildren();
        currentChartDot = appendSvg(chartObservations, 'circle', { r: 4.4 });
        appendSvg(currentChartDot, 'title', {});
        updateChartDot(Number(slider.value));
    }

    function updatePreview() {
        const dose = Number(slider.value);
        const flipped = countUppersAtLeast(dose);
        const kept = rightCount - flipped;

        output.textContent = `${doseText(dose)} g`;
        slider.setAttribute('aria-valuetext', `${doseText(dose)} 克`);
        slider.style.setProperty('--td-fill', `${((dose - 1) / 19 * 100).toFixed(3)}%`);
        flowFlipped.textContent = String(flipped);
        flowKept.textContent = String(kept);
        treeDose.textContent = doseText(dose);
        treeCountFlipped.textContent = String(flipped);
        treeCountKept.textContent = String(kept);
        updateChartDot(dose);
    }

    function updateSaveState() {
        if (!completed) {
            return;
        }

        const dose = Number(slider.value);
        const matches = lastEvaluatedDose !== null && Math.abs(dose - lastEvaluatedDose) < 1e-9;
        const saved = matches && savedDoses.has(lastEvaluatedDose);
        saveButton.disabled = !matches || recalculating || saved;

        if (saveButton.textContent !== '保存中…') {
            saveButton.textContent = saved ? '已保存' : '保存实验';
        }
    }

    function setRecalculating(value) {
        recalculating = value;
        if (value) {
            quick.textContent = '正在重算…';
        }
        updateSaveState();
    }

    function showToast(tone, title, detail = '') {
        toastElement.dataset.tone = tone;
        toastTitle.textContent = title;
        toastDetail.textContent = detail;
        toastDetail.hidden = !detail;
        toast.show();
    }

    function applyMix(pungentElement, notElement, leaf, wrongIsPungent) {
        pungentElement.textContent = `辛 ${leaf.pungent}`;
        notElement.textContent = ` · 非辛 ${leaf.notPungent}`;
        pungentElement.classList.toggle('td-tree-mix-wrong', wrongIsPungent);
        notElement.classList.toggle('td-tree-mix-wrong', !wrongIsPungent);
    }

    function applyConclusion(data) {
        if (data.band === 1) {
            conclusionTitle.textContent = '两层和一层基本持平';
            conclusionDetail.textContent =
                `多问了一句剂量，准确率只变了 ${ppText(data.diff)} 个百分点，基本可以当作没变。`;
        } else if (data.band === 2) {
            const extra = data.double.fn - data.single.fn;
            conclusionTitle.textContent = '切得太松，两层反而更低';
            conclusionDetail.textContent =
                `多误判了 ${extra} 条辛味记录。把阈值调高，缩小改判范围，再看看两棵树的差距。`;
        } else if (data.band === 3) {
            conclusionTitle.textContent = '两层比全判非辛味还低';
            conclusionDetail.textContent =
                `准确率 ${pct(data.double.accuracy)} 低于 ${pct(baseline)} 的基线。把阈值调高，观察误判怎样变化。`;
        } else {
            const recovered = data.single.fp - data.double.fp;
            const hurt = data.double.fn - data.single.fn;
            conclusionTitle.textContent = '两层略高，但只是薄利';
            conclusionDetail.textContent =
                `救回 ${recovered} 条非辛味，却误伤 ${hurt} 条辛味，净赚 ${recovered - hurt} 条；切点再偏一点就会掉回去。`;
        }
    }

    function announceResult(data) {
        announcement.textContent =
            `剂量阈值 ${doseText(data.doseThreshold)} 克：两层在训练集上的准确率 ${pct(data.double.accuracy)}，` +
            `${diffSentence(data.diff)}。${conclusionTitle.textContent}。`;
    }

    function renderResult(data) {
        lastResult = data;
        lastEvaluatedDose = data.doseThreshold;
        recordObservation(data);
        tree.classList.add('is-deep');

        applyMix(mixFlippedPungent, mixFlippedNot, data.leaves.flipped, true);
        applyMix(mixKeptPungent, mixKeptNot, data.leaves.kept, false);

        barSingle.style.setProperty('--td-value', pct(data.single.accuracy));
        barDouble.style.setProperty('--td-value', pct(data.double.accuracy));
        barGhost.style.setProperty('--td-value', pct(data.single.accuracy));
        singleValue.textContent = pct(data.single.accuracy);
        doubleValue.textContent = pct(data.double.accuracy);
        diffLine.textContent = diffSentence(data.diff);
        summaryDouble.textContent = pct(data.double.accuracy);
        const direction = Math.abs(data.diff) * 100 < 0.05
            ? 'even'
            : data.diff > 0 ? 'up' : 'down';
        const sign = { up: '+', down: '−', even: '' }[direction];
        summaryDiff.textContent = `${sign}${ppText(data.diff)} 个百分点`;
        summaryDiff.dataset.direction = direction;

        applyConclusion(data);

        quick.textContent = `${diffSentence(data.diff)}。`;

        treeDesc.textContent =
            `两层树：四气评分大于 0.25 判为辛味，共 ${data.leaves.right.count} 条；` +
            `其中剂量上限不低于 ${doseText(data.doseThreshold)} 克的 ${data.leaves.flipped.count} 条改判为非辛味，` +
            `其余 ${data.leaves.kept.count} 条仍判为辛味。`;

        scorePlaceholder.hidden = true;
        compare.hidden = false;
        completion.hidden = false;
        knowledge.hidden = false;

        if (savedDoses.has(data.doseThreshold)) {
            saveStatus.textContent = '这个阈值的结果已经保存过。换一个阈值再检验，可以再保存一条。';
        } else if (saveStatus.textContent.startsWith('这个阈值的结果已经保存过')) {
            saveStatus.textContent = '';
        }

        updateSaveState();
    }

    async function requestCompare(dose, options = {}) {
        const sequence = ++requestSequence;
        setRecalculating(true);

        try {
            const response = await fetch(compareUrl, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'X-Requested-With': 'XMLHttpRequest',
                    'RequestVerificationToken': requestToken
                },
                body: JSON.stringify({ doseThreshold: dose })
            });

            if (!response.ok) {
                const payload = await response.json().catch(() => null);
                throw new Error(payload?.message || 'compare failed');
            }

            const data = await response.json();
            if (sequence !== requestSequence) {
                return null;
            }

            renderResult(data);

            if (options.announce) {
                announceResult(data);
            }

            return data;
        } catch (error) {
            if (sequence === requestSequence) {
                const message = error instanceof Error && error.message && error.message !== 'compare failed'
                    ? error.message
                    : '对比没有成功，请稍后再试。';
                showToast('warning', message);
                if (lastResult) {
                    quick.textContent = `${diffSentence(lastResult.diff)}。`;
                } else {
                    quick.textContent = '结果暂未更新，请再试一次。';
                }
            }
            return null;
        } finally {
            if (sequence === requestSequence) {
                setRecalculating(false);
            }
        }
    }

    function nextViewTab() {
        return scoreTab.classList.contains('active') ? treeTab : scoreTab;
    }

    function updateViewButton() {
        if (!added) {
            return;
        }

        const tab = nextViewTab();
        addButton.textContent = `查看${tab.textContent.trim()}`;
        addButton.setAttribute('aria-controls', tab.getAttribute('aria-controls'));
    }

    treeTab.parentElement.addEventListener('shown.bs.tab', updateViewButton);

    addButton.addEventListener('click', async () => {
        if (added) {
            bootstrap.Tab.getOrCreateInstance(nextViewTab()).show();
            return;
        }

        addButton.disabled = true;
        addButton.setAttribute('aria-busy', 'true');
        addButton.textContent = '计算中…';

        const data = await requestCompare(Number(slider.value));

        addButton.removeAttribute('aria-busy');

        if (!data) {
            addButton.disabled = false;
            addButton.textContent = '加一层';
            return;
        }

        added = true;
        slider.disabled = false;
        updatePreview();

        const stepTwo = find('[data-td-step="2"]');
        if (stepTwo) {
            stepTwo.classList.remove('is-current');
            stepTwo.classList.add('is-done');
            stepTwo.removeAttribute('aria-current');
        }

        updateViewButton();
        addButton.disabled = false;

        if (!completed) {
            completed = true;
            showToast('success', '实验完成', `两层在训练集上的准确率 ${pct(data.double.accuracy)}。`);
        }

        updateSaveState();
        announceResult(data);
    });

    slider.addEventListener('input', () => {
        if (!added) {
            return;
        }

        updatePreview();
        quick.textContent = '正在重算…';
        updateSaveState();

        if (!currentChartDot) {
            window.clearTimeout(observationTimer);
            observationDose = null;
            observationTimer = window.setTimeout(() => {
                observationDose = Number(slider.value);
                recordObservation(lastResult);
            }, 500);
        }

        window.clearTimeout(debounceTimer);
        debounceTimer = window.setTimeout(() => {
            requestCompare(Number(slider.value));
        }, 200);
    });

    slider.addEventListener('change', () => {
        if (!added) {
            return;
        }

        const dose = Number(slider.value);
        window.clearTimeout(debounceTimer);
        if (!recalculating && lastResult && Math.abs(lastResult.doseThreshold - dose) < 1e-9) {
            announceResult(lastResult);
            return;
        }

        requestCompare(dose, { announce: true });
    });

    saveButton.addEventListener('click', async () => {
        if (!authenticated) {
            saveStatus.textContent = '保存记录需要登录。';
            const link = document.createElement('a');
            link.href = loginUrl;
            link.textContent = '去登录';
            saveStatus.append(link, '，登录后回到本页重新检验一次就能保存。');
            showToast('warning', '请先登录', '登录后才能把结果写进实验记录。');
            return;
        }

        if (lastEvaluatedDose === null) {
            return;
        }

        const dose = lastEvaluatedDose;
        saveButton.disabled = true;
        saveButton.textContent = '保存中…';
        saveStatus.textContent = '';

        try {
            const response = await fetch(saveUrl, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'X-Requested-With': 'XMLHttpRequest',
                    'RequestVerificationToken': requestToken
                },
                body: JSON.stringify({
                    doseThreshold: dose,
                    durationSeconds: Math.round((performance.now() - startedAt) / 1000)
                })
            });

            if (response.status === 401) {
                saveButton.disabled = false;
                saveButton.textContent = '保存实验';
                saveStatus.textContent = '登录状态已过期，请重新登录后再保存。';
                return;
            }

            if (!response.ok) {
                throw new Error('save failed');
            }

            savedDoses.add(dose);
            saveButton.textContent = '已保存';
            saveButton.disabled = true;
            saveStatus.textContent = '已保存到实验记录。';
        } catch {
            saveButton.textContent = '保存实验';
            updateSaveState();
            showToast('warning', '保存没有成功，请稍后再试。');
        }
    });

    function matchesFilter(row) {
        if (activeFilter === 'all') {
            return true;
        }

        return activeFilter === 'pungent'
            ? row.dataset.pungent === '1'
            : row.dataset.pungent !== '1';
    }

    function renderTable() {
        let matched = 0;
        for (const row of rows) {
            const match = matchesFilter(row);
            if (match) {
                matched += 1;
            }
            row.hidden = !match || (!showAllRows && matched > pageSize);
        }

        const shown = showAllRows ? matched : Math.min(matched, pageSize);
        tableStatus.textContent = `显示 ${shown} 条，共 ${matched} 条符合条件。`;
        emptyRow.hidden = matched !== 0;

        if (matched > pageSize) {
            moreButton.hidden = false;
            moreButton.textContent = showAllRows ? `只看前 ${pageSize} 条` : `展开全部 ${matched} 条`;
        } else {
            moreButton.hidden = true;
        }
    }

    for (const button of filterButtons) {
        button.addEventListener('click', () => {
            activeFilter = button.dataset.tdFilter;
            showAllRows = false;
            for (const other of filterButtons) {
                other.setAttribute('aria-pressed', String(other === button));
            }
            renderTable();
        });
    }

    moreButton.addEventListener('click', () => {
        showAllRows = !showAllRows;
        renderTable();
    });

    drawAccuracyChart();
    renderTable();
})();
