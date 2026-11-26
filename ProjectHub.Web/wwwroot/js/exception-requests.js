document.querySelectorAll("[data-exception-create]").forEach(form => {
    const context = form.querySelector('[name="ContextKey"]');
    const kind = form.querySelector('[name="Kind"]');
    if (!context || !kind) return;

    const updateKinds = () => {
        const scope = context.value.startsWith("I|") ? "internship" : "project";
        for (const option of kind.options) {
            if (!option.dataset.project) continue;
            const allowed = option.dataset[scope] === "true";
            option.hidden = !allowed;
            option.disabled = !allowed;
            if (!allowed && option.selected) kind.value = "0";
        }
    };

    context.addEventListener("change", updateKinds);
    updateKinds();
});
