/* UrbanIssue — admin and institution panel behavior (owner: Ertuğrul).
   Everything works through data attributes, so the pages stay plain server-rendered HTML:
   - tr[data-href]            clickable table row
   - input[data-autosubmit]   a switch that submits its form when changed
   - form[data-confirm]       asks "are you sure?" (Bootstrap modal #confirmModal) before submitting
   - [data-logo-form]         institution logo: preview, client-side checks, remove
   - [data-category-form]     category icon + tone live preview
   - [data-rule-form]         rule form: districts follow the selected city
   User text is only ever written with textContent / attributes, never as HTML. */
(function () {
  "use strict";

  // ---------- Clickable table rows (links, buttons and form controls inside a row keep their own action) ----------
  const isInteractive = (el) => !!el.closest("a, button, input, select, textarea, label, form");
  document.addEventListener("click", (e) => {
    const row = e.target.closest("tr[data-href]");
    if (!row || isInteractive(e.target)) return;
    window.location.href = row.dataset.href;
  });

  // ---------- Switch / filter select: submit on change ----------
  document.addEventListener("change", (e) => {
    const input = e.target;
    const isControl = input instanceof HTMLInputElement || input instanceof HTMLSelectElement;
    if (isControl && input.hasAttribute("data-autosubmit")) input.form?.requestSubmit();
  });

  // ---------- Confirm before submitting ----------
  (function confirmDialogs() {
    const modalEl = document.getElementById("confirmModal");
    if (!modalEl || !window.bootstrap) return;
    const modal = bootstrap.Modal.getOrCreateInstance(modalEl);
    const text = document.getElementById("confirmModalText");
    const ok = document.getElementById("confirmModalOk");
    let pending = null;

    document.addEventListener("submit", (e) => {
      const form = e.target;
      if (!(form instanceof HTMLFormElement) || !form.dataset.confirm || form.dataset.confirmed === "1") return;
      e.preventDefault();
      pending = form;
      let message = form.dataset.confirm;
      // "{inst}" is replaced by the text of the selected option of the named select (transfer form)
      const selectName = form.dataset.confirmSelect;
      if (selectName && form.elements[selectName]) {
        const selected = form.elements[selectName].selectedOptions[0];
        message = message.replace("{inst}", selected ? selected.textContent : "");
      }
      text.textContent = message;
      modal.show();
    });

    ok.addEventListener("click", () => {
      if (!pending) return;
      const form = pending;
      pending = null;
      form.dataset.confirmed = "1";
      modal.hide();
      form.requestSubmit();
    });
    modalEl.addEventListener("hidden.bs.modal", () => { pending = null; });
  })();

  // ---------- Institution form: logo preview and checks ----------
  (function logoForm() {
    const form = document.querySelector("[data-logo-form]");
    if (!form) return;

    const input = form.querySelector("[data-logo-input]");
    const nameInput = form.querySelector("[data-logo-name]");
    const preview = form.querySelector("[data-logo-preview]");
    const removeButton = form.querySelector("[data-logo-remove]");
    const removeFlag = form.querySelector("[data-logo-remove-flag]");
    const errorBox = form.querySelector("[data-logo-error]");
    const maxBytes = 5 * 1024 * 1024;
    const allowed = /\.(jpe?g|png|webp)$/i;
    let objectUrl = null;

    const box = () => preview.querySelector(".inst-logo");
    const showError = (message) => {
      errorBox.textContent = message;
      errorBox.className = message ? "field-validation-error field-error" : "field-validation-valid";
    };
    const initials = (name) => {
      const letters = name.trim().split(/\s+/).filter(Boolean).slice(0, 2).map((p) => p[0].toLocaleUpperCase("en-US")).join("");
      return letters || "?";
    };
    const clearImage = () => {
      const img = box().querySelector("img");
      if (img) img.remove();
      box().classList.remove("has-logo");
      if (objectUrl) { URL.revokeObjectURL(objectUrl); objectUrl = null; }
    };

    nameInput?.addEventListener("input", () => {
      const mono = box().querySelector(".mono");
      if (mono) mono.textContent = initials(nameInput.value);
    });

    input.addEventListener("change", () => {
      showError("");
      const file = input.files && input.files[0];
      if (!file) return;
      if (!allowed.test(file.name) || !/^image\/(jpeg|png|webp)$/.test(file.type)) {
        input.value = "";
        showError(file.name + ": " + form.dataset.errType);
        return;
      }
      if (file.size > maxBytes) {
        input.value = "";
        showError(file.name + ": " + form.dataset.errSize);
        return;
      }
      clearImage();
      objectUrl = URL.createObjectURL(file);
      const img = document.createElement("img");
      img.alt = "";
      img.src = objectUrl;
      box().appendChild(img);
      box().classList.add("has-logo");
      removeFlag.value = "false";
    });

    removeButton.addEventListener("click", () => {
      input.value = "";
      showError("");
      clearImage();
      removeFlag.value = "true";
    });
  })();

  // ---------- Category form: icon + tone preview ----------
  (function categoryForm() {
    const form = document.querySelector("[data-category-form]");
    if (!form) return;

    const nameTr = form.querySelector("[data-cat-name-tr]");
    const nameEn = form.querySelector("[data-cat-name-en]");
    const icon = form.querySelector("[data-cat-icon]");
    const toneInput = form.querySelector("[data-cat-tone]");
    const chip = form.querySelector("[data-cat-chip]");
    const chipIcon = chip.querySelector("i");
    const label = form.querySelector("[data-cat-label]");
    const language = document.documentElement.lang === "en" ? "en" : "tr";

    const render = () => {
      chip.className = "cat-chip tone-" + toneInput.value;
      chipIcon.className = "bi " + (/^bi-[a-z0-9-]+$/.test(icon.value.trim()) ? icon.value.trim() : "bi-tag");
      label.textContent = (language === "en" ? nameEn.value : nameTr.value).trim() || "…";
      form.querySelectorAll("[data-tone]").forEach((button) => {
        const selected = button.dataset.tone === toneInput.value;
        button.classList.toggle("border", selected);
        button.classList.toggle("border-3", selected);
        button.classList.toggle("border-dark", selected);
        button.setAttribute("aria-pressed", selected ? "true" : "false");
      });
    };

    form.querySelectorAll("[data-tone]").forEach((button) => {
      button.addEventListener("click", () => { toneInput.value = button.dataset.tone; render(); });
    });
    [nameTr, nameEn, icon].forEach((el) => el.addEventListener("input", render));
    render();
  })();

  // ---------- Rule form: districts follow the selected city ----------
  (function ruleForm() {
    const form = document.querySelector("[data-rule-form]");
    if (!form) return;

    const city = form.querySelector("[data-rule-city]");
    const district = form.querySelector("[data-rule-district]");
    if (!city || !district) return;

    const update = () => {
      let selectedHidden = false;
      district.querySelectorAll("option[data-city]").forEach((option) => {
        const visible = option.dataset.city === city.value;
        option.hidden = !visible;
        option.disabled = !visible;
        if (!visible && option.selected) selectedHidden = true;
      });
      if (selectedHidden) district.value = "";
    };
    city.addEventListener("change", update);
    update();
  })();

  // =====================================================================================================
  // Institution panel: request details, map and dashboard charts
  // =====================================================================================================

  const tones = ["blue", "coral", "sun", "mint", "violet"];
  const statuses = ["New", "UnderReview", "InProgress", "Solved", "Rejected"];

  // ---------- Small helpers ----------
  /** Shows (or clears) a client-side error under a field. Reuses the server error span when it exists. */
  const setError = (holder, selector, message) => {
    const span = holder.querySelector(selector);
    if (!span) return;
    span.textContent = message;
    span.className = message ? "field-error field-validation-error" : "field-validation-valid";
  };

  // ---------- Tabs of the manage card ----------
  (function manageTabs() {
    const tabs = document.querySelectorAll("[data-tab]");
    if (!tabs.length) return;
    const show = (key) => {
      tabs.forEach((tab) => {
        const active = tab.dataset.tab === key;
        tab.classList.toggle("active", active);
        tab.setAttribute("aria-selected", active ? "true" : "false");
      });
      document.querySelectorAll("[data-pane]").forEach((pane) => { pane.hidden = pane.dataset.pane !== key; });
      if (key === "msg") {
        const chat = document.querySelector("[data-chat]");
        if (chat) chat.scrollTop = chat.scrollHeight;
      }
    };
    tabs.forEach((tab) => tab.addEventListener("click", () => show(tab.dataset.tab)));
    const initial = document.querySelector("[data-tab].active");
    if (initial) show(initial.dataset.tab);
  })();

  // ---------- Status form ----------
  (function statusForm() {
    const form = document.querySelector("[data-status-form]");
    if (!form) return;

    const value = form.querySelector("[data-status-value]");
    const submit = form.querySelector("[data-status-submit]");
    const note = form.querySelector("textarea[name='statusForm.Note']");
    const hint = form.querySelector("[data-note-hint]");
    const afterBlock = form.querySelector("[data-after-block]");
    const afterInput = form.querySelector("[data-after-input]");
    const afterName = form.querySelector("[data-after-name]");
    const defaultAfterLabel = afterName ? afterName.textContent : "";
    const maxBytes = 5 * 1024 * 1024;
    const allowed = /\.(jpe?g|png|webp)$/i;

    const refresh = () => {
      const current = value.value;
      form.querySelectorAll("[data-pick]").forEach((button) => {
        statuses.forEach((s) => button.classList.remove("sel-" + s));
        if (button.dataset.pick === current) button.classList.add("sel-" + current);
      });
      submit.disabled = !current;
      afterBlock.hidden = current !== "Solved";
      hint.textContent = "· " + (current === "Rejected" ? form.dataset.hintRequired : form.dataset.hintOptional);
    };

    form.querySelectorAll("[data-pick]").forEach((button) => {
      button.addEventListener("click", () => {
        if (button.disabled || !statuses.includes(button.dataset.pick)) return;
        value.value = button.dataset.pick;
        setError(form, "[data-pick-error]", "");
        refresh();
      });
    });

    afterInput.addEventListener("change", () => {
      setError(form, "[data-after-error]", "");
      afterName.textContent = defaultAfterLabel;
      const file = afterInput.files && afterInput.files[0];
      if (!file) return;
      if (!allowed.test(file.name) || !/^image\/(jpeg|png|webp)$/.test(file.type)) {
        afterInput.value = "";
        setError(form, "[data-after-error]", file.name + ": " + afterInput.dataset.errType);
      } else if (file.size > maxBytes) {
        afterInput.value = "";
        setError(form, "[data-after-error]", file.name + ": " + afterInput.dataset.errSize);
      } else {
        afterName.textContent = file.name;
      }
    });

    form.addEventListener("submit", (e) => {
      let valid = true;
      if (!value.value) { setError(form, "[data-pick-error]", form.dataset.pickMsg); valid = false; }
      if (value.value === "Rejected" && !note.value.trim()) { setError(form, "[data-note-error]", form.dataset.noteRequiredMsg); valid = false; }
      if (!valid) e.preventDefault();
    });
    note.addEventListener("input", () => setError(form, "[data-note-error]", ""));
    refresh();
  })();

  // ---------- Transfer form (validation runs before the confirm dialog) ----------
  (function transferForm() {
    const form = document.querySelector("[data-transfer-form]");
    if (!form) return;
    const target = form.elements["transferForm.TargetInstitutionId"];
    const note = form.elements["transferForm.Note"];
    form.addEventListener("submit", (e) => {
      let valid = true;
      if (!target.value) { setError(form, "[data-target-error]", form.dataset.requiredMsg); valid = false; }
      if (!note.value.trim()) { setError(form, "[data-note-error]", form.dataset.noteRequiredMsg); valid = false; }
      if (!valid) { e.preventDefault(); e.stopImmediatePropagation(); }
    });
    target.addEventListener("change", () => setError(form, "[data-target-error]", ""));
    note.addEventListener("input", () => setError(form, "[data-note-error]", ""));
  })();

  // ---------- Admin: assign form (an institution has to be chosen; runs before the confirm dialog) ----------
  (function assignForm() {
    const form = document.querySelector("[data-assign-form]");
    if (!form) return;
    const target = form.elements["assignForm.InstitutionId"];
    form.addEventListener("submit", (e) => {
      if (!target.value) {
        e.preventDefault();
        e.stopImmediatePropagation();
        setError(form, "[data-target-error]", form.dataset.requiredMsg);
      }
    });
    target.addEventListener("change", () => setError(form, "[data-target-error]", ""));
  })();

  // ---------- Admin: status form (any status; a rejection needs a note; the current status is a no-op) ----------
  (function adminStatusForm() {
    const form = document.querySelector("[data-admin-status-form]");
    if (!form) return;
    const select = form.elements["statusForm.Status"];
    const note = form.elements["statusForm.Note"];
    const hint = form.querySelector("[data-note-hint]");

    select.addEventListener("change", () => {
      setError(form, "[data-status-error]", "");
      hint.textContent = "· " + (select.value === "Rejected" ? form.dataset.hintRequired : form.dataset.hintOptional);
    });
    note.addEventListener("input", () => setError(form, "[data-note-error]", ""));
    form.addEventListener("submit", (e) => {
      let valid = true;
      if (select.value === form.dataset.current) { setError(form, "[data-status-error]", form.dataset.sameMsg); valid = false; }
      if (select.value === "Rejected" && !note.value.trim()) { setError(form, "[data-note-error]", form.dataset.noteRequiredMsg); valid = false; }
      if (!valid) e.preventDefault();
    });
  })();

  // ---------- Message form ----------
  (function messageForm() {
    const form = document.querySelector("[data-message-form]");
    if (!form) return;
    const body = form.elements["messageForm.Body"];
    form.addEventListener("submit", (e) => {
      if (!body.value.trim()) { e.preventDefault(); setError(form, "[data-body-error]", form.dataset.requiredMsg); }
    });
    body.addEventListener("input", () => setError(form, "[data-body-error]", ""));
  })();

  // ---------- Photo viewer (Bootstrap modal) ----------
  (function photoViewer() {
    const cells = Array.from(document.querySelectorAll("[data-photo-src]"));
    const modalEl = document.getElementById("photoModal");
    if (!cells.length || !modalEl || !window.bootstrap) return;

    const modal = bootstrap.Modal.getOrCreateInstance(modalEl);
    const image = modalEl.querySelector("[data-photo-image]");
    const label = modalEl.querySelector("[data-photo-label]");
    const counter = modalEl.querySelector("[data-photo-counter]");
    let index = 0;

    const render = () => {
      const cell = cells[index];
      image.src = cell.dataset.photoSrc;
      label.textContent = cell.dataset.photoLabel;
      counter.textContent = (index + 1) + " / " + cells.length;
    };
    const open = (i) => { index = i; render(); modal.show(); };
    const step = (delta) => { index = (index + delta + cells.length) % cells.length; render(); };

    cells.forEach((cell, i) => {
      cell.addEventListener("click", () => open(i));
      cell.addEventListener("keydown", (e) => { if (e.key === "Enter" || e.key === " ") { e.preventDefault(); open(i); } });
    });
    modalEl.querySelector("[data-photo-prev]").addEventListener("click", () => step(-1));
    modalEl.querySelector("[data-photo-next]").addEventListener("click", () => step(1));
    modalEl.addEventListener("keydown", (e) => {
      if (e.key === "ArrowLeft") step(-1);
      if (e.key === "ArrowRight") step(1);
    });
  })();

  // ---------- Maps (Leaflet + OpenStreetMap tiles) ----------
  /** Round pin in the tone of the status / category. Icon and tone are checked before they are used as class names. */
  const pinIcon = (tone, icon, big) => {
    const safeTone = tones.includes(tone) ? tone : "blue";
    const safeIcon = /^bi-[a-z0-9-]+$/.test(icon) ? icon : "bi-geo-alt-fill";
    const pin = document.createElement("div");
    pin.className = "map-pin" + (big ? " big" : "");
    pin.style.background = "var(--ui-" + safeTone + ")";
    const glyph = document.createElement("i");
    glyph.className = "bi " + safeIcon;
    pin.appendChild(glyph);
    return L.divIcon({
      className: "", html: pin, iconSize: big ? [40, 40] : [30, 30], iconAnchor: big ? [20, 46] : [15, 36], popupAnchor: [0, -34]
    });
  };
  const createMap = (element, options) => {
    const map = L.map(element, options).setView([parseFloat(element.dataset.lat), parseFloat(element.dataset.lng)], Number(element.dataset.zoom) || 15);
    map.attributionControl.setPrefix(false);
    L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", { maxZoom: 19, attribution: "© OpenStreetMap" }).addTo(map);
    setTimeout(() => map.invalidateSize(), 60);
    return map;
  };

  // Small map of one request (details page)
  (function detailMap() {
    const element = document.querySelector("[data-detail-map]");
    if (!element || !window.L) return;
    const lat = parseFloat(element.dataset.lat);
    const lng = parseFloat(element.dataset.lng);
    if (Number.isNaN(lat) || Number.isNaN(lng)) return;
    const map = createMap(element, { scrollWheelZoom: false, minZoom: 8, maxZoom: 18 });
    L.marker([lat, lng], { icon: pinIcon(element.dataset.tone, element.dataset.icon, true), keyboard: false }).addTo(map);
  })();

  // Map of all requests of the institution
  (function requestMap() {
    const element = document.querySelector("[data-incident-map]");
    if (!element || !window.L) return;
    const map = createMap(element, { scrollWheelZoom: true, minZoom: 8, maxZoom: 18 });
    element.dataset.zoom = element.dataset.zoom || "12";

    // Pins / density switch. The choice is remembered per browser (a convenience only, so every storage call is guarded).
    const storageKey = "urbanissue.panelMapMode";
    const readMode = () => { try { return localStorage.getItem(storageKey) === "heat" ? "heat" : "pins"; } catch { return "pins"; } };
    const saveMode = (value) => { try { localStorage.setItem(storageKey, value); } catch { /* ignore */ } };
    let mode = readMode();
    let pinLayer = null;
    let heatLayer = null;
    const buttons = document.querySelectorAll("[data-map-mode]");
    const heatLegend = document.querySelector("[data-heat-legend]");
    const pinLegend = document.querySelector("[data-pin-legend]");
    const applyMode = () => {
      buttons.forEach((button) => {
        const on = button.dataset.mapMode === mode;
        button.classList.toggle("active", on);
        button.setAttribute("aria-pressed", on ? "true" : "false");
      });
      if (heatLegend) heatLegend.hidden = mode !== "heat";
      if (pinLegend) pinLegend.hidden = mode === "heat";
      if (!pinLayer) return; // the data has not arrived yet; applied again when it has
      if (mode === "heat" && heatLayer) { map.removeLayer(pinLayer); heatLayer.addTo(map); }
      else { if (heatLayer) map.removeLayer(heatLayer); pinLayer.addTo(map); }
    };
    buttons.forEach((button) => button.addEventListener("click", () => {
      mode = button.dataset.mapMode === "heat" ? "heat" : "pins";
      saveMode(mode);
      applyMode();
    }));
    applyMode();

    fetch(element.dataset.url, { credentials: "same-origin", headers: { Accept: "application/json" } })
      .then((response) => (response.ok ? response.json() : []))
      .then((pins) => {
        const group = L.featureGroup();
        pins.forEach((pin) => {
          const marker = L.marker([pin.lat, pin.lng], { icon: pinIcon(pin.tone, pin.icon, false), title: pin.category + " #" + pin.id });
          const box = document.createElement("div");
          const title = document.createElement("div");
          title.className = "fw-bold";
          title.style.fontSize = "13px";
          title.textContent = pin.category + " · #" + pin.id;
          const text = document.createElement("div");
          text.className = "my-2";
          text.style.cssText = "font-size:12.5px;line-height:1.4";
          text.textContent = pin.text;
          const footer = document.createElement("div");
          footer.className = "d-flex justify-content-between align-items-center";
          const badge = document.createElement("span");
          badge.className = "badge-pill" + (statuses.includes(pin.status) ? " st-" + pin.status : "");
          badge.textContent = pin.statusText;
          const link = document.createElement("a");
          link.className = "fw-bold";
          link.style.fontSize = "12.5px";
          link.href = pin.url;
          link.textContent = element.dataset.detailsLabel + " →";
          footer.append(badge, link);
          box.append(title, text, footer);
          marker.bindPopup(box);
          group.addLayer(marker);
        });
        // Density: open requests weigh fully, solved and rejected ones less, so the open problem areas stand out.
        const weight = (pin) => (pin.status === "Solved" || pin.status === "Rejected" ? 0.35 : 1);
        pinLayer = group;
        heatLayer = !L.heatLayer ? null : L.heatLayer(pins.map((pin) => [pin.lat, pin.lng, weight(pin)]), {
          radius: 32, blur: 24, max: 2, minOpacity: 0.3, maxZoom: 13,
          gradient: { 0.2: "#2F6BFF", 0.45: "#12B886", 0.7: "#FFC531", 1: "#FF5C4D" }
        });
        applyMode();
        if (pins.length > 1) map.fitBounds(group.getBounds().pad(0.15), { maxZoom: 14 });
        else if (pins.length === 1) map.setView([pins[0].lat, pins[0].lng], 15);
      })
      .catch(() => { /* the map stays at its start position */ });
  })();

  // ---------- Dashboard charts (Chart.js, loaded only on the dashboard) ----------
  (function charts() {
    const canvases = document.querySelectorAll("canvas[data-chart]");
    if (!canvases.length || !window.Chart) return;

    Chart.defaults.font.family = "'Plus Jakarta Sans', system-ui, sans-serif";
    Chart.defaults.font.size = 12;
    Chart.defaults.color = "#667085";
    Chart.defaults.plugins.legend.display = false;
    Chart.defaults.plugins.tooltip.backgroundColor = "#14161F";
    Chart.defaults.plugins.tooltip.padding = 10;
    Chart.defaults.plugins.tooltip.cornerRadius = 10;
    Chart.defaults.plugins.tooltip.displayColors = false;

    const grid = { color: "#EFEDE7", drawTicks: false };
    canvases.forEach((canvas) => {
      let spec;
      try { spec = JSON.parse(canvas.dataset.chart); } catch (error) { return; }

      if (spec.kind === "line") {
        new Chart(canvas, {
          type: "line",
          data: { labels: spec.labels, datasets: [{ data: spec.values, borderColor: "#2F6BFF", backgroundColor: "rgba(47,107,255,.08)", fill: true, tension: 0.35, borderWidth: 2, pointRadius: 0, pointHoverRadius: 5, pointBackgroundColor: "#2F6BFF", pointBorderColor: "#fff", pointBorderWidth: 2 }] },
          options: {
            responsive: true, maintainAspectRatio: false, interaction: { mode: "index", intersect: false },
            scales: { x: { grid: { display: false }, border: { display: false }, ticks: { maxTicksLimit: 7, maxRotation: 0 } }, y: { grid, border: { display: false }, beginAtZero: true, ticks: { precision: 0, maxTicksLimit: 5 } } }
          }
        });
        return;
      }

      const horizontal = spec.kind === "barh";
      const colors = spec.colors && spec.colors.length === 1 ? spec.values.map(() => spec.colors[0]) : spec.colors;
      new Chart(canvas, {
        type: "bar",
        data: { labels: spec.labels, datasets: [{ data: spec.values, backgroundColor: colors, borderRadius: 4, borderSkipped: "start", barThickness: 18, maxBarThickness: 22 }] },
        options: {
          indexAxis: horizontal ? "y" : "x", responsive: true, maintainAspectRatio: false, interaction: { mode: "nearest", intersect: false },
          scales: {
            x: { grid: horizontal ? grid : { display: false }, border: { display: false }, ticks: { precision: 0, padding: 6 } },
            y: { grid: horizontal ? { display: false } : grid, border: { display: false }, ticks: { precision: 0, padding: 6 } }
          }
        }
      });
    });
  })();
})();
