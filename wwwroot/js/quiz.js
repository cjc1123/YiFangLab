(() => {
    'use strict';

    const form = document.querySelector('[data-quiz-form]');
    if (!form) {
        return;
    }

    const button = form.querySelector('button[type="submit"]');
    const status = document.querySelector('[data-quiz-status]');
    const resultLink = document.querySelector('[data-quiz-result-link]');
    const resultHrefTemplate = resultLink ? resultLink.getAttribute('href') || '' : '';
    const cards = [...document.querySelectorAll('[data-question-id]')];
    const originalButtonText = button ? button.textContent : '';

    const setStatus = (message, isError) => {
        if (!status) {
            return;
        }

        status.textContent = message || '';
        status.classList.toggle('is-error', Boolean(isError));
        status.setAttribute('role', isError ? 'alert' : 'status');
    };

    const findAnswer = questionId => form.querySelector(`input[name="Q${questionId}"]:checked`);

    const markQuestion = question => {
        const card = cards.find(item => item.dataset.questionId === String(question.id));
        if (!card) {
            return;
        }

        const badge = card.querySelector('[data-quiz-badge]');
        if (badge) {
            badge.hidden = false;
            badge.textContent = question.isCorrect ? '答对' : '答错';
            badge.classList.toggle('is-danger', !question.isCorrect);
        }

        const explanation = card.querySelector('[data-quiz-explanation]');
        if (explanation) {
            const letter = String.fromCharCode(65 + question.correct);
            explanation.hidden = false;
            explanation.textContent = `正确答案是 ${letter}。${question.explanation}`;
        }

        card.querySelectorAll('.ui-option').forEach(option => {
            const input = option.querySelector('input[type="radio"]');
            if (!input) {
                return;
            }

            const value = Number.parseInt(input.value, 10);
            option.classList.remove('is-correct', 'is-wrong');

            if (value === question.correct) {
                option.classList.add('is-correct');
            } else if (value === question.selected && !question.isCorrect) {
                option.classList.add('is-wrong');
            }
        });
    };

    form.addEventListener('submit', event => {
        event.preventDefault();

        const missing = cards.filter(card => !findAnswer(card.dataset.questionId));
        if (missing.length > 0) {
            setStatus(`还有 ${missing.length} 道题没有选择答案。`, true);
            return;
        }

        if (button) {
            button.disabled = true;
            button.setAttribute('aria-busy', 'true');
            button.textContent = '处理中…';
        }

        setStatus('正在提交…', false);

        fetch(form.action, {
            method: 'POST',
            body: new FormData(form),
            headers: { 'X-Requested-With': 'XMLHttpRequest' },
            credentials: 'same-origin'
        })
            .then(response => {
                if (response.status === 401) {
                    const returnUrl = window.location.pathname + window.location.search;
                    window.location.assign('/Auth/Login?ReturnUrl=' + encodeURIComponent(returnUrl));
                    return null;
                }

                return response.json()
                    .then(payload => ({ ok: response.ok, payload }))
                    .catch(() => ({ ok: false, payload: { message: '服务器返回了无法解析的内容。' } }));
            })
            .then(result => {
                if (!result) {
                    return;
                }

                if (!result.ok || !result.payload || result.payload.ok === false) {
                    setStatus(result.payload?.message || '提交失败，请稍后再试。', true);
                    return;
                }

                const payload = result.payload;
                payload.questions.forEach(question => markQuestion(question));
                setStatus(payload.message || '已提交。', false);

                if (resultLink && payload.attemptId) {
                    resultLink.setAttribute(
                        'href',
                        resultHrefTemplate.replace(/0$/, '') + String(payload.attemptId));
                    resultLink.hidden = false;
                }
            })
            .catch(() => setStatus('网络不稳定，提交没有完成，请再试一次。', true))
            .finally(() => {
                if (button) {
                    button.disabled = false;
                    button.removeAttribute('aria-busy');
                    button.textContent = originalButtonText || '提交答案';
                }
            });
    });
})();
