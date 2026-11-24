/* UrbanIssue — shared behavior (all layouts): toasts, anti-forgery helper, side menu, password helpers.
   Page specific scripts live in their own files (incident-wizard.js, explore.js, panel.js ...). */
(function () {
  "use strict";

  // ---------- Toast ----------
  const icons = { ok: "bi-check-circle-fill", warn: "bi-exclamation-triangle-fill", err: "bi-x-octagon-fill", info: "bi-info-circle-fill" };

  /** Shows a toast. The message is written with textContent (never as HTML). */
  function toast(message, kind) {
    kind = icons[kind] ? kind : "ok";
    const stack = document.getElementById("toasts");
    if (!stack || !message) return;
    const el = document.createElement("div");
    el.className = "ui-toast " + kind;
    el.setAttribute("role", "status");
    const icon = document.createElement("i");
    icon.className = "bi " + icons[kind];
    const text = document.createElement("span");
    text.textContent = message;
    el.append(icon, text);
    stack.appendChild(el);
    setTimeout(() => {
      el.style.transition = "opacity .3s";
      el.style.opacity = "0";
      setTimeout(() => el.remove(), 300);
    }, 3400);
  }

  // ---------- Anti-forgery token for fetch (POST requests send it in a header) ----------
  function csrfToken() {
    const meta = document.querySelector('meta[name="request-verification-token"]');
    return meta ? meta.content : "";
  }

  /** fetch wrapper for same-origin POST requests with the anti-forgery header. */
  function post(url, body) {
    const headers = { "RequestVerificationToken": csrfToken(), "X-Requested-With": "XMLHttpRequest" };
    const init = { method: "POST", headers, credentials: "same-origin" };
    if (body instanceof FormData) {
      init.body = body;
    } else if (body !== undefined) {
      headers["Content-Type"] = "application/json";
      init.body = JSON.stringify(body);
    }
    return fetch(url, init);
  }

  window.UrbanIssue = { toast, post, csrfToken };

  // ---------- Server messages (TempData) ----------
  const stack = document.getElementById("toasts");
  if (stack && stack.dataset.toast) toast(stack.dataset.toast, stack.dataset.toastKind);

  // ---------- Panel side menu (mobile) ----------
  document.addEventListener("click", (e) => {
    const trigger = e.target.closest('[data-action="side"]');
    if (!trigger) return;
    if (window.matchMedia("(min-width: 992px)").matches) {
      const collapsed = document.body.classList.toggle("side-collapsed");
      try { localStorage.setItem("urbanissue.sideCollapsed", collapsed ? "1" : "0"); } catch { /* a convenience only */ }
      return;
    }
    document.getElementById("panelSide")?.classList.toggle("open");
    document.querySelector(".side-backdrop")?.classList.toggle("open");
  });
  try { if (localStorage.getItem("urbanissue.sideCollapsed") === "1") document.body.classList.add("side-collapsed"); } catch { /* ignore */ }

  // ---------- Phone menu of the site header: a drawer that slides in from the left ----------
  const navToggle = document.getElementById("navToggle");
  const drawer = document.getElementById("mobileMenu");
  const navBackdrop = document.getElementById("navBackdrop");
  if (navToggle && drawer && navBackdrop) {
    const setMenu = (show) => {
      drawer.classList.toggle("open", show);
      navBackdrop.classList.toggle("open", show);
      drawer.setAttribute("aria-hidden", String(!show));
      navToggle.setAttribute("aria-expanded", String(show));
      document.body.classList.toggle("nav-open", show);
    };
    navToggle.addEventListener("click", () => setMenu(!drawer.classList.contains("open")));
    document.getElementById("navClose")?.addEventListener("click", () => setMenu(false));
    navBackdrop.addEventListener("click", () => setMenu(false));
    drawer.addEventListener("click", (e) => { if (e.target.closest("a")) setMenu(false); });
    document.addEventListener("keydown", (e) => { if (e.key === "Escape") setMenu(false); });
    window.addEventListener("resize", () => { if (window.innerWidth >= 992) setMenu(false); });
  }

  // ---------- Navbar shadow on scroll ----------
  const nav = document.getElementById("siteNav") || document.getElementById("panelTop");
  if (nav) {
    const update = () => nav.classList.toggle("scrolled", window.scrollY > 8);
    window.addEventListener("scroll", update, { passive: true });
    update();
  }

  // ---------- Show / hide password ----------
  document.querySelectorAll("[data-toggle-pass]").forEach((button) => {
    button.addEventListener("click", () => {
      const input = document.getElementById(button.dataset.togglePass);
      if (!input) return;
      input.type = input.type === "password" ? "text" : "password";
      button.innerHTML = '<i class="bi ' + (input.type === "password" ? "bi-eye" : "bi-eye-slash") + '"></i>';
    });
  });

  // ---------- Live password rules (8+ characters, a letter, a digit) ----------
  document.querySelectorAll("[data-pass-rules]").forEach((box) => {
    const input = document.getElementById(box.dataset.passRules);
    if (!input) return;
    const update = () => {
      const value = input.value;
      const state = { len: value.length >= 8, let: /\p{L}/u.test(value), dig: /\d/.test(value) };
      Object.keys(state).forEach((key) => {
        const item = box.querySelector('[data-r="' + key + '"]');
        if (!item) return;
        item.style.color = state[key] ? "var(--ui-mint-ink)" : "var(--ui-muted)";
        item.querySelector("i").className = "bi me-1 " + (state[key] ? "bi-check-circle-fill" : "bi-circle");
      });
    };
    input.addEventListener("input", update);
    update();
  });

  // ---------- A server-side field error disappears as soon as the field is edited ----------
  const clearFieldError = (el) => {
    if (!el || !el.name) return;
    el.classList.remove("input-validation-error");
    const message = document.querySelector('[data-valmsg-for="' + CSS.escape(el.name) + '"]');
    if (message) {
      message.textContent = "";
      message.className = "field-validation-valid";
    }
    const box = el.closest(".show-invalid");
    if (box) box.classList.remove("show-invalid");
  };
  document.addEventListener("input", (e) => clearFieldError(e.target));
  document.addEventListener("change", (e) => clearFieldError(e.target));
})();

// ---------- Panel top bar: the institution name is dropped as soon as it no longer fits (never shown cut off) ----------
(function panelContextName() {
  "use strict";
  const ctx = document.querySelector(".panel-top .top-ctx");
  const name = ctx && ctx.querySelector(":scope > span:not(.inst-logo)");
  if (!ctx || !name) return;
  const fit = () => {
    ctx.classList.remove("name-hidden"); // measure with the name shown
    ctx.classList.toggle("name-hidden", name.scrollWidth > name.clientWidth + 1);
  };
  fit();
  window.addEventListener("resize", fit);
  if (document.fonts && document.fonts.ready) document.fonts.ready.then(fit);
})();
