/* UrbanIssue — report wizard (PROJECT_PLAN 8.3). One page, five steps, one form.
   Steps are shown and hidden here; every step is checked before the next one opens, the server checks the post again.
   The page gives its texts, URLs and the values of a failed post in <script id="wizard-config"> (see Views/Incidents/Create.cshtml). */
(function () {
  "use strict";

  const root = document.getElementById("wizard");
  const configElement = document.getElementById("wizard-config");
  if (!root || !configElement) return;

  const cfg = JSON.parse(configElement.textContent);
  const T = cfg.texts;
  const $ = (id) => document.getElementById(id);
  const fill = (text, values) => text.replace(/\{(\w+)\}/g, (_, key) => (values[key] !== undefined ? values[key] : ""));
  const MAX_PHOTOS = 4;
  const MAX_BYTES = 5 * 1024 * 1024;
  const STEPS = 5;

  const form = $("wForm");
  const initial = cfg.initial;
  const state = {
    step: 1,
    files: [],
    lat: initial.latitude ? parseFloat(initial.latitude) : cfg.map.lat,
    lng: initial.longitude ? parseFloat(initial.longitude) : cfg.map.lng,
    outside: false,
    // after a failed post the category may be gone; only a category that is on the page counts
    categoryId: document.querySelector('[data-cat="' + initial.categoryId + '"]') ? initial.categoryId : null,
    isPublic: initial.isPublic !== false,
    duplicateSkip: null,
    sending: false
  };

  // ---------- helpers ----------
  function setInvalid(element, invalid) {
    element.classList.toggle("is-invalid", invalid);
    return !invalid;
  }

  function element(tag, className, text) {
    const el = document.createElement(tag);
    if (className) el.className = className;
    if (text !== undefined) el.textContent = text;
    return el;
  }

  async function getJson(url, params) {
    const response = await fetch(url + "?" + new URLSearchParams(params).toString(), { credentials: "same-origin", headers: { Accept: "application/json" } });
    if (!response.ok) throw new Error(String(response.status));
    return response.json();
  }

  // ---------- 1 photos ----------
  const photosInput = $("photosInput");

  function syncPhotosInput() {
    // the visible picker only collects; the named input is what the form posts
    const transfer = new DataTransfer();
    state.files.forEach((file) => transfer.items.add(file));
    photosInput.files = transfer.files;
  }

  function showPhotoError(message) {
    const box = $("wPhotoErr");
    box.textContent = message || "";
    box.classList.toggle("d-none", !message);
  }

  function drawThumbs() {
    const box = $("wThumbs");
    box.replaceChildren();
    for (let i = 0; i < MAX_PHOTOS; i++) {
      const slot = element("div", "thumb-slot");
      const file = state.files[i];
      if (file) {
        const image = document.createElement("img");
        image.src = URL.createObjectURL(file);
        image.alt = "";
        image.onload = () => URL.revokeObjectURL(image.src);
        const remove = element("button", "rm");
        remove.type = "button";
        remove.setAttribute("aria-label", T.remove);
        remove.innerHTML = '<i class="bi bi-x-lg"></i>';
        remove.addEventListener("click", () => { state.files.splice(i, 1); syncPhotosInput(); drawThumbs(); });
        slot.append(image, remove);
      } else {
        slot.innerHTML = '<i class="bi bi-image"></i>';
      }
      box.appendChild(slot);
    }
    $("wRemain").textContent = fill(T.photosRemaining, { n: MAX_PHOTOS - state.files.length });
    $("dz").style.opacity = state.files.length >= MAX_PHOTOS ? ".5" : "";
  }

  function addFiles(files) {
    showPhotoError("");
    for (const file of files) {
      if (state.files.length >= MAX_PHOTOS) { showPhotoError(T.maxPhotos); break; }
      const allowedType = ["image/jpeg", "image/png", "image/webp"].includes(file.type) && /\.(jpe?g|png|webp)$/i.test(file.name);
      if (!allowedType) { showPhotoError(file.name + ": " + T.invalidType); continue; }
      if (file.size > MAX_BYTES) { showPhotoError(file.name + ": " + T.tooLarge); continue; }
      state.files.push(file);
    }
    syncPhotosInput();
    drawThumbs();
  }

  $("wFile").addEventListener("change", (e) => { addFiles([...e.target.files]); e.target.value = ""; });
  $("wCamera").addEventListener("change", (e) => { addFiles([...e.target.files]); e.target.value = ""; }); // a photo taken with the camera
  // computers: the camera button opens a live camera view (the capture attribute only works on phones)
  const cameraButton = document.querySelector(".btn-camera");
  if (cameraButton && navigator.mediaDevices?.getUserMedia && !matchMedia("(pointer: coarse)").matches) {
    cameraButton.addEventListener("click", async (e) => {
      e.preventDefault();
      let stream;
      try { stream = await navigator.mediaDevices.getUserMedia({ video: { facingMode: "environment" }, audio: false }); }
      catch { showPhotoError(T.cameraError); return; }
      const overlay = document.createElement("div");
      overlay.className = "cam-overlay";
      overlay.innerHTML = '<div class="cam-box"><video autoplay playsinline muted></video><div class="d-flex gap-2 mt-3"><button type="button" class="btn btn-primary flex-grow-1" data-cam="shot"><i class="bi bi-camera-fill me-2"></i></button><button type="button" class="btn btn-outline-secondary" data-cam="close"></button></div></div>';
      const video = overlay.querySelector("video");
      overlay.querySelector('[data-cam="shot"]').append(T.cameraCapture);
      overlay.querySelector('[data-cam="close"]').textContent = T.cameraClose;
      video.srcObject = stream;
      const close = () => { stream.getTracks().forEach((t) => t.stop()); overlay.remove(); };
      overlay.addEventListener("click", (ev) => {
        const action = ev.target.closest("[data-cam]")?.dataset.cam;
        if (ev.target === overlay || action === "close") { close(); return; }
        if (action !== "shot" || !video.videoWidth) return;
        const canvas = document.createElement("canvas");
        canvas.width = video.videoWidth; canvas.height = video.videoHeight;
        canvas.getContext("2d").drawImage(video, 0, 0);
        canvas.toBlob((blob) => { if (blob) addFiles([new File([blob], "camera-" + Date.now() + ".jpg", { type: "image/jpeg" })]); close(); }, "image/jpeg", 0.9);
      });
      document.body.appendChild(overlay);
    });
  }
  const dropZone = $("dz");
  ["dragenter", "dragover"].forEach((name) => dropZone.addEventListener(name, (e) => { e.preventDefault(); dropZone.classList.add("drag"); }));
  ["dragleave", "drop"].forEach((name) => dropZone.addEventListener(name, (e) => { e.preventDefault(); dropZone.classList.remove("drag"); }));
  dropZone.addEventListener("drop", (e) => addFiles([...e.dataTransfer.files]));
  drawThumbs();

  // ---------- 2 description and visibility ----------
  const description = $("wDesc");
  const countDescription = () => {
    // spaces and line breaks do not count; whatever goes past the limit is cut off, like maxlength would
    let used = 0;
    let end = 0;
    for (; end < description.value.length; end++) {
      if (!/\s/.test(description.value[end]) && ++used > 1000) { used--; break; }
    }
    if (end < description.value.length) description.value = description.value.slice(0, end);
    $("wCount").textContent = used + " / 1000";
  };
  description.addEventListener("input", () => { description.classList.remove("is-invalid"); countDescription(); });
  countDescription();

  function drawVisibility() {
    document.querySelectorAll("[data-vis]").forEach((el) => {
      const on = (el.dataset.vis === "1") === state.isPublic;
      el.classList.toggle("selected", on);
      el.setAttribute("aria-checked", on);
    });
    $("fPublic").value = state.isPublic ? "true" : "false";
  }
  document.querySelectorAll("[data-vis]").forEach((el) => {
    const choose = () => { state.isPublic = el.dataset.vis === "1"; drawVisibility(); };
    el.addEventListener("click", choose);
    el.addEventListener("keydown", (e) => { if (e.key === "Enter" || e.key === " ") { e.preventDefault(); choose(); } });
  });
  drawVisibility();

  // ---------- 3 location ----------
  const address = $("wAddr");
  const districtSelect = $("wDist");
  const citySelect = $("wCity");
  let picker = null;

  function showOutside(show) {
    const box = $("wOutside");
    box.classList.toggle("d-none", !show);
    box.querySelector("span").textContent = T.outOfArea;
  }

  function writeCoordinates() {
    $("fLat").value = state.lat.toFixed(6);
    $("fLng").value = state.lng.toFixed(6);
  }

  function onPosition(place) {
    state.lat = place.lat;
    state.lng = place.lng;
    writeCoordinates();
    state.outside = !place.inBounds || place.cityKnown === false;
    showOutside(state.outside);
    $("fRoad").value = place.roadClass || ""; // in the background; never shown to the citizen
    if (state.outside) {
      districtSelect.value = "";
      return;
    }
    if (place.address) address.value = place.address;
    if (place.districtId) {
      if (place.cityId) citySelect.value = place.cityId;
      districtSelect.value = place.districtId;
      districtSelect.classList.remove("is-invalid");
    } else if (place.address !== null || place.lookupFailed) {
      districtSelect.value = ""; // the answer named no district of ours: never keep the one of the previous pin
    }
    if (place.address) address.classList.remove("is-invalid");
    if (place.lookupFailed) window.UrbanIssue.toast(T.addressFailed, "warn");
  }

  function startMap() {
    if (picker) { picker.invalidate(); return; }
    picker = window.UrbanIssueMap.create({
      el: $("wMap"), lat: state.lat, lng: state.lng, zoom: 14, bounds: cfg.map.bounds, cities: cfg.cities, language: cfg.language,
      roadClassUrl: cfg.urls.roadClass, onChange: onPosition,
      onGeolocationDenied: () => window.UrbanIssue.toast(T.geoDenied, "warn")
    });
    // first visit: look up the address of the starting point (a failed post keeps what the citizen had)
    if (!initial.address) picker.lookupNow(state.lat, state.lng);
  }
  $("wGeo").addEventListener("click", () => { startMap(); picker.locate(); });
  address.addEventListener("input", () => address.classList.remove("is-invalid"));
  districtSelect.addEventListener("change", () => { if (districtSelect.value) { state.outside = false; showOutside(false); districtSelect.classList.remove("is-invalid"); } });
  writeCoordinates();

  // ---------- 4 category and the duplicate hint (PROJECT_PLAN 6.5.1) ----------
  function drawCategories() {
    document.querySelectorAll("[data-cat]").forEach((button) => {
      const on = Number(button.dataset.cat) === state.categoryId;
      button.classList.toggle("selected", on);
      button.setAttribute("aria-checked", on);
    });
    $("fCategory").value = state.categoryId || "";
  }

  const duplicateKey = () => state.categoryId + "|" + state.lat.toFixed(5) + "|" + state.lng.toFixed(5) + "|" + $("wDesc").value.trim();
  let duplicateAnswer = null; // the last question and its answer, so that the same thing is not asked twice
  let duplicateChecked = null; // the key whose answer is on the screen

  // with the description the AI judges; without an answer (limit, error) the same-category rule
  function findDuplicates(key) {
    if (duplicateAnswer?.key !== key) duplicateAnswer = { key, items: askDuplicates() };
    return duplicateAnswer.items;
  }

  async function askDuplicates() {
    const data = new FormData();
    data.set("__RequestVerificationToken", window.UrbanIssue.csrfToken());
    data.set("description", $("wDesc").value.trim());
    let items;
    try {
      const pin = new URLSearchParams({ lat: state.lat, lng: state.lng, categoryId: state.categoryId }); // in the address: form numbers follow the page language
      const response = await fetch(cfg.urls.duplicates + "?" + pin, { method: "POST", body: data, credentials: "same-origin" });
      if (!response.ok) throw new Error(String(response.status));
      items = await response.json();
    } catch {
      items = await getJson(cfg.urls.nearby, { lat: state.lat, lng: state.lng, categoryId: state.categoryId });
    }
    return items;
  }
  let duplicateRequest = 0;

  function duplicateItem(item) {
    const row = element("div", "duplicate-item");
    const photo = element("div", "duplicate-photo");
    if (item.coverUrl) { const image = document.createElement("img"); image.src = item.coverUrl; image.alt = ""; photo.appendChild(image); }
    const body = element("div", "flex-grow-1");
    body.style.minWidth = "0";
    body.appendChild(element("div", "fw-semibold duplicate-desc", item.description));
    const place = element("div", "small text-muted text-truncate");
    place.innerHTML = '<i class="bi bi-geo-alt me-1"></i>';
    place.append(document.createTextNode(item.address));
    const meta = element("div", "d-flex flex-wrap align-items-center gap-2 mt-2");
    const status = element("span", "badge-pill st-" + item.status, item.statusLabel);
    const away = element("span", "small text-muted fw-semibold", fill(T.duplicateAway, { n: item.meters }));
    const count = element("span", "vote");
    count.innerHTML = '<i class="bi bi-arrow-up-circle"></i>';
    count.append(element("span", "n", String(item.supportCount)));
    meta.append(status, away, count);
    body.append(place, meta);
    // already supported by this citizen: the same call would take the support back, so it only opens the "saved" screen
    const support = element("button", item.supported ? "btn btn-outline-dark btn-sm align-self-center" : "btn btn-primary btn-sm align-self-center");
    support.type = "button";
    support.innerHTML = '<i class="bi ' + (item.supported ? "bi-check-circle-fill" : "bi-arrow-up-circle") + '"></i>';
    support.append(document.createTextNode(item.supported ? T.supportedButton : T.support));
    support.addEventListener("click", () => {
      if (item.supported) window.location.href = cfg.urls.supported.replace("__ID__", item.id);
      else supportAndFinish(item, support);
    });
    row.append(photo, body, support);
    return row;
  }

  async function supportAndFinish(item, button) {
    button.disabled = true;
    try {
      const response = await window.UrbanIssue.post(cfg.urls.support.replace("__ID__", item.id));
      if (response.ok) {
        // the support is saved: no new report; the wizard ends here
        window.location.href = cfg.urls.supported.replace("__ID__", item.id);
        return;
      }
      if (response.status === 409) window.UrbanIssue.toast(T.closed, "info");
    } catch { /* the toast below covers it */ }
    button.disabled = false;
  }

  async function renderDuplicate(scrollTo) {
    const box = $("wDuplicate");
    const request = ++duplicateRequest;
    const hide = () => { box.classList.add("d-none"); box.replaceChildren(); };
    if (!state.categoryId || state.duplicateSkip === duplicateKey()) { hide(); return; }

    const key = duplicateKey();
    let items = [];
    try {
      items = await findDuplicates(key);
    } catch { duplicateAnswer = null; }
    if (request !== duplicateRequest) return; // a newer choice replaced this one
    duplicateChecked = key;
    if (!items.length) { hide(); return; }

    const card = element("div", "ui-card ui-card-pad duplicate-card");
    const head = element("div", "d-flex align-items-start gap-3 mb-3");
    head.innerHTML = '<span class="icon-circle tone-sun"><i class="bi bi-exclamation-triangle-fill"></i></span>';
    const heading = element("div");
    heading.append(element("div", "fw-bold", T.duplicateTitle), element("div", "small text-muted", T.duplicateLead));
    head.appendChild(heading);
    const list = element("div", "d-grid gap-3");
    items.forEach((item) => list.appendChild(duplicateItem(item)));
    const footer = element("div", "mt-3");
    const notSame = element("button", "btn btn-outline-dark w-100", T.duplicateNotSame);
    notSame.type = "button";
    notSame.addEventListener("click", () => { state.duplicateSkip = duplicateKey(); hide(); });
    footer.appendChild(notSame);
    card.append(head, list, footer);
    box.replaceChildren(card);
    box.classList.remove("d-none");
    if (scrollTo) box.scrollIntoView({ behavior: "smooth", block: "center" }); // on a phone the grid is long: bring the hint into view
  }

  document.querySelectorAll("[data-cat]").forEach((button) => button.addEventListener("click", () => {
    state.categoryId = Number(button.dataset.cat);
    $("wCatErr").classList.add("d-none");
    drawCategories();
    renderDuplicate(true);
  }));
  drawCategories();

  // ---------- 5 summary ----------
  function institutionLogo(institution) {
    const logo = element("span", "inst-logo tone-blue");
    logo.style.cssText = "width:44px;height:44px;font-size:12px";
    logo.appendChild(element("span", "mono", institution.initials));
    if (institution.logoUrl) {
      logo.classList.add("has-logo");
      const image = document.createElement("img");
      image.src = institution.logoUrl;
      image.alt = "";
      image.addEventListener("error", () => { image.remove(); logo.classList.remove("has-logo"); });
      logo.appendChild(image);
    }
    return logo;
  }

  function summaryRow(label, value) {
    const row = element("div", "summary-row");
    row.appendChild(element("div", "k", label));
    const v = element("div", "v");
    if (value instanceof Node) v.appendChild(value); else v.textContent = value;
    row.appendChild(v);
    return row;
  }

  async function renderSummary() {
    const box = $("wSummary");
    box.replaceChildren();

    const thumbs = element("div", "d-flex gap-2 mb-3 overflow-auto");
    state.files.forEach((file) => {
      const frame = element("div");
      frame.style.cssText = "width:96px;height:96px;border-radius:16px;overflow:hidden;flex-shrink:0";
      const image = document.createElement("img");
      image.src = URL.createObjectURL(file);
      image.alt = "";
      image.style.cssText = "width:100%;height:100%;object-fit:cover";
      image.onload = () => URL.revokeObjectURL(image.src);
      frame.appendChild(image);
      thumbs.appendChild(frame);
    });
    box.appendChild(thumbs);

    const chosen = document.querySelector('[data-cat="' + state.categoryId + '"]');
    const card = element("div", "ui-card px-4 py-2");
    const category = element("span", "cat-line");
    if (chosen) {
      category.appendChild(chosen.querySelector(".cat-chip").cloneNode(true));
      category.appendChild(element("span", "", chosen.querySelector("span:not(.cat-chip)").textContent));
    }
    const district = districtSelect.selectedOptions[0] ? districtSelect.selectedOptions[0].textContent : "";
    const where = element("div");
    where.append(document.createTextNode(address.value.trim()));
    where.appendChild(element("div", "small text-muted", district + " / " + citySelect.selectedOptions[0].textContent + " · " + state.lat.toFixed(5) + ", " + state.lng.toFixed(5)));
    const visibility = element("span", "badge-pill " + (state.isPublic ? "tone-mint" : "tone-violet"));
    visibility.innerHTML = '<i class="bi ' + (state.isPublic ? "bi-globe2" : "bi-lock-fill") + '"></i>';
    visibility.append(document.createTextNode(state.isPublic ? T.public : T.private));
    card.append(summaryRow(T.category, category), summaryRow(T.location, where), summaryRow(T.description, description.value.trim()), summaryRow(T.visibility, visibility));
    box.appendChild(card);

    // who gets the report: the server finds the institution, the same way it will when the form is posted
    const routeBox = element("div", "route-box mt-3 tone-sun");
    box.appendChild(routeBox);
    try {
      const result = await getJson(cfg.urls.resolve, {
        categoryId: state.categoryId, cityId: citySelect.value, districtId: districtSelect.value, roadClass: $("fRoad").value
      });
      const text = element("div");
      const label = element("div", "small fw-semibold", T.responsible);
      label.style.opacity = ".8";
      text.appendChild(label);
      if (result.institution) {
        routeBox.className = "route-box mt-3 tone-blue";
        routeBox.appendChild(institutionLogo(result.institution));
        text.appendChild(element("div", "fw-bold", result.institution.name));
      } else {
        routeBox.innerHTML = '<span class="icon-circle vivid-sun"><i class="bi bi-hourglass-split"></i></span>';
        text.appendChild(element("div", "fw-bold", T.noRule));
        const note = element("div", "small", T.noRuleText);
        note.style.opacity = ".85";
        text.appendChild(note);
      }
      routeBox.appendChild(text);
    } catch {
      routeBox.remove(); // the summary stays usable; the server routes the report anyway
    }
  }

  // ---------- steps ----------
  function show() {
    document.querySelectorAll(".wiz-step").forEach((section) => section.classList.toggle("active", Number(section.dataset.step) === state.step));
    $("wN").textContent = state.step;
    $("wTitle").textContent = document.querySelector('.wiz-step[data-step="' + state.step + '"]').dataset.title;
    $("wBar").style.width = (state.step / STEPS * 100) + "%";
    document.querySelectorAll("[data-sl]").forEach((label) => {
      const n = Number(label.dataset.sl);
      label.className = n < state.step ? "done" : n === state.step ? "current" : "";
      const dot = label.querySelector("i");
      dot.className = n < state.step ? "bi bi-check-circle-fill" : "bi bi-circle-fill";
      dot.style.fontSize = n < state.step ? "12px" : "6px";
    });
    const next = $("wNext");
    next.replaceChildren();
    if (state.step === STEPS) next.innerHTML = '<i class="bi bi-send-fill"></i>'; else next.append();
    next.append(document.createTextNode(state.step === STEPS ? T.submit : T.next));
    if (state.step < STEPS) next.insertAdjacentHTML("beforeend", '<i class="bi bi-arrow-right"></i>');

    if (state.step === 3) setTimeout(startMap, 30); // the map needs a visible container
    if (state.step === 4) renderDuplicate(false);
    if (state.step === 5) renderSummary();
    window.scrollTo({ top: 0, behavior: "smooth" });
  }

  function validStep() {
    if (state.step === 1 && state.files.length === 0) { showPhotoError(T.photoRequired); return false; }
    if (state.step === 2) return setInvalid(description, !description.value.trim());
    if (state.step === 3) {
      if (state.outside) { showOutside(true); return false; }
      let ok = setInvalid(districtSelect, !districtSelect.value);
      ok = setInvalid(address, !address.value.trim()) && ok;
      return ok;
    }
    if (state.step === 4 && !state.categoryId) { $("wCatErr").classList.remove("d-none"); return false; }
    return true;
  }

  function back() {
    if (state.step > 1) { state.step--; show(); } else window.history.back();
  }
  $("wBack").addEventListener("click", back);

  form.addEventListener("submit", (e) => {
    if (state.sending) { e.preventDefault(); return; }
    if (!validStep()) { e.preventDefault(); return; }
    // pressing "next" before the answer is there: wait for it, and stay when a similar report turns up
    if (state.step === 4 && state.duplicateSkip !== duplicateKey() && duplicateChecked !== duplicateKey()) {
      e.preventDefault();
      const next = $("wNext");
      next.disabled = true;
      renderDuplicate(true).then(() => {
        next.disabled = false;
        if (state.step === 4 && $("wDuplicate").classList.contains("d-none")) { state.step++; show(); }
      });
      return;
    }
    if (state.step < STEPS) { e.preventDefault(); state.step++; show(); return; }
    // last step: the form is posted as it is; the button cannot be pressed twice
    state.sending = true;
    const next = $("wNext");
    next.disabled = true;
    next.textContent = T.sending;
  });

  show();
})();
