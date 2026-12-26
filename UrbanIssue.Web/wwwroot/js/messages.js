/* UrbanIssue — Messages page: the newest message in view, and no empty or double sends (PROJECT_PLAN 6.6). */
(function () {
  "use strict";

  const chat = document.getElementById("chat");
  if (chat) chat.scrollTop = chat.scrollHeight;

  const form = document.getElementById("msgForm");
  const body = document.getElementById("msgBody");
  if (form && body) {
    form.addEventListener("submit", (e) => {
      if (!body.value.trim()) { e.preventDefault(); body.focus(); return; } // an empty message is not sent
      form.querySelector("button[type=submit]").disabled = true; // no double send
    });
  }
})();

(() => {
    const form = document.getElementById("assistantForm");
    if (!form) return;
    const input = document.getElementById("assistantText");
    const send = form.querySelector("button[type=submit]");
    const clear = document.getElementById("clearAssistant");
    clear?.addEventListener("submit", event => {
        if (!window.confirm(clear.dataset.confirm)) event.preventDefault();
    });
    document.querySelectorAll("[data-chat-prompt]").forEach(button => {
        button.onclick = () => { input.value = button.textContent.trim(); input.focus(); };
    });
    input.addEventListener("keydown", event => {
        if (event.key === "Enter" && !event.shiftKey && !event.isComposing && !matchMedia("(pointer: coarse)").matches) {
            event.preventDefault();
            if (!send.disabled) form.requestSubmit();
        }
    });
    form.addEventListener("submit", event => {
        if (!input.value.trim() || send.disabled) { event.preventDefault(); return; }
        send.disabled = true;
        document.getElementById("assistantPending").hidden = false;
    });
    window.addEventListener("pageshow", () => {
        send.disabled = false;
        document.getElementById("assistantPending").hidden = true;
    });
})();
