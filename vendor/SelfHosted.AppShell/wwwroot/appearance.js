(() => {
    if (window.SelfHostedAppearance) return;
    const script = document.currentScript;
    const storageKey = script?.dataset.storageKey || "self-hosted-appearance";
    const legacyKey = script?.dataset.legacyKey;
    const allowManualOverride = script?.dataset.allowManualOverride === "true";
    function media(query) {
        try { return typeof window.matchMedia === "function" ? window.matchMedia(query) : null; }
        catch { return null; }
    }
    const dark = media("(prefers-color-scheme: dark)");
    const light = media("(prefers-color-scheme: light)");
    const valid = value => ["light", "dark", "system"].includes(value);
    let preference = "system";
    try {
        const saved = localStorage.getItem(storageKey);
        const legacy = legacyKey ? localStorage.getItem(legacyKey) : null;
        if (allowManualOverride && valid(saved)) preference = saved;
        else if (allowManualOverride && valid(legacy)) {
            preference = legacy;
            localStorage.setItem(storageKey, preference);
        }
    } catch { }

    function apply() {
        const effective = preference === "system" ? (light?.matches ? "light" : "dark") : preference;
        document.documentElement.dataset.theme = effective;
        document.documentElement.dataset.appearance = preference;
        document.documentElement.style.colorScheme = effective;
        document.querySelectorAll('meta[name="theme-color"]').forEach(meta => {
            meta.content = effective === "dark" ? "#101216" : "#f6f7f9";
        });
        document.querySelectorAll("[data-appearance-selector]").forEach(select => select.value = preference);
        document.dispatchEvent(new CustomEvent("appearancechange", { detail: { preference, effective } }));
    }

    function syncSelectors() {
        document.querySelectorAll("[data-appearance-selector]").forEach(select => {
            if (select.value !== preference) select.value = preference;
        });
    }

    window.SelfHostedAppearance = Object.freeze({
        get: () => preference,
        set(value) {
            if (!valid(value)) throw new TypeError("Choose light, dark or system.");
            preference = allowManualOverride ? value : "system";
            if (allowManualOverride) {
                try { localStorage.setItem(storageKey, value); } catch { }
            }
            apply();
        }
    });
    for (const query of [dark, light]) {
        if (query?.addEventListener) query.addEventListener("change", () => { if (preference === "system") apply(); });
        else if (query?.addListener) query.addListener(() => { if (preference === "system") apply(); });
    }
    window.addEventListener("storage", event => {
        if (allowManualOverride && (event.key === storageKey || event.key === null)) {
            preference = valid(event.newValue) ? event.newValue : "system";
            apply();
        }
    });
    document.addEventListener("change", event => {
        if (event.target.matches("[data-appearance-selector]")) window.SelfHostedAppearance.set(event.target.value);
    });
    document.addEventListener("DOMContentLoaded", () => {
        apply();
        new MutationObserver(syncSelectors).observe(document.documentElement, {
            childList: true, subtree: true, attributes: true, attributeFilter: ["selected"]
        });
        window.Blazor?.addEventListener("enhancedload", apply);
    });
    apply();
})();
