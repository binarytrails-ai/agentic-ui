window.supportFlow = {
    async copyText(text) {
        try {
            await navigator.clipboard.writeText(text);
            return true;
        } catch {
            return false;
        }
    },
    showDialog(element, dotNetRef) {
        if (!element) {
            return;
        }
        const opener = document.activeElement;
        element.addEventListener("close", () => {
            if (opener && opener.isConnected && typeof opener.focus === "function") {
                opener.focus();
            }
            dotNetRef.invokeMethodAsync("NativeClosed");
        }, { once: true });
        if (!element.open) {
            element.showModal();
        }
    },
    closeDialog(element) {
        if (element && element.open) {
            element.close();
        }
    },
    focusComposer() {
        const element = document.querySelector(".assistant .sc-ai-input__textarea");
        if (!element) {
            return;
        }
        element.scrollIntoView({ block: "center" });
        element.focus();
    },
    focusRow(ticketId) {
        const element = document.querySelector(`tr.request-row[data-ticket-id="${CSS.escape(ticketId)}"]`);
        if (element) {
            element.focus();
        }
    },
    focusField(id) {
        const element = document.getElementById(id);
        if (!element) {
            return;
        }
        element.scrollIntoView({ block: "center" });
        element.focus();
    },
};

// The agent transcript scrolls inside its panel: follow new content while the user is at (or near) the bottom,
// and leave the position alone once they scroll up to read earlier messages.
(() => {
    const threshold = 80;
    const attach = (body) => {
        if (body.dataset.followAttached) {
            return;
        }
        body.dataset.followAttached = "true";
        let follow = true;
        body.addEventListener("scroll", () => {
            follow = body.scrollHeight - body.scrollTop - body.clientHeight < threshold;
        }, { passive: true });
        new MutationObserver(() => {
            if (follow) {
                body.scrollTop = body.scrollHeight;
            }
        }).observe(body, { childList: true, subtree: true, characterData: true });
    };
    const scan = () => document.querySelectorAll(".assistant .sc-ai-chat-page__body").forEach(attach);
    new MutationObserver(scan).observe(document.documentElement, { childList: true, subtree: true });
    scan();
})();
