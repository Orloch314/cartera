document.addEventListener("click", event => {
    if (!(event.target instanceof Element)) return;

    const toggle = event.target.closest("[data-password-toggle]");
    if (!toggle) return;

    const input = toggle.parentElement?.querySelector("[data-password-input]");
    if (!(input instanceof HTMLInputElement)) return;

    const showPassword = input.type === "password";
    input.type = showPassword ? "text" : "password";
    toggle.classList.toggle("is-password-visible", showPassword);
    toggle.setAttribute("aria-pressed", String(showPassword));

    const label = showPassword ? "Ocultar contraseña" : "Mostrar contraseña";
    toggle.setAttribute("aria-label", label);
    toggle.setAttribute("title", label);
    input.focus({ preventScroll: true });
});
