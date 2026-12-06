(function () {
    'use strict';

    var loginUrl = '/Auth/Login';

    function findStatus() {
        return document.querySelector('[data-comment-status]');
    }

    function setStatus(message, isError) {
        var status = findStatus();
        if (!status) {
            return;
        }

        status.textContent = message || '';
        status.classList.toggle('is-error', !!isError);
        status.setAttribute('role', isError ? 'alert' : 'status');
    }

    function readToken(form) {
        var input = form ? form.querySelector('input[name="__RequestVerificationToken"]') : null;
        return input ? input.value : '';
    }

    function currentReturnUrl() {
        return window.location.pathname + window.location.search;
    }

    function redirectToLogin() {
        window.location.assign(loginUrl + '?ReturnUrl=' + encodeURIComponent(currentReturnUrl()));
    }

    function closeReplyForm(form) {
        if (!form) {
            return;
        }

        form.setAttribute('hidden', '');
        var item = form.closest('[data-comment-item]');
        var toggle = item ? item.querySelector('[data-reply-toggle]') : null;
        if (toggle) {
            toggle.setAttribute('aria-expanded', 'false');
        }
    }

    function updateThreadCount() {
        var counters = document.querySelectorAll('[data-thread-count]');
        counters.forEach(function (counter) {
            var value = parseInt(counter.dataset.count || counter.textContent, 10);
            if (isNaN(value)) {
                return;
            }

            value += 1;
            counter.dataset.count = String(value);
            counter.textContent = String(value);
        });
    }

    function createReplyNode(data, token) {
        var item = document.createElement('li');
        item.id = 'comment-' + data.id;
        item.setAttribute('data-comment-item', '');
        item.setAttribute('data-comment-id', String(data.id));

        var head = document.createElement('div');
        head.className = 'community-item-head';

        var author = document.createElement('span');
        author.className = 'community-author';

        var avatar = document.createElement('img');
        avatar.className = 'community-avatar';
        avatar.src = data.avatarUrl || '';
        avatar.width = 32;
        avatar.height = 32;
        avatar.alt = '';

        var name = document.createElement('span');
        name.className = 'community-author-name';
        name.textContent = data.author || '';

        author.appendChild(avatar);
        author.appendChild(name);

        var meta = document.createElement('span');
        meta.className = 'community-item-meta';

        var time = document.createElement('time');
        time.setAttribute('datetime', data.createdAt || '');
        time.textContent = data.createdAtText || '';
        meta.appendChild(time);

        head.appendChild(author);
        head.appendChild(meta);

        var body = document.createElement('p');
        body.className = 'community-item-body';
        body.textContent = data.body || '';

        var actions = document.createElement('div');
        actions.className = 'community-actions';

        if (data.editUrl) {
            var edit = document.createElement('a');
            edit.href = data.editUrl;
            edit.textContent = '编辑';
            actions.appendChild(edit);
        }

        if (data.deleteUrl) {
            var deleteForm = document.createElement('form');
            deleteForm.method = 'post';
            deleteForm.action = data.deleteUrl;

            var tokenInput = document.createElement('input');
            tokenInput.type = 'hidden';
            tokenInput.name = '__RequestVerificationToken';
            tokenInput.value = token;
            deleteForm.appendChild(tokenInput);

            var returnInput = document.createElement('input');
            returnInput.type = 'hidden';
            returnInput.name = 'returnUrl';
            returnInput.value = currentReturnUrl();
            deleteForm.appendChild(returnInput);

            var deleteButton = document.createElement('button');
            deleteButton.type = 'submit';
            deleteButton.className = 'community-link-button';
            deleteButton.setAttribute('data-delete-submit', '');
            deleteButton.textContent = '删除';
            deleteForm.appendChild(deleteButton);

            actions.appendChild(deleteForm);
        }

        item.appendChild(head);
        item.appendChild(body);
        if (actions.childElementCount > 0) {
            item.appendChild(actions);
        }

        return item;
    }

    document.addEventListener('click', function (event) {
        var toggle = event.target.closest('[data-reply-toggle]');
        if (toggle) {
            var item = toggle.closest('[data-comment-item]');
            var form = item ? item.querySelector('[data-reply-form]') : null;
            if (!form) {
                return;
            }

            var willOpen = form.hasAttribute('hidden');
            if (willOpen) {
                form.removeAttribute('hidden');
            } else {
                form.setAttribute('hidden', '');
            }

            toggle.setAttribute('aria-expanded', willOpen ? 'true' : 'false');
            if (willOpen) {
                var textarea = form.querySelector('textarea');
                if (textarea) {
                    textarea.focus();
                }
            }

            return;
        }

        var cancel = event.target.closest('[data-reply-cancel]');
        if (cancel) {
            var cancelForm = cancel.closest('[data-reply-form]');
            var cancelItem = cancelForm ? cancelForm.closest('[data-comment-item]') : null;
            closeReplyForm(cancelForm);
            var cancelToggle = cancelItem ? cancelItem.querySelector('[data-reply-toggle]') : null;
            if (cancelToggle) {
                cancelToggle.focus();
            }

            return;
        }

        var deleteButton = event.target.closest('[data-delete-submit]');
        if (deleteButton) {
            // 两步确认：第一次点击只改文案，5 秒内再点才真正提交。
            if (deleteButton.dataset.confirmed === 'true') {
                return;
            }

            event.preventDefault();
            deleteButton.dataset.confirmed = 'true';
            deleteButton.textContent = '确认删除';
            deleteButton.classList.add('is-danger');

            window.setTimeout(function () {
                deleteButton.dataset.confirmed = 'false';
                deleteButton.textContent = '删除';
                deleteButton.classList.remove('is-danger');
            }, 5000);
        }
    });

    document.addEventListener('submit', function (event) {
        var form = event.target.closest('[data-reply-form]');
        if (!form) {
            return;
        }

        event.preventDefault();

        var textarea = form.querySelector('textarea[name="body"]');
        var body = textarea ? textarea.value.trim() : '';
        var parentId = form.dataset.parentId;

        if (!parentId) {
            return;
        }

        if (!body) {
            setStatus('请先写点内容再回复。', true);
            if (textarea) {
                textarea.focus();
            }

            return;
        }

        if (body.length > 2000) {
            setStatus('回复最多 2000 字。', true);
            if (textarea) {
                textarea.focus();
            }

            return;
        }

        var submitButton = form.querySelector('button[type="submit"]');
        var originalText = submitButton ? submitButton.textContent : '';
        if (submitButton) {
            submitButton.disabled = true;
            submitButton.setAttribute('aria-busy', 'true');
            submitButton.textContent = '处理中…';
        }

        fetch(form.getAttribute('action'), {
            method: 'POST',
            credentials: 'same-origin',
            headers: {
                'Content-Type': 'application/x-www-form-urlencoded; charset=UTF-8',
                'X-Requested-With': 'XMLHttpRequest',
                'RequestVerificationToken': readToken(form)
            },
            body: new URLSearchParams({ parentId: parentId, body: body }).toString()
        })
            .then(function (response) {
                if (response.status === 401) {
                    redirectToLogin();
                    return null;
                }

                return response.json()
                    .catch(function () {
                        return { ok: false, message: '回复没有成功，请稍后再试。' };
                    })
                    .then(function (data) {
                        if (!response.ok || data.ok !== true) {
                            throw new Error(data.message || '回复没有成功，请稍后再试。');
                        }

                        return data;
                    });
            })
            .then(function (data) {
                if (!data) {
                    return;
                }

                var item = form.closest('[data-comment-item]');
                var list = item ? item.querySelector('[data-reply-list]') : null;
                if (!list) {
                    list = document.createElement('ul');
                    list.className = 'community-item-replies';
                    list.setAttribute('data-reply-list', '');
                    list.setAttribute('aria-label', '回复');

                    if (item) {
                        item.insertBefore(list, form);
                    }
                }

                if (list) {
                    var node = createReplyNode(data, readToken(form));
                    list.appendChild(node);
                    node.setAttribute('tabindex', '-1');
                    node.focus();
                }

                if (textarea) {
                    textarea.value = '';
                }

                closeReplyForm(form);
                setStatus('回复已发表。');
                updateThreadCount();
            })
            .catch(function (error) {
                setStatus(error && error.message ? error.message : '回复没有成功，请稍后再试。', true);
            })
            .finally(function () {
                if (submitButton) {
                    submitButton.disabled = false;
                    submitButton.removeAttribute('aria-busy');
                    submitButton.textContent = originalText;
                }
            });
    });
})();
