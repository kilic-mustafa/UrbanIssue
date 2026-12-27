/* UrbanIssue — the assistant conversation, in the floating box and in the Messages page. The server renders it
   (Messages/AssistantPanel); here the question appears at once, the assistant "types" for a moment, then the answer is swapped in. */
(() => {
    "use strict";
    const toggle = document.getElementById("urbanToggle");
    const panel = document.getElementById("urbanPanel");
    const page = document.querySelector("[data-assistant-page]");
    const pause = (ms) => new Promise((resolve) => setTimeout(resolve, ms));

    const scrollDown = (root) => { const log = root.querySelector(".assistant-log"); if (log) log.scrollTop = log.scrollHeight; };

    function bubble(root, side) {
        const element = document.createElement("div");
        element.className = "bubble " + side;
        root.querySelector(".assistant-log").appendChild(element);
        return element;
    }

    async function swap(root, response, popup) {
        // a redirect means the session ended: go to the full page, which asks to sign in
        if (response.redirected) { window.location.reload(); return; }
        if (!response.ok) throw new Error();
        root.innerHTML = await response.text();
        scrollDown(root);
        if (popup || !matchMedia("(pointer: coarse)").matches) root.querySelector("#assistantText")?.focus();
    }

    // a visitor's answers are added to the log one by one: there is no stored conversation to render
    async function answerGuest(root, response, typing, form) {
        typing.className = "bubble them";
        typing.removeAttribute("aria-label");
        if (!response.ok) throw new Error();
        const answer = await response.json();
        typing.textContent = answer.reply;
        if (answer.link) {
            const link = document.createElement("a");
            link.className = "d-block mt-2 fw-bold";
            link.href = answer.link;
            link.textContent = answer.linkText + " →";
            typing.append(link);
        }
        scrollDown(root);
    }

    function wire(root, popup) {
        const headers = { "X-Requested-With": "XMLHttpRequest", "X-Chat-Popup": popup ? "1" : "0" };

        root.addEventListener("click", (event) => {
            if (event.target.closest("[data-chat-close]")) { close(); return; }
            const prompt = event.target.closest("[data-chat-prompt]");
            if (prompt && !root.dataset.busy) {
                const input = root.querySelector("#assistantText");
                input.value = prompt.textContent.trim();
                input.form.requestSubmit(); // a ready question is asked at once
            }
        });

        root.addEventListener("keydown", (event) => {
            if (event.key === "Escape" && popup) { close(); return; }
            if (event.target.id === "assistantText" && event.key === "Enter" && !event.shiftKey && !event.isComposing && !matchMedia("(pointer: coarse)").matches) {
                event.preventDefault();
                event.target.form.requestSubmit();
            }
        });

        root.addEventListener("submit", async (event) => {
            const form = event.target;
            if (form.id !== "assistantForm" && form.id !== "clearAssistant") return;
            event.preventDefault();
            if (root.dataset.busy) return; // no double send
            const asking = form.id === "assistantForm";
            if (!asking && !window.confirm(form.dataset.confirm)) return;
            const input = root.querySelector("#assistantText");
            const question = input.value.trim();
            if (asking && !question) return;
            root.dataset.busy = "1";
            const data = new FormData(form);
            let typing;
            if (asking) {
                const mine = bubble(root, "me");
                mine.textContent = question;
                typing = bubble(root, "them typing");
                typing.setAttribute("aria-label", form.dataset.typing);
                typing.innerHTML = "<i></i><i></i><i></i>";
                input.value = "";
                scrollDown(root);
            }
            try {
                const [response] = await Promise.all([
                    fetch(form.action, { method: "POST", body: data, headers, credentials: "same-origin" }),
                    pause(asking ? 1200 + Math.random() * 900 : 0)
                ]);
                if (response.status === 429 && typing) { typing.className = "bubble them"; typing.textContent = form.dataset.busyText; input.value = question; }
                else if (form.hasAttribute("data-guest")) await answerGuest(root, response, typing, form);
                else await swap(root, response, popup);
            } catch {
                if (typing) { typing.className = "bubble them"; typing.textContent = toggle?.dataset.error || "…"; }
                input.value = question;
            } finally {
                delete root.dataset.busy;
            }
        });
    }

    function close() {
        panel.hidden = true;
        toggle.setAttribute("aria-expanded", "false");
        document.body.classList.remove("urban-open");
        toggle.focus();
    }

    // The button can be closed. A citizen's choice is remembered (Settings brings it back); a visitor gets it again next visit.
    const help = document.querySelector(".urban-help");
    const visibility = document.querySelector("[data-assistant-visibility]");
    if (help) {
        const store = help.dataset.guest === "true" ? "sessionStorage" : "localStorage";
        const key = "urbanAssistantHidden";
        const read = () => { try { return window[store].getItem(key) === "1"; } catch { return false; } };
        const show = (hidden) => {
            help.hidden = hidden;
            if (visibility) { visibility.hidden = false; visibility.textContent = hidden ? visibility.dataset.show : visibility.dataset.hide; }
        };
        const set = (hidden) => {
            try { if (hidden) window[store].setItem(key, "1"); else window[store].removeItem(key); } catch { /* private mode */ }
            show(hidden);
        };
        help.querySelector("[data-assistant-hide]").addEventListener("click", () => set(true));
        visibility?.addEventListener("click", () => set(!help.hidden));
        show(read());
    }

    if (page) { wire(page, false); scrollDown(page); }

    if (!toggle || !panel) return;
    wire(panel, true);
    toggle.addEventListener("click", async (event) => {
        if (event.ctrlKey || event.metaKey || event.shiftKey) return; // "open in a new tab" keeps working
        event.preventDefault();
        if (!panel.hidden) { close(); return; }
        panel.hidden = false;
        toggle.setAttribute("aria-expanded", "true");
        document.body.classList.add("urban-open");
        try {
            await swap(panel, await fetch(toggle.dataset.panel, { headers: { "X-Requested-With": "XMLHttpRequest" }, credentials: "same-origin" }), true);
        } catch { window.location.href = toggle.href; }
    });
})();
