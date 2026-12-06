(function () {
    'use strict';

    var loginUrl = '/Auth/Login';
    var toggleUrl = '/Bookmark/Toggle';

    function findStatus(button) {
        var container = button.closest('[data-experiment-actions]');
        return container ? container.querySelector('[data-bookmark-status]') : null;
    }

    function announce(button, message) {
        var status = findStatus(button);
        if (status) {
            status.textContent = message;
        }
    }

    function readToken() {
        var input = document.querySelector('input[name="__RequestVerificationToken"]');
        return input ? input.value : '';
    }

    function redirectToLogin() {
        var returnUrl = window.location.pathname + window.location.search;
        window.location.assign(loginUrl + '?ReturnUrl=' + encodeURIComponent(returnUrl));
    }

    function applyState(button, bookmarked) {
        button.setAttribute('aria-pressed', bookmarked ? 'true' : 'false');
        var label = button.querySelector('[data-bookmark-label]');
        if (label) {
            label.textContent = bookmarked ? '已收藏' : '收藏';
        }
    }

    document.addEventListener('click', function (event) {
        var button = event.target.closest('[data-bookmark-toggle]');
        if (!button) {
            return;
        }

        event.preventDefault();

        if (button.dataset.authenticated === 'false') {
            redirectToLogin();
            return;
        }

        if (button.disabled) {
            return;
        }

        var experimentId = button.dataset.experimentId;
        if (!experimentId) {
            return;
        }

        button.disabled = true;
        button.setAttribute('aria-busy', 'true');

        fetch(toggleUrl, {
            method: 'POST',
            credentials: 'same-origin',
            headers: {
                'Content-Type': 'application/x-www-form-urlencoded; charset=UTF-8',
                'X-Requested-With': 'XMLHttpRequest',
                'RequestVerificationToken': readToken()
            },
            body: new URLSearchParams({ experimentId: experimentId }).toString()
        })
            .then(function (response) {
                if (response.status === 401) {
                    redirectToLogin();
                    return null;
                }

                if (!response.ok) {
                    throw new Error('收藏操作没有成功，请稍后再试。');
                }

                return response.json();
            })
            .then(function (data) {
                if (!data) {
                    return;
                }

                if (data.ok !== true) {
                    throw new Error(data.message || '收藏操作没有成功，请稍后再试。');
                }

                applyState(button, data.bookmarked === true);
                announce(button, data.bookmarked === true ? '已加入收藏。' : '已取消收藏。');
            })
            .catch(function (error) {
                announce(button, error && error.message ? error.message : '收藏操作没有成功，请稍后再试。');
            })
            .finally(function () {
                button.disabled = false;
                button.removeAttribute('aria-busy');
            });
    });
})();
