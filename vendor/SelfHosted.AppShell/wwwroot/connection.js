const dialog = document.getElementById("components-reconnect-modal");
if (dialog) {
    let retrying = false;
    const show = () => { if (!dialog.open) dialog.showModal(); };
    dialog.addEventListener("cancel", event => event.preventDefault());
    dialog.addEventListener("components-reconnect-state-changed", event => {
        if (event.detail.state === "hide") dialog.close();
        else show();
    });
    dialog.querySelector("[data-connection-reload]").addEventListener("click", async event => {
        const button = event.currentTarget;
        if (button.disabled) return;
        button.disabled = true;
        try {
            const pending = [];
            document.dispatchEvent(new CustomEvent("application-before-reload", {
                detail: { waitUntil: task => pending.push(Promise.resolve(task)) }
            }));
            await Promise.all(pending);
            location.reload();
        } catch {
            button.disabled = false;
            dialog.className = "components-reconnect-failed";
        }
    });
    dialog.querySelector("[data-connection-retry]").addEventListener("click", async () => {
        if (retrying) return;
        retrying = true;
        try {
            if (await Blazor.reconnect()) dialog.close();
            else dialog.className = "components-reconnect-rejected";
        } catch { dialog.className = "components-reconnect-failed"; }
        finally { retrying = false; }
    });
    dialog.querySelector("[data-connection-resume]").addEventListener("click", async () => {
        try {
            if (await Blazor.resumeCircuit()) dialog.close();
            else dialog.className = "components-reconnect-rejected";
        } catch { dialog.className = "components-reconnect-resume-failed"; }
    });
}
