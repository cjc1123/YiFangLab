(() => {
    const lab = document.querySelector('.fit-lab');
    const find = selector => lab.querySelector(selector);
    const train = JSON.parse(document.getElementById('tt-train-samples').textContent);
    const test = JSON.parse(document.getElementById('tt-test-samples').textContent);
    const chart = find('[data-tt-chart]');
    const grid = find('[data-tt-grid]');
    const trainPoints = find('[data-tt-train-points]');
    const testPoints = find('[data-tt-test-points]');
    const clip = find('[data-tt-clip]');
    const line = find('[data-tt-line]');
    const lineKey = find('[data-tt-line-key]');
    const testKey = find('[data-tt-test-key]');
    const fitResult = find('[data-tt-fit-result]');
    const equationLabel = find('[data-tt-equation]');
    const trainMseLabel = find('[data-tt-train-mse]');
    const testMseBlock = find('[data-tt-test-mse-block]');
    const testMseLabel = find('[data-tt-test-mse]');
    const hint = find('[data-tt-hint]');
    const action = find('[data-tt-action]');
    const completion = find('[data-tt-completion]');
    const trainMseFinal = find('[data-tt-train-mse-final]');
    const testMseFinal = find('[data-tt-test-mse-final]');
    const toastElement = find('[data-tt-toast]');
    const toastTitle = find('[data-tt-toast-title]');
    const toastDetail = find('[data-tt-toast-detail]');
    const toast = bootstrap.Toast.getOrCreateInstance(toastElement, { animation: false, delay: 5500 });

    // 0 = 开始，1 = 拟合完成，2 = 检验完成
    let stage = 0;

    // 最小二乘法只用训练集求直线——测试集不参与拟合。
    const meanX = train.reduce((sum, sample) => sum + sample.lower, 0) / train.length;
    const meanY = train.reduce((sum, sample) => sum + sample.upper, 0) / train.length;
    const sumSquaredX = train.reduce((sum, sample) => sum + (sample.lower - meanX) ** 2, 0);
    const sumCrossProducts = train.reduce((sum, sample) => sum + (sample.lower - meanX) * (sample.upper - meanY), 0);
    const slope = sumSquaredX === 0 ? 0 : sumCrossProducts / sumSquaredX;
    const intercept = meanY - slope * meanX;
    const trainMse = mse(train, slope, intercept);
    const testMse = mse(test, slope, intercept);

    // 坐标域用全部记录计算：三个阶段坐标轴完全一致，方便前后对照。
    const all = train.concat(test);
    const minX = Math.min(...all.map(sample => sample.lower));
    const maxX = Math.max(...all.map(sample => sample.lower));
    const maxY = Math.max(...all.map(sample => sample.upper));
    const xAxisMax = 32; // 与第 1 关保持一致
    const tickNumber = new Intl.NumberFormat('zh-CN', { maximumFractionDigits: 3, useGrouping: false });
    let scaleX;
    let scaleY;

    function groupSamples(samples) {
        const groups = new Map();
        for (const sample of samples) {
            const coordinates = [sample.lower, sample.upper].join(',');
            if (!groups.has(coordinates)) {
                groups.set(coordinates, { lower: sample.lower, upper: sample.upper, names: [] });
            }
            groups.get(coordinates).names.push(sample.name);
        }
        return groups;
    }

    const trainGroups = groupSamples(train);
    const testGroups = groupSamples(test);

    function mse(samples, a, b) {
        let squaredErrors = 0;
        for (const sample of samples) {
            const predicted = a * sample.lower + b;
            squaredErrors += (sample.upper - predicted) ** 2;
        }
        return squaredErrors / samples.length;
    }

    function equation(a, b, digits) {
        const sign = b < 0 ? '−' : '+';
        return `ŷ = ${a.toFixed(digits)}x ${sign} ${Math.abs(b).toFixed(digits)}`;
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

    function drawLine() {
        setAttributes(line, {
            x1: scaleX(minX),
            y1: scaleY(slope * minX + intercept),
            x2: scaleX(maxX),
            y2: scaleY(slope * maxX + intercept)
        });
    }

    function drawPoints(parent, groups, isTest) {
        for (const group of groups.values()) {
            const point = appendSvg(parent, 'circle', {
                cx: scaleX(group.lower),
                cy: scaleY(group.upper),
                r: Math.min(10, 4.5 + Math.log2(group.names.length)),
                class: isTest ? 'fit-test-point' : 'fit-train-point'
            });
            const names = group.names.length === 1 ? group.names[0] : `${group.names[0]}等 ${group.names.length} 条`;
            const groupLabel = isTest ? '测试' : '训练';
            appendSvg(point, 'title', {}, `${names}（${groupLabel}）　${group.lower}–${group.upper} g`);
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
        trainPoints.replaceChildren();
        testPoints.replaceChildren();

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

        drawPoints(trainPoints, trainGroups, false);
        if (stage >= 2) {
            drawPoints(testPoints, testGroups, true);
        }
        if (stage >= 1) {
            drawLine();
        }
    }

    function showToast(tone, title, detail = '') {
        toastElement.dataset.tone = tone;
        toastTitle.textContent = title;
        toastDetail.textContent = detail;
        toastDetail.hidden = !detail;
        toast.show();
    }

    function fitTrainSet() {
        stage = 1;
        fitResult.hidden = false;
        equationLabel.textContent = equation(slope, intercept, 3);
        trainMseLabel.textContent = trainMse.toFixed(3);
        // SVG 元素没有 HTML 的 hidden 属性（.hidden = false 不会移除特性），必须用 DOM 方法。
        line.removeAttribute('hidden');
        lineKey.setAttribute('aria-hidden', 'false');
        action.textContent = '检验测试集';
        drawChart();
    }

    function checkTestSet() {
        stage = 2;
        testMseBlock.hidden = false;
        testMseLabel.textContent = testMse.toFixed(3);
        testKey.setAttribute('aria-hidden', 'false');
        hint.textContent = '直线没有变，改变的是用来计算误差的那批记录。对比两组 MSE，再看看两组散点的分布。';
        trainMseFinal.textContent = trainMse.toFixed(3);
        testMseFinal.textContent = testMse.toFixed(3);
        completion.hidden = false;
        action.textContent = '已完成';
        action.disabled = true;
        drawChart();
        showToast('success', '实验完成');
    }

    action.addEventListener('click', () => {
        if (stage === 0) {
            fitTrainSet();
        } else if (stage === 1) {
            checkTestSet();
        }
    });

    new ResizeObserver(drawChart).observe(chart);
})();
