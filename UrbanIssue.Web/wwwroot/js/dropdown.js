/* UrbanIssue — icon dropdowns. Every <select data-dd> gets a modern popup list; the native select stays in the form (it carries the value,
   and everything keeps working without scripts). Options may have data-icon (bootstrap icon) and data-tone (colour of a round icon);
   data-dd-icon on the select is the icon of options without their own. Choosing an option fires "change" on the select (filters submit on it). */
(function () {
  "use strict";
  document.querySelectorAll("select[data-dd]").forEach((select) => {
    const wrap = document.createElement("div");
    wrap.className = "dd";
    if (select.id) wrap.id = select.id + "Dd";
    ["ms-auto", "ms-lg-auto"].forEach((name) => { if (select.classList.contains(name)) wrap.classList.add(name); });
    const toggle = document.createElement("button");
    toggle.type = "button";
    toggle.className = "dd-toggle";
    toggle.setAttribute("aria-haspopup", "listbox");
    toggle.setAttribute("aria-expanded", "false");
    toggle.setAttribute("aria-label", select.getAttribute("aria-label") || "");
    toggle.disabled = select.disabled;
    const panel = document.createElement("div");
    panel.className = "dd-panel";
    panel.setAttribute("role", "listbox");
    panel.hidden = true;

    const fallbackIcon = select.dataset.ddIcon;
    const glyph = (option) => {
      const tone = option.dataset.tone;
      const name = option.dataset.icon || fallbackIcon;
      if (!name) return "";
      const icon = '<i class="bi ' + name + '" aria-hidden="true"></i>';
      return tone ? '<span class="icon-circle sm tone-' + tone + '">' + icon + "</span>" : '<span class="dd-glyph">' + icon + "</span>";
    };
    const draw = () => {
      const current = select.options[select.selectedIndex];
      toggle.innerHTML = glyph(current) + '<span class="dd-label"></span><i class="bi bi-chevron-down dd-chevron" aria-hidden="true"></i>';
      toggle.querySelector(".dd-label").textContent = current.textContent.trim();
      panel.querySelectorAll("[role=option]").forEach((item, index) => {
        const on = index === select.selectedIndex;
        item.classList.toggle("on", on);
        item.setAttribute("aria-selected", on);
      });
    };
    [...select.options].forEach((option, index) => {
      const item = document.createElement("button");
      item.type = "button";
      item.setAttribute("role", "option");
      item.innerHTML = glyph(option) + '<span class="dd-label"></span><i class="bi bi-check2 dd-check" aria-hidden="true"></i>';
      item.querySelector(".dd-label").textContent = option.textContent.trim();
      item.addEventListener("click", () => {
        close();
        if (index !== select.selectedIndex) { select.selectedIndex = index; draw(); select.dispatchEvent(new Event("change", { bubbles: true })); }
      });
      panel.appendChild(item);
    });

    const close = () => { panel.hidden = true; wrap.classList.remove("open"); toggle.setAttribute("aria-expanded", "false"); };
    const open = () => {
      document.querySelectorAll(".dd.open").forEach((other) => other.querySelector(".dd-toggle").dispatchEvent(new CustomEvent("dd-close")));
      panel.hidden = false;
      wrap.classList.add("open");
      toggle.setAttribute("aria-expanded", "true");
      panel.style.left = ""; panel.style.right = "";
      if (panel.getBoundingClientRect().right > window.innerWidth - 8) { panel.style.left = "auto"; panel.style.right = "0"; }
      (panel.querySelector(".on") || panel.firstElementChild).focus();
    };
    toggle.addEventListener("click", () => (panel.hidden ? open() : close()));
    toggle.addEventListener("dd-close", close);
    wrap.addEventListener("keydown", (e) => {
      const items = [...panel.querySelectorAll("[role=option]")];
      const at = items.indexOf(document.activeElement);
      if (e.key === "Escape") { close(); toggle.focus(); }
      else if (e.key === "ArrowDown" && !panel.hidden) { e.preventDefault(); items[Math.min(at + 1, items.length - 1)].focus(); }
      else if (e.key === "ArrowUp" && !panel.hidden) { e.preventDefault(); items[Math.max(at - 1, 0)].focus(); }
      else if ((e.key === "ArrowDown" || e.key === "ArrowUp") && document.activeElement === toggle) { e.preventDefault(); open(); }
    });
    document.addEventListener("click", (e) => { if (!wrap.contains(e.target)) close(); });

    select.classList.add("dd-native");
    select.tabIndex = -1;
    select.setAttribute("aria-hidden", "true");
    wrap.append(toggle, panel);
    select.after(wrap);
    draw();
  });
})();
