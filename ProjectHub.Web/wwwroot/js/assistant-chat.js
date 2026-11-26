(() => {
    const root = document.querySelector('[data-assistant-chat]');
    if (!root) return;

    const panel = root.querySelector('[data-chat-panel]');
    const openButton = root.querySelector('[data-chat-open]');
    const closeButton = root.querySelector('[data-chat-close]');
    const clearButton = root.querySelector('[data-chat-clear]');
    const form = root.querySelector('[data-chat-form]');
    const input = root.querySelector('#assistant-chat-input');
    const messagesElement = root.querySelector('[data-chat-messages]');
    const status = root.querySelector('[data-chat-status]');
    const history = [];
    const welcome = 'Chào bạn! Mình có thể hướng dẫn các bước chọn đề tài, nộp báo cáo, theo dõi tiến độ và thực tập.';

    function appendMessage(text, role, extraClass = '') {
        const message = document.createElement('div');
        message.className = `assistant-chat-message ${role === 'assistant' ? 'assistant-chat-message-ai' : 'assistant-chat-message-user'} ${extraClass}`.trim();
        message.textContent = text;
        messagesElement.append(message);
        messagesElement.scrollTop = messagesElement.scrollHeight;
        return message;
    }

    function setOpen(isOpen) {
        panel.hidden = !isOpen;
        openButton.setAttribute('aria-expanded', String(isOpen));
        if (isOpen) input.focus();
        else openButton.focus();
    }

    openButton.addEventListener('click', () => setOpen(panel.hidden));
    closeButton.addEventListener('click', () => setOpen(false));
    document.addEventListener('keydown', event => {
        if (event.key === 'Escape' && !panel.hidden) setOpen(false);
    });

    clearButton.addEventListener('click', () => {
        history.length = 0;
        messagesElement.replaceChildren();
        appendMessage(welcome, 'assistant');
        status.textContent = 'Đã xóa đoạn chat trên thiết bị này.';
        input.focus();
    });

    input.addEventListener('keydown', event => {
        if (event.key === 'Enter' && !event.shiftKey) {
            event.preventDefault();
            form.requestSubmit();
        }
    });

    form.addEventListener('submit', async event => {
        event.preventDefault();
        const content = input.value.trim();
        if (!content || form.dataset.busy === 'true') return;

        history.push({ role: 'user', content });
        while (history.length > 8) history.shift();
        appendMessage(content, 'user');
        input.value = '';
        status.textContent = 'Đang trả lời…';
        form.dataset.busy = 'true';
        form.querySelector('button').disabled = true;
        const loading = appendMessage('Đang tìm câu trả lời…', 'assistant', 'assistant-chat-loading');

        try {
            const token = document.querySelector('meta[name="request-verification-token"]')?.content ?? '';
            const response = await fetch(root.dataset.endpoint, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': token
                },
                body: JSON.stringify({ messages: history })
            });
            const result = await response.json();
            loading.remove();
            if (!response.ok) throw new Error(result.error || 'Chưa gửi được câu hỏi. Thử lại sau.');
            const reply = String(result.reply ?? '').trim();
            if (!reply) throw new Error('Trợ lý AI chưa trả về câu trả lời. Thử lại sau.');
            history.push({ role: 'assistant', content: reply });
            while (history.length > 8) history.shift();
            appendMessage(reply, 'assistant');
            status.textContent = '';
        } catch (error) {
            loading.remove();
            appendMessage(error instanceof Error ? error.message : 'Không kết nối được trợ lý AI.', 'assistant', 'assistant-chat-error');
            status.textContent = 'Tin nhắn chưa được trả lời. Bạn có thể gửi lại.';
        } finally {
            form.dataset.busy = 'false';
            form.querySelector('button').disabled = false;
            input.focus();
        }
    });
})();
