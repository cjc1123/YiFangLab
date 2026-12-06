(function () {
    'use strict';

    var form = document.querySelector('[data-search-form]');
    var input = document.getElementById('search-q');
    var suggestList = document.getElementById('search-suggest');
    var status = document.getElementById('search-status');
    var results = document.getElementById('search-results');

    if (!form || !input || !suggestList || !status || !results) {
        return;
    }

    var suggestUrl = form.dataset.suggestUrl;
    var resultsUrl = form.dataset.resultsUrl;
    var searchPage = form.dataset.searchPage;
    var submitButton = form.querySelector('button[type="submit"]');
    var timer = 0;
    var requestSeq = 0;

    function setStatus(message, isError) {
        status.textContent = message || '';
        status.classList.toggle('is-error', !!isError);
        status.setAttribute('role', isError ? 'alert' : 'status');
    }

    function clearSuggestions() {
        suggestList.replaceChildren();
    }

    function renderSuggestions(items) {
        clearSuggestions();
        items.forEach(function (item) {
            var li = document.createElement('li');
            var link = document.createElement('a');
            link.href = item.url || '#';
            link.textContent = item.title || '';

            var kind = document.createElement('span');
            kind.className = 'ui-suggest-kind';
            kind.textContent = item.kind || '';

            link.appendChild(kind);
            li.appendChild(link);
            suggestList.appendChild(li);
        });
    }

    function requestSuggestions(query) {
        var seq = ++requestSeq;
        fetch(suggestUrl + '?q=' + encodeURIComponent(query), {
            credentials: 'same-origin',
            headers: { 'X-Requested-With': 'XMLHttpRequest' }
        })
            .then(function (response) {
                return response.ok ? response.json() : null;
            })
            .then(function (data) {
                if (seq !== requestSeq || input.value.trim() !== query) {
                    return;
                }

                var items = data && Array.isArray(data.items) ? data.items : [];
                renderSuggestions(items);
                if (items.length > 0) {
                    setStatus('有 ' + items.length + ' 条标题建议，按回车查看完整结果。');
                } else {
                    setStatus('');
                }
            })
            .catch(function () {
                if (seq === requestSeq) {
                    clearSuggestions();
                }
            });
    }

    input.addEventListener('input', function () {
        var query = input.value.trim();
        window.clearTimeout(timer);

        if (query.length === 0) {
            requestSeq++;
            clearSuggestions();
            setStatus('');
            return;
        }

        timer = window.setTimeout(function () {
            requestSuggestions(query);
        }, 250);
    });

    form.addEventListener('submit', function (event) {
        var query = input.value.trim();
        if (query.length === 0 || !resultsUrl || !searchPage) {
            return;
        }

        event.preventDefault();
        window.clearTimeout(timer);
        requestSeq++;
        clearSuggestions();
        setStatus('正在搜索「' + query + '」…');
        results.setAttribute('aria-busy', 'true');

        if (submitButton) {
            submitButton.disabled = true;
            submitButton.setAttribute('aria-busy', 'true');
            submitButton.textContent = '处理中…';
        }

        fetch(resultsUrl + '?q=' + encodeURIComponent(query), {
            credentials: 'same-origin',
            headers: { 'X-Requested-With': 'XMLHttpRequest' }
        })
            .then(function (response) {
                if (!response.ok) {
                    throw new Error('搜索没有成功');
                }

                return response.text();
            })
            .then(function (html) {
                results.innerHTML = html;
                setStatus('已显示「' + query + '」的搜索结果。');

                if (window.history && window.history.replaceState) {
                    window.history.replaceState(null, '', searchPage + '?q=' + encodeURIComponent(query));
                }
            })
            .catch(function () {
                setStatus('搜索没有成功，请稍后再试。', true);
                form.submit();
            })
            .finally(function () {
                results.setAttribute('aria-busy', 'false');
                if (submitButton) {
                    submitButton.disabled = false;
                    submitButton.removeAttribute('aria-busy');
                    submitButton.textContent = '搜索';
                }
            });
    });
})();
