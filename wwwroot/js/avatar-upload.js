(() => {
    const form = document.querySelector('[data-avatar-form]');
    if (!form) {
        return;
    }

    const input = form.querySelector('[data-avatar-input]');
    const status = form.querySelector('[data-avatar-status]');
    const uploadUrl = form.dataset.avatarUrl;
    const token = form.querySelector('input[name="__RequestVerificationToken"]')?.value;
    const maxBytes = 1024 * 1024;

    function setStatus(message, isError = false) {
        status.textContent = message;
        status.classList.toggle('is-error', isError);
    }

    function replacePreview(url) {
        const current = form.querySelector('[data-avatar-preview]');
        if (!current) {
            return;
        }

        const image = document.createElement('img');
        image.src = url;
        image.width = 88;
        image.height = 88;
        image.alt = '当前头像';
        image.dataset.avatarPreview = '';
        current.replaceWith(image);
    }

    function cropToSquare(file) {
        return new Promise((resolve, reject) => {
            const image = new Image();
            const objectUrl = URL.createObjectURL(file);

            image.onload = () => {
                const size = 256;
                const canvas = document.createElement('canvas');
                canvas.width = size;
                canvas.height = size;

                const side = Math.min(image.naturalWidth, image.naturalHeight);
                const offsetX = (image.naturalWidth - side) / 2;
                const offsetY = (image.naturalHeight - side) / 2;

                const context = canvas.getContext('2d');
                // JPEG has no alpha channel; fill first so transparent PNGs do not turn black.
                context.fillStyle = '#ffffff';
                context.fillRect(0, 0, size, size);
                context.drawImage(image, offsetX, offsetY, side, side, 0, 0, size, size);
                URL.revokeObjectURL(objectUrl);

                canvas.toBlob(
                    blob => blob ? resolve(blob) : reject(new Error('图片处理失败')),
                    'image/jpeg',
                    0.9);
            };

            image.onerror = () => {
                URL.revokeObjectURL(objectUrl);
                reject(new Error('图片无法读取'));
            };

            image.src = objectUrl;
        });
    }

    input.addEventListener('change', async () => {
        const file = input.files?.[0];
        if (!file) {
            return;
        }

        if (!['image/jpeg', 'image/png', 'image/webp'].includes(file.type)) {
            setStatus('只支持 JPEG、PNG 或 WebP 图片', true);
            input.value = '';
            return;
        }

        if (file.size > maxBytes) {
            setStatus('图片不能超过 1MB', true);
            input.value = '';
            return;
        }

        setStatus('正在上传…');
        try {
            const blob = await cropToSquare(file);
            const body = new FormData();
            body.append('file', blob, 'avatar.jpg');

            const response = await fetch(uploadUrl, {
                method: 'POST',
                headers: {
                    'X-Requested-With': 'XMLHttpRequest',
                    'RequestVerificationToken': token
                },
                body
            });

            if (!response.ok) {
                const problem = await response.json().catch(() => null);
                throw new Error(problem?.message ?? '上传失败，请稍后再试');
            }

            const result = await response.json();
            replacePreview(result.url);
            setStatus('头像已更新');
        } catch (error) {
            setStatus(error.message || '上传失败，请稍后再试', true);
        } finally {
            // The form fallback must not re-upload the original file.
            input.value = '';
        }
    });
})();