function bindExperimentSave(completion) {
    const actions = completion.querySelector('[data-experiment-save]');
    const button = actions.querySelector('[data-save-button]');
    const message = actions.querySelector('[data-save-message]');
    const login = actions.querySelector('[data-save-login]');
    const token = actions.querySelector('input[name="__RequestVerificationToken"]').value;
    const startedAt = performance.now();
    const saved = new Set();
    let resultKey = null;
    let stale = false;
    let saving = false;

    function updateButton() {
        const alreadySaved = saved.has(resultKey);
        button.disabled = !resultKey || stale || saving || alreadySaved;
        button.textContent = saving ? '保存中…' : alreadySaved && !stale ? '已保存' : '保存实验';
    }

    function setResult(result, outdated = false) {
        const key = result ? JSON.stringify(result) : null;
        if (key !== resultKey || outdated !== stale) {
            message.textContent = outdated ? '参数已变化，请重新提交后保存。' : '';
            login.hidden = true;
        }
        resultKey = key;
        stale = outdated;
        updateButton();
    }

    button.addEventListener('click', async () => {
        if (button.disabled) return;
        if (actions.dataset.authenticated !== 'true') {
            message.textContent = '请先登录，返回后重新完成实验即可保存。';
            login.hidden = false;
            return;
        }

        const key = resultKey;
        saving = true;
        message.textContent = '';
        login.hidden = true;
        updateButton();

        try {
            const response = await fetch(actions.dataset.saveUrl, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'X-Requested-With': 'XMLHttpRequest',
                    'RequestVerificationToken': token
                },
                body: JSON.stringify({
                    ...JSON.parse(key),
                    durationSeconds: Math.round((performance.now() - startedAt) / 1000)
                })
            });
            if (response.status === 401) {
                if (key === resultKey && !stale) {
                    message.textContent = '登录状态已过期，请重新登录后保存。';
                    login.hidden = false;
                }
                return;
            }
            if (!response.ok || !(await response.json()).ok) {
                throw new Error('Save failed');
            }

            saved.add(key);
            if (key === resultKey && !stale) {
                message.textContent = '已保存到实验记录。';
            }
        } catch {
            if (key === resultKey && !stale) {
                message.textContent = '保存没有成功，请稍后再试。';
            }
        } finally {
            saving = false;
            updateButton();
        }
    });

    updateButton();
    return setResult;
}
