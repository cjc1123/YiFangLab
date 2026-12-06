(() => {
    'use strict';

    const body = document.querySelector('[data-feedback-body]');
    const counter = document.querySelector('[data-feedback-count]');
    if (!body || !counter) {
        return;
    }

    const update = () => {
        counter.textContent = String(body.value.length);
    };

    body.addEventListener('input', update);
    update();
})();
