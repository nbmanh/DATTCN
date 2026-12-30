/**
 * assistant-chat.js
 * Trợ lý AI ProjectHub — hỏi đáp quy trình
 */
(() => {
    const root = document.querySelector('[data-assistant-chat]');
    if (!root) return;

    const panel         = root.querySelector('[data-chat-panel]');
    const openButton    = root.querySelector('[data-chat-open]');
    const closeButton   = root.querySelector('[data-chat-close]');
    const clearButton   = root.querySelector('[data-chat-clear]');
    const form          = root.querySelector('[data-chat-form]');
    const input         = root.querySelector('#assistant-chat-input');
    const msgBox        = root.querySelector('[data-chat-messages]');
    const statusEl      = root.querySelector('[data-chat-status]');
    const chipsEl       = root.querySelector('[data-chat-chips]');

    const ENDPOINT         = root.dataset.endpoint;

    const history = [];

    // ── Minimal Markdown renderer ───────────────────────────────────────────
    function renderMarkdown(text) {
        // Escape HTML
        let html = text.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
        // Bold **text**
        html = html.replace(/\*\*(.+?)\*\*/g, '<strong>$1</strong>');
        // Italic *text*
        html = html.replace(/\*(.+?)\*/g, '<em>$1</em>');
        // Inline code `code`
        html = html.replace(/`([^`]+)`/g, '<code>$1</code>');
        // Numbered list (1. item)
        html = html.replace(/^(\d+)\. (.+)$/gm, '<li>$2</li>');
        html = html.replace(/(<li>.*<\/li>)/gs, m => {
            if (!m.includes('<ol>')) return '<ol>' + m + '</ol>';
            return m;
        });
        // Bullet list (- item or • item)
        html = html.replace(/^[-•] (.+)$/gm, '<li>$1</li>');
        html = html.replace(/(<li>.*<\/li>)/gs, m => {
            if (!m.includes('<ul>') && !m.includes('<ol>')) return '<ul>' + m + '</ul>';
            return m;
        });
        // Headings
        html = html.replace(/^### (.+)$/gm, '<h4>$1</h4>');
        html = html.replace(/^## (.+)$/gm, '<h3>$1</h3>');
        html = html.replace(/^# (.+)$/gm, '<h3>$1</h3>');
        // Horizontal rule
        html = html.replace(/^---+$/gm, '<hr>');
        // Paragraphs (double newline)
        html = html.split(/\n{2,}/).map(p => {
            p = p.trim();
            if (!p || p.startsWith('<')) return p;
            return '<p>' + p.replace(/\n/g, '<br>') + '</p>';
        }).join('');
        return html;
    }

    // ── Message rendering ───────────────────────────────────────────────────
    function appendMessage(text, role, extraClass = '', useMarkdown = false) {
        const el = document.createElement('div');
        el.className = [
            'assistant-chat-message',
            role === 'assistant' ? 'assistant-chat-message-ai' : 'assistant-chat-message-user',
            extraClass
        ].filter(Boolean).join(' ');

        if (useMarkdown && role === 'assistant') {
            el.innerHTML = renderMarkdown(text);
        } else {
            el.textContent = text;
        }
        msgBox.append(el);
        msgBox.scrollTop = msgBox.scrollHeight;
        return el;
    }

    function appendLoading(label = 'Đang tìm câu trả lời…') {
        return appendMessage(label, 'assistant', 'assistant-chat-loading');
    }

    function getToken() {
        return document.querySelector('meta[name="request-verification-token"]')?.content ?? '';
    }

    // ── Panel open/close ────────────────────────────────────────────────────
    function setOpen(isOpen) {
        panel.hidden = !isOpen;
        openButton.setAttribute('aria-expanded', String(isOpen));
        if (isOpen) {
            input.focus();
            if (chipsEl) chipsEl.hidden = false;
        } else {
            openButton.focus();
        }
    }

    openButton.addEventListener('click',  () => setOpen(panel.hidden));
    closeButton.addEventListener('click', () => setOpen(false));
    document.addEventListener('keydown',  e => { if (e.key === 'Escape' && !panel.hidden) setOpen(false); });

    clearButton.addEventListener('click', () => {
        history.length = 0;
        msgBox.replaceChildren();
        appendMessage('Chat đã được xóa. Bạn có thể bắt đầu câu hỏi mới.', 'assistant');
        if (chipsEl) chipsEl.hidden = false;
        statusEl.textContent = '';
        input.focus();
    });

    // ── Textarea auto-resize ────────────────────────────────────────────────
    input.addEventListener('input', () => {
        input.style.height = 'auto';
        input.style.height = Math.min(input.scrollHeight, 110) + 'px';
    });
    input.addEventListener('keydown', e => {
        if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); form.requestSubmit(); }
    });

    // ── Busy state helpers ──────────────────────────────────────────────────
    function setBusy(busy) {
        form.dataset.busy = String(busy);
        form.querySelector('button[type="submit"]').disabled = busy;
        if (chipsEl) chipsEl.querySelectorAll('button').forEach(b => b.disabled = busy);
    }

    // ── Core: send to any endpoint ──────────────────────────────────────────
    async function sendToEndpoint(endpoint, body, loadingLabel) {
        setBusy(true);
        statusEl.textContent = 'Đang trả lời…';
        const loading = appendLoading(loadingLabel);
        try {
            const res = await fetch(endpoint, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': getToken()
                },
                body: JSON.stringify(body)
            });
            const data = await res.json();
            loading.remove();
            if (!res.ok) throw new Error(data.error || 'Chưa gửi được câu hỏi. Thử lại sau.');
            const reply = String(data.reply ?? '').trim();
            if (!reply) throw new Error('Trợ lý AI chưa trả về câu trả lời. Thử lại sau.');
            appendMessage(reply, 'assistant', '', true);
            statusEl.textContent = '';
            return reply;
        } catch (err) {
            loading.remove();
            appendMessage(err instanceof Error ? err.message : 'Không kết nối được trợ lý AI.', 'assistant', 'assistant-chat-error');
            statusEl.textContent = 'Tin nhắn chưa được trả lời. Bạn có thể gửi lại.';
            return null;
        } finally {
            setBusy(false);
            input.focus();
        }
    }

    // ── Standard chat form submit ───────────────────────────────────────────
    form.addEventListener('submit', async e => {
        e.preventDefault();
        const content = input.value.trim();
        if (!content || form.dataset.busy === 'true') return;

        history.push({ role: 'user', content });
        while (history.length > 10) history.shift();
        appendMessage(content, 'user');
        input.value = '';
        input.style.height = 'auto';
        if (chipsEl) chipsEl.hidden = true;

        const reply = await sendToEndpoint(ENDPOINT, { messages: history }, 'Đang tìm câu trả lời…');
        if (reply) {
            history.push({ role: 'assistant', content: reply });
            while (history.length > 10) history.shift();
        }
    });

    // ── Câu hỏi nhanh ───────────────────────────────────────────────────────
    if (chipsEl) {
        chipsEl.querySelectorAll('[data-chip-text]').forEach(chip => {
            chip.addEventListener('click', async () => {
                if (form.dataset.busy === 'true') return;
                const text = chip.dataset.chipText;
                history.push({ role: 'user', content: text });
                while (history.length > 10) history.shift();
                appendMessage(text, 'user');
                chipsEl.hidden = true;

                const reply = await sendToEndpoint(ENDPOINT, { messages: history }, 'Đang tìm câu trả lời…');
                if (reply) {
                    history.push({ role: 'assistant', content: reply });
                    while (history.length > 10) history.shift();
                }
            });
        });
    }
})();

(function () {
    const widget = document.querySelector('.assistant-chat');
    if (!widget) return;
    const toggleBtn = widget.querySelector('[data-chat-toggle]') || widget.querySelector('button');
    if (!toggleBtn) return;

    let isDragging = false, hasMoved = false, startX = 0, startY = 0, origLeft = 0, origTop = 0;

    toggleBtn.addEventListener('pointerdown', (e) => {
        if (e.button !== 0) return;
        isDragging = true;
        hasMoved = false;
        const rect = widget.getBoundingClientRect();
        startX = e.clientX;
        startY = e.clientY;
        origLeft = rect.left;
        origTop = rect.top;
        toggleBtn.setPointerCapture(e.pointerId);
    });

    toggleBtn.addEventListener('pointermove', (e) => {
        if (!isDragging) return;
        const dx = e.clientX - startX;
        const dy = e.clientY - startY;
        if (Math.abs(dx) > 4 || Math.abs(dy) > 4) hasMoved = true;
        if (!hasMoved) return;
        const left = Math.max(8, Math.min(window.innerWidth - widget.offsetWidth - 8, origLeft + dx));
        const top = Math.max(8, Math.min(window.innerHeight - widget.offsetHeight - 8, origTop + dy));
        widget.style.left = left + 'px';
        widget.style.top = top + 'px';
        widget.style.right = 'auto';
        widget.style.bottom = 'auto';
    });

    toggleBtn.addEventListener('pointerup', (e) => {
        if (!isDragging) return;
        isDragging = false;
        if (hasMoved) {
            e.stopPropagation();
            const cancelClick = (ev) => { ev.stopImmediatePropagation(); ev.preventDefault(); };
            toggleBtn.addEventListener('click', cancelClick, { capture: true, once: true });
        }
    });
})();
