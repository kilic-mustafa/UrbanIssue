/* UrbanIssue — tabs of the detail pages (PROJECT_PLAN 8.3). Buttons: [data-dtab="key"]; panels: [data-dpanel="key"].
   The first tab is the default; the URL hash (#messages, #history, ...) selects another one and is kept in step, so a redirect
   such as "message sent" can land on the right tab. Without scripts every panel stays visible. */
(function () {
  "use strict";

  const buttons = [...document.querySelectorAll("[data-dtab]")];
  const panels = [...document.querySelectorAll("[data-dpanel]")];
  if (buttons.length === 0) return;

  const keys = buttons.map((b) => b.dataset.dtab);
  const fromHash = () => { const key = decodeURIComponent(location.hash.slice(1)); return keys.includes(key) ? key : null; };

  function show(key, updateHash) {
    panels.forEach((panel) => { panel.hidden = panel.dataset.dpanel !== key; });
    buttons.forEach((button) => {
      const on = button.dataset.dtab === key;
      button.classList.toggle("active", on);
      button.setAttribute("aria-selected", on ? "true" : "false");
    });
    if (updateHash) history.replaceState(null, "", "#" + key);
    document.dispatchEvent(new CustomEvent("detail-tab-shown", { detail: { key } })); // the map and the chat need to know
  }

  buttons.forEach((button) => button.addEventListener("click", () => show(button.dataset.dtab, true)));
  window.addEventListener("hashchange", () => { const key = fromHash(); if (key) show(key, false); });
  window.UrbanIssueTabs = { show: (key) => show(key, true) };
  show(fromHash() || keys[0], false);
})();
