document.querySelectorAll("[data-user-account-form]").forEach((form) => {
    const roleInputs = [...form.querySelectorAll('input[name="Roles"]')];
    const profileFields = [...form.querySelectorAll("[data-role-field]")];
    if (roleInputs.length === 0 || profileFields.length === 0) return;

    const updateProfileFields = () => {
        const selectedRoles = new Set(roleInputs.filter((input) => input.checked).map((input) => input.value));
        profileFields.forEach((section) => {
            const isVisible = section.dataset.roleField.split(/\s+/).some((role) => selectedRoles.has(role));
            section.hidden = !isVisible;
            section.querySelectorAll("input, select, textarea").forEach((field) => {
                field.disabled = !isVisible;
            });
        });
    };

    form.addEventListener("change", (event) => {
        if (event.target.matches('input[name="Roles"]')) updateProfileFields();
    });
    updateProfileFields();
});
