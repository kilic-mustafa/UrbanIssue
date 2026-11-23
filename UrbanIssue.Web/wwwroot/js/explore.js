/* UrbanIssue — Explore behavior (PROJECT_PLAN 6.5): support pills and buttons, share, auto-submitting filters.
   Needs the JSON of _ExploreConfig (#explore-config). Support works without a page reload; the server decides (closed incidents are refused there too). */
(function () {
  "use strict";

  const configElement = document.getElementById("explore-config");
  const config = configElement ? JSON.parse(configElement.textContent) : null;
  const toast = (message, kind) => window.UrbanIssue && window.UrbanIssue.toast(message, kind);

  // ---------- filters: the selects submit their GET form ----------
  document.querySelectorAll("form[data-autosubmit] select").forEach((select) => select.addEventListener("change", () => select.form.submit()));

  // ---------- "load more": add the next cards in place, the page stays where it is ----------
  // Without scripts the button is a plain link (?take=24) and the page reloads; with scripts the next page is fetched and only the new cards are appended.
  const more = document.getElementById("exMore");
  const grid = document.getElementById("exCards");
  if (more && grid) {
    more.addEventListener("click", async (e) => {
      if (e.metaKey || e.ctrlKey || e.shiftKey || e.button === 1) return; // "open in a new tab" keeps working
      e.preventDefault();
      if (more.getAttribute("aria-busy") === "true") return;
      more.setAttribute("aria-busy", "true");
      more.classList.add("disabled");
      try {
        const url = more.href;
        const response = await fetch(url, { credentials: "same-origin" });
        if (!response.ok) { window.location.href = url; return; }
        const page = new DOMParser().parseFromString(await response.text(), "text/html");
        const cards = page.querySelectorAll("#exCards > *");
        const have = grid.children.length;
        // the new page starts with the cards that are already shown: append only the ones after them
        cards.forEach((card, index) => { if (index >= have) grid.appendChild(document.importNode(card, true)); });
        const next = page.getElementById("exMore");
        if (next) more.href = next.href; else more.closest("div").remove();
        history.replaceState(null, "", url); // a reload or a shared link keeps the same number of cards
      } catch (error) {
        window.location.href = more.href;
      } finally {
        more.removeAttribute("aria-busy");
        more.classList.remove("disabled");
      }
    });
  }

  // ---------- support ----------
  /** Shows the state in every element of that incident: the pill of a card (.vote) and the button of the detail page (.support-btn). */
  function render(id, supported, count) {
    document.querySelectorAll('[data-vote="' + id + '"]').forEach((element) => {
      element.classList.toggle("on", supported);
      element.setAttribute("aria-pressed", supported ? "true" : "false");
      const icon = element.querySelector("i.bi");
      if (icon && !element.classList.contains("closed")) icon.className = "bi " + (supported ? "bi-arrow-up-circle-fill" : "bi-arrow-up-circle");
      const number = element.querySelector(".n, .support-count");
      if (number) number.textContent = count;
    });
    // the info line of the detail page shows the same count
    document.querySelectorAll(".detail-line .line-count").forEach((chip) => {
      if (chip.lastChild && chip.lastChild.nodeType === Node.TEXT_NODE) chip.lastChild.textContent = count;
    });
  }

  async function support(element) {
    const id = element.dataset.vote;
    if (element.classList.contains("closed") || element.disabled) { toast(config.texts.closed, "info"); return; }
    if (config.role === "guest") { toast(config.texts.loginRequired, "info"); window.location.href = config.loginUrl; return; }
    if (config.role !== "citizen") { toast(config.texts.citizensOnly, "warn"); return; }

    try {
      const response = await window.UrbanIssue.post(config.supportUrl.replace("__id__", id));
      if (response.status === 409) { toast(config.texts.closed, "info"); return; }
      if (!response.ok) { toast(config.texts.error, "err"); return; }
      const result = await response.json();
      render(id, result.supported, result.count);
      toast(result.supported ? config.texts.supported : config.texts.unsupported, result.supported ? "ok" : "info");
    } catch (error) {
      toast(config.texts.error, "err");
    }
  }

  if (config) {
    // a pill sits inside the link of its card: the click must not open the card
    document.addEventListener("click", (e) => {
      const element = e.target.closest("[data-vote]");
      if (!element) return;
      e.preventDefault();
      e.stopPropagation();
      support(element);
    });
    document.addEventListener("keydown", (e) => {
      const element = e.target.closest && e.target.closest(".vote[data-vote]");
      if (element && (e.key === "Enter" || e.key === " ")) { e.preventDefault(); support(element); }
    });
  }

  // ---------- share: the system sheet where there is one, otherwise the link is copied ----------
  async function share(button) {
    const url = button.dataset.shareUrl || window.location.href.split("#")[0];
    const title = button.dataset.shareTitle || document.title;
    try {
      if (navigator.share) { await navigator.share({ title, url }); return; }
    } catch (error) {
      if (error && error.name === "AbortError") return;
    }
    try {
      await navigator.clipboard.writeText(url);
      toast(config ? config.texts.linkCopied : url, "ok");
    } catch (error) {
      window.prompt("", url); // no clipboard access: show the link to copy by hand
    }
  }
  document.querySelectorAll("[data-share]").forEach((button) => button.addEventListener("click", () => share(button)));
})();
