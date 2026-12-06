(() => {
    const lab = document.querySelector('.fit-lab');
    const find = selector => lab.querySelector(selector);
    const samples = JSON.parse(document.getElementById('fit-samples').textContent);
    const chart = find('[data-fit-chart]');
    const grid = find('[data-fit-grid]');
    const points = find('[data-fit-points]');
    const clip = find('[data-fit-clip]');
    const slopeInput = find('#fit-slope');
    const interceptInput = find('#fit-intercept');
    const slopeValue = find('[data-fit-slope-value]');
    const interceptValue = find('[data-fit-intercept-value]');
    const manualLine = find('[data-fit-manual-line]');
    const manualEquation = find('[data-fit-equation]');
    const manualError = find('[data-fit-error]');
    const reset = find('[data-fit-reset]');
    const submit = find('[data-fit-submit]');
    const completion = find('[data-fit-completion]');
    const toastElement = find('[data-fit-toast]');
    const toastTitle = find('[data-fit-toast-title]');
    const toastDetail = find('[data-fit-toast-detail]');
    const toast = bootstrap.Toast.getOrCreateInstance(toastElement, { animation: false, delay: 5500 });
    const compare = find('[data-fit-compare]');
    const referenceLine = find('[data-fit-reference-line]');
    const referencePanel = find('#fit-reference');
    const referenceKey = find('[data-fit-reference-key]');
    const resetWindowMs = 5000;
    const passingMse = 50;
    const saveUrl = document.querySelector('[data-fit-save-url]')?.dataset.fitSaveUrl;
    const requestToken = document.querySelector('input[name="__RequestVerificationToken"]')?.value;
    const startedAt = performance.now();
    let resetDeadline = 0;
    let resetTimer;
    let recordSaved = false;

    const meanX = samples.reduce((sum, sample) => sum + sample.lower, 0) / samples.length;
    const meanY = samples.reduce((sum, sample) => sum + sample.upper, 0) / samples.length;
    const sumSquaredX = samples.reduce((sum, sample) => sum + (sample.lower - meanX) ** 2, 0);
    const sumCrossProducts = samples.reduce((sum, sample) => sum + (sample.lower - meanX) * (sample.upper - meanY), 0);
    const referenceSlope = sumSquaredX === 0 ? 0 : sumCrossProducts / sumSquaredX;
    const referenceIntercept = meanY - referenceSlope * meanX;
    const referenceError = mse(referenceSlope, referenceIntercept);
    const varianceY = samples.reduce((sum, sample) => sum + (sample.upper - meanY) ** 2, 0) / samples.length;
    const minX = Math.min(...samples.map(sample => sample.lower));
    const maxX = Math.max(...samples.map(sample => sample.lower));
    const xAxisMax = Math.ceil(maxX) + 2;
    const maxY = Math.max(...samples.map(sample => sample.upper));
    const tickNumber = new Intl.NumberFormat('zh-CN', { maximumFractionDigits: 3, useGrouping: false });
    let scaleX;
    let scaleY;

    const groups = new Map();
    for (const sample of samples) {
        const coordinates = [sample.lower, sample.upper].join(',');
        if (!groups.has(coordinates)) {
            groups.set(coordinates, { lower: sample.lower, upper: sample.upper, names: [] });
        }
        groups.get(coordinates).names.push(sample.name);
    }

    function mse(slope, intercept) {
        let squaredErrors = 0;
        for (const sample of samples) {
            const predicted = slope * sample.lower + intercept;
            squaredErrors += (sample.upper - predicted) ** 2;
        }
        return squaredErrors / samples.length;
    }

    function equation(slope, intercept, digits) {
        const sign = intercept < 0 ? '−' : '+';
        return `ŷ = ${slope.toFixed(digits)}x ${sign} ${Math.abs(intercept).toFixed(digits)}`;
    }

    function setAttributes(element, attributes) {
        for (const [name, value] of Object.entries(attributes)) {
            element.setAttribute(name, value);
        }
    }

    function appendSvg(parent, tag, attributes, label) {
        const element = document.createElementNS('http://www.w3.org/2000/svg', tag);
        setAttributes(element, attributes);
        if (label !== undefined) {
            element.textContent = label;
        }
        parent.append(element);
        return element;
    }

    function axisTicks(maxValue, targetCount) {
        const desiredStep = maxValue * 1.05 / targetCount;
        const magnitude = 10 ** Math.floor(Math.log10(desiredStep));
        const step = [1, 2, 2.5, 5, 10].find(value => value * magnitude >= desiredStep) * magnitude;
        const count = Math.ceil(maxValue * 1.05 / step);
        return Array.from({ length: count + 1 }, (_, index) => index * step);
    }

    function drawLine(line, slope, intercept) {
        setAttributes(line, {
            x1: scaleX(minX),
            y1: scaleY(slope * minX + intercept),
            x2: scaleX(maxX),
            y2: scaleY(slope * maxX + intercept)
        });
    }

    function updateManualFit() {
        const slope = slopeInput.valueAsNumber;
        const intercept = interceptInput.valueAsNumber;
        slopeValue.value = slope.toFixed(2);
        interceptValue.value = intercept.toFixed(2);
        manualEquation.textContent = equation(slope, intercept, 2);
        manualError.textContent = mse(slope, intercept).toFixed(3);
        if (scaleX) {
            drawLine(manualLine, slope, intercept);
        }
    }

    function drawChart() {
        const { width, height } = chart.getBoundingClientRect();
        if (width === 0 || height === 0) {
            return;
        }

        const left = 42;
        const right = width - 12;
        const top = 29;
        const bottom = height - 46;
        const xTicks = axisTicks(xAxisMax, width < 380 ? 4 : 7).filter(tick => tick <= xAxisMax);
        const yTicks = axisTicks(maxY, 5);
        scaleX = x => left + (right - left) * x / xAxisMax;
        scaleY = y => bottom - (bottom - top) * y / yTicks.at(-1);
        chart.setAttribute('viewBox', `0 0 ${width} ${height}`);
        setAttributes(clip, { x: left, y: top, width: right - left, height: bottom - top });
        grid.replaceChildren();
        points.replaceChildren();

        for (const x of xTicks) {
            const px = scaleX(x);
            appendSvg(grid, 'line', { x1: px, y1: top, x2: px, y2: bottom });
            appendSvg(grid, 'text', { x: px, y: bottom + 19, 'text-anchor': 'middle' }, tickNumber.format(x));
        }

        for (const y of yTicks) {
            const py = scaleY(y);
            appendSvg(grid, 'line', { x1: left, y1: py, x2: right, y2: py });
            appendSvg(grid, 'text', { x: left - 8, y: py, 'dy': '.34em', 'text-anchor': 'end' }, tickNumber.format(y));
        }

        appendSvg(grid, 'line', { x1: right, y1: top, x2: right, y2: bottom });
        appendSvg(grid, 'line', { x1: left, y1: top, x2: left, y2: bottom, class: 'fit-axis' });
        appendSvg(grid, 'line', { x1: left, y1: bottom, x2: right, y2: bottom, class: 'fit-axis' });
        appendSvg(grid, 'text', { x: left, y: 15, class: 'fit-axis-label' }, '剂量上限（g）');
        appendSvg(grid, 'text', { x: (left + right) / 2, y: height - 4, 'text-anchor': 'middle', class: 'fit-axis-label' }, '剂量下限（g）');

        for (const group of groups.values()) {
            const point = appendSvg(points, 'circle', {
                cx: scaleX(group.lower),
                cy: scaleY(group.upper),
                r: Math.min(10, 4.5 + Math.log2(group.names.length))
            });
            const names = group.names.length === 1 ? group.names[0] : `${group.names[0]}等 ${group.names.length} 条`;
            appendSvg(point, 'title', {}, `${names}　${group.lower}–${group.upper} g`);
        }
        drawLine(referenceLine, referenceSlope, referenceIntercept);
        updateManualFit();
    }

    function showReference(visible) {
        compare.setAttribute('aria-expanded', String(visible));
        compare.textContent = visible ? '隐藏最小二乘线' : '显示最小二乘线';
        referenceLine.toggleAttribute('hidden', !visible);
        referencePanel.classList.toggle('is-visible', visible);
        referencePanel.setAttribute('aria-hidden', String(!visible));
        referenceKey.setAttribute('aria-hidden', String(!visible));
    }

    function showToast(tone, title, detail = '') {
        toastElement.dataset.tone = tone;
        toastTitle.textContent = title;
        toastDetail.textContent = detail;
        toastDetail.hidden = !detail;
        toast.show();
    }

    function submitFit() {
        const slope = slopeInput.valueAsNumber;
        const intercept = interceptInput.valueAsNumber;
        if (slope === Number(slopeInput.defaultValue) && intercept === Number(interceptInput.defaultValue)) {
            showToast('info', '请先进行拟合操作');
            return;
        }

        if (mse(slope, intercept) > passingMse) {
            showToast('warning', '小芳：“或许拟合结果可以再好一点？”', '请继续调整滑块达到更好的拟合效果');
            return;
        }

        completion.hidden = false;
        showToast('success', '实验成功');
        void saveRecord(slope, intercept);
    }

    async function saveRecord(slope, intercept) {
        if (!saveUrl || recordSaved) {
            return;
        }

        recordSaved = true;
        try {
            const response = await fetch(saveUrl, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'X-Requested-With': 'XMLHttpRequest',
                    'RequestVerificationToken': requestToken
                },
                body: JSON.stringify({
                    slope,
                    intercept,
                    durationSeconds: Math.round((performance.now() - startedAt) / 1000)
                })
            });

            if (response.status === 401) {
                recordSaved = false;
                showToast('success', '实验成功', '登录后可保存本次结果');
                return;
            }

            if (!response.ok) {
                throw new Error('save failed');
            }

            showToast('success', '实验成功', '已保存到实验记录');
        } catch {
            recordSaved = false;
            showToast('success', '实验成功', '记录保存失败，请稍后再试');
        }
    }

    function cancelResetConfirmation() {
        resetDeadline = 0;
        window.clearTimeout(resetTimer);
        reset.textContent = '重置';
        reset.classList.remove('is-confirming');
    }

    function resetFit() {
        const now = performance.now();
        if (now >= resetDeadline) {
            window.clearTimeout(resetTimer);
            resetDeadline = now + resetWindowMs;
            resetTimer = window.setTimeout(cancelResetConfirmation, resetWindowMs);
            reset.textContent = '确认重置';
            reset.classList.add('is-confirming');
            return;
        }

        cancelResetConfirmation();
        slopeInput.value = slopeInput.defaultValue;
        interceptInput.value = interceptInput.defaultValue;
        showReference(false);
        completion.hidden = true;
        toast.hide();
        updateManualFit();
    }

    find('[data-fit-reference-equation]').textContent = equation(referenceSlope, referenceIntercept, 3);
    find('[data-fit-reference-error]').textContent = referenceError.toFixed(3);
    find('[data-fit-r-squared]').textContent = varianceY === 0 ? '—' : (1 - referenceError / varianceY).toFixed(3);

    slopeInput.addEventListener('input', updateManualFit);
    interceptInput.addEventListener('input', updateManualFit);
    compare.addEventListener('click', () => showReference(!referencePanel.classList.contains('is-visible')));
    reset.addEventListener('click', resetFit);
    submit.addEventListener('click', submitFit);

    updateManualFit();
    new ResizeObserver(drawChart).observe(chart);
})();
