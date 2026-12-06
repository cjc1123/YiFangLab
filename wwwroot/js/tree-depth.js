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
    const doseHint = find('[data-td-dose-hint]');
    const preview = find('[data-td-preview]');
    const ruleLte = find('[data-td-rule-lte]');
    const ruleGt = find('[data-td-rule-gt]');
    const flowLow = find('[data-td-flow-low]');
    const flowHigh = find('[data-td-flow-high]');
    const quick = find('[data-td-quick]');
    const addButton = find('[data-td-add]');
    const tree = find('[data-td-tree]');
    const treeDesc = find('[data-td-tree-desc]');
    const treeDose = find('[data-td-tree-dose]');
    const treeCaptionLow = find('[data-td-tree-caption-low]');
    const treeCaptionHigh = find('[data-td-tree-caption-high]');
    const treeCountLow = find('[data-td-tree-count-low]');
    const treeCountHigh = find('[data-td-tree-count-high]');
    const mixLowPungent = find('[data-td-mix-low-pungent]');
    const mixLowNot = find('[data-td-mix-low-not]');
    const mixHighPungent = find('[data-td-mix-high-pungent]');
    const mixHighNot = find('[data-td-mix-high-not]');
    const mixRightPungent = find('[data-td-mix-right-pungent]');
    const mixRightNot = find('[data-td-mix-right-not]');
    const compare = find('[data-td-compare]');
    const barSingle = find('[data-td-bar-single]');
    const barDouble = find('[data-td-bar-double]');
    const barGhost = find('[data-td-bar-ghost]');
    const singleValue = find('[data-td-single-accuracy]');
    const doubleValue = find('[data-td-double-accuracy]');
    const diffLine = find('[data-td-diff]');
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

    const uppersElement = document.getElementById('td-left-uppers');
    const uppers = uppersElement ? JSON.parse(uppersElement.textContent) : [];
    const leftCount = uppers.length;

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
    let announcePending = false;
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

    function countUppersAtMost(dose) {
        let low = 0;
        let high = uppers.length;
        while (low < high) {
            const middle = (low + high) >> 1;
            if (uppers[middle] <= dose + 1e-9) {
                low = middle + 1;
            } else {
                high = middle;
            }
        }
        return low;
    }

    function updatePreview() {
        const dose = Number(slider.value);
        const low = countUppersAtMost(dose);
        const high = leftCount - low;

        output.textContent = `${doseText(dose)} g`;
        slider.setAttribute('aria-valuetext', `${doseText(dose)} 克`);
        slider.style.setProperty('--td-fill', `${((dose - 1) / 19 * 100).toFixed(3)}%`);
        ruleLte.textContent = `≤ ${doseText(dose)} g`;
        ruleGt.textContent = `> ${doseText(dose)} g`;
        flowLow.textContent = String(low);
        flowHigh.textContent = String(high);
        treeDose.textContent = doseText(dose);
        treeCaptionLow.textContent = `剂量 ≤ ${doseText(dose)} g`;
        treeCaptionHigh.textContent = `剂量 > ${doseText(dose)} g`;
        treeCountLow.textContent = String(low);
        treeCountHigh.textContent = String(high);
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
            saveButton.textContent = saved ? '已保存' : '保存记录';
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
            conclusionTitle.textContent = '两层没有明显提升';
            conclusionDetail.textContent =
                `多问了一句剂量，准确率只变了 ${ppText(data.diff)} 个百分点，基本可以当作没变。`;
        } else if (data.band === 2) {
            const extra = data.double.fp - data.single.fp;
            conclusionTitle.textContent = '两层反而更低';
            conclusionDetail.textContent =
                `这个剂量阈值把 ${extra} 条非辛味药材划到了辛味一边，准确率比一层低 ${ppText(data.diff)} 个百分点。把阈值往左拖，看最好能到多少。`;
        } else {
            conclusionTitle.textContent = '两层比全判非辛味还低';
            conclusionDetail.textContent =
                `准确率 ${pct(data.double.accuracy)} 已经低于 ${pct(baseline)} 的基线：这一层划过去的非辛味药材比辛味药材多得多。把阈值往左拖回去。`;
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
        tree.classList.add('is-deep');

        applyMix(mixLowPungent, mixLowNot, data.leaves.low, false);
        applyMix(mixHighPungent, mixHighNot, data.leaves.high, true);
        applyMix(mixRightPungent, mixRightNot, data.leaves.right, false);

        barSingle.style.setProperty('--td-value', pct(data.single.accuracy));
        barDouble.style.setProperty('--td-value', pct(data.double.accuracy));
        barGhost.style.setProperty('--td-value', pct(data.single.accuracy));
        singleValue.textContent = pct(data.single.accuracy);
        doubleValue.textContent = pct(data.double.accuracy);
        diffLine.textContent = diffSentence(data.diff);

        applyConclusion(data);

        quick.textContent = `两层 ${pct(data.double.accuracy)}，${diffSentence(data.diff)}。`;
        quick.hidden = false;

        treeDesc.textContent =
            `两层树：四气评分大于 0.25 判为辛味，共 ${data.leaves.right.count} 条；` +
            `其余 ${data.leaves.low.count + data.leaves.high.count} 条里，` +
            `剂量上限不超过 ${doseText(data.doseThreshold)} 克的 ${data.leaves.low.count} 条改判为辛味，` +
            `另外 ${data.leaves.high.count} 条仍判为非辛味。`;

        preview.hidden = false;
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

            if (options.announce || announcePending) {
                announcePending = false;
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
                    quick.textContent =
                        `两层 ${pct(lastResult.double.accuracy)}，${diffSentence(lastResult.diff)}。`;
                }
            }
            return null;
        } finally {
            if (sequence === requestSequence) {
                setRecalculating(false);
            }
        }
    }

    addButton.addEventListener('click', async () => {
        if (added) {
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
        doseHint.textContent = `第二层只在“非辛味”的 ${leftCount} 条记录里再分一次。拖动滑块，换一个剂量阈值。`;
        updatePreview();

        const stepTwo = find('[data-td-step="2"]');
        if (stepTwo) {
            stepTwo.classList.remove('is-current');
            stepTwo.classList.add('is-done');
            stepTwo.removeAttribute('aria-current');
        }

        addButton.textContent = '已加一层';
        addButton.disabled = true;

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
        quick.hidden = false;
        quick.textContent = '正在重算…';
        updateSaveState();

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
        if (lastResult && Math.abs(lastResult.doseThreshold - dose) < 1e-9) {
            announceResult(lastResult);
            return;
        }

        announcePending = true;
        window.clearTimeout(debounceTimer);

        if (!recalculating) {
            requestCompare(dose, { announce: true });
        }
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
                saveButton.textContent = '保存记录';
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
            saveButton.textContent = '保存记录';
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

    renderTable();
})();
