"use strict";

// Loads the page again once its app, which stopped, was started again or has other code (RunningCode.cs).
window.watchiousRunningCode = (() => {
    async function read() {
        try {
            const response = await fetch("running-code", { cache: "no-store" });
            return response.ok ? await response.text() : null;
        } catch {
            return null;
        }
    }

    const shown = read();

    async function reloadAfterChange() {
        const before = await shown;
        for (;;) {
            await new Promise((resolve) => setTimeout(resolve, 500));
            const now = await read();
            if (now !== null && now !== before) {
                location.reload();
                return;
            }
        }
    }

    return { reloadAfterChange };
})();
