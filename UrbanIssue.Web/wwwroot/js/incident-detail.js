/* UrbanIssue — incident details: the still mini map, comments, the rating and the full-screen photo viewer (PROJECT_PLAN 8.3). */
(function () {
  "use strict";

  // ---------- mini map (no interaction) ----------
  const mapElement = document.getElementById("dMap");
  let map = null;
  if (mapElement && window.L) {
    const lat = parseFloat(mapElement.dataset.lat);
    const lng = parseFloat(mapElement.dataset.lng);
    map = L.map(mapElement, {
      zoomControl: false, dragging: false, scrollWheelZoom: false, doubleClickZoom: false, boxZoom: false, keyboard: false, touchZoom: false, tap: false
    }).setView([lat, lng], 15);
    map.attributionControl.setPrefix(false);
    L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", { maxZoom: 19, attribution: "© OpenStreetMap" }).addTo(map);
    const icon = L.divIcon({
      className: "", iconSize: [40, 40], iconAnchor: [20, 46],
      html: '<div class="map-pin big" style="background:var(--ui-' + mapElement.dataset.tone + ')"><i class="bi ' + mapElement.dataset.icon + '"></i></div>'
    });
    L.marker([lat, lng], { icon, interactive: false, keyboard: false }).addTo(map);
  }

  // ---------- Before / After switch ----------
  const header = document.getElementById("baHeader");
  if (header) {
    header.querySelectorAll("[data-ba-show]").forEach((button) => button.addEventListener("click", () => {
      header.querySelectorAll("[data-ba-show]").forEach((other) => other.classList.toggle("on", other === button));
      header.querySelectorAll(".ba-panel").forEach((panel) => panel.classList.toggle("active", panel.dataset.group === button.dataset.baShow));
    }));
  }

  // a link such as #comments (after sending a comment) opens that section
  const section = document.querySelector("details" + (location.hash.length > 1 ? location.hash : "#none"));
  if (section) { section.open = true; section.scrollIntoView({ block: "start" }); }

  // ---------- comments ----------
  const commentForm = document.getElementById("cmForm");
  if (commentForm) {
    const body = document.getElementById("cmBody");
    commentForm.addEventListener("submit", (e) => {
      if (!body.value.trim()) { e.preventDefault(); body.focus(); return; } // an empty comment is not sent
      commentForm.querySelector("button[type=submit]").disabled = true; // no double send
    });
  }
  document.querySelectorAll("form[data-confirm]").forEach((form) => form.addEventListener("submit", (e) => {
    if (!window.confirm(form.dataset.confirm)) e.preventDefault();
  }));

  // ---------- rating of a solved incident ----------
  const feedbackForm = document.getElementById("fbForm");
  if (feedbackForm) {
    const stars = feedbackForm.querySelectorAll("[data-star]");
    const ratingField = document.getElementById("fbRating");
    const ratingError = document.getElementById("fbErr");
    stars.forEach((star) => star.addEventListener("click", () => {
      const value = Number(star.dataset.star);
      ratingField.value = value;
      stars.forEach((other) => other.classList.toggle("on", Number(other.dataset.star) <= value));
      ratingError.classList.add("d-none");
    }));
    feedbackForm.addEventListener("submit", (e) => {
      if (!ratingField.value) { e.preventDefault(); ratingError.classList.remove("d-none"); return; } // a rating is required
      feedbackForm.querySelector("button[type=submit]").disabled = true; // no double send
    });
  }

  // ---------- photo viewer ----------
  const modalElement = document.getElementById("viewerModal");
  const dataElement = document.getElementById("viewer-data");
  if (!modalElement || !dataElement || !window.bootstrap) return;

  const photos = JSON.parse(dataElement.textContent);
  const frame = modalElement.querySelector(".frame");
  const counter = modalElement.querySelector(".v-count");
  const label = modalElement.querySelector(".v-label");
  const previous = modalElement.querySelector(".prev");
  const next = modalElement.querySelector(".next");
  let index = 0;

  function draw() {
    const photo = photos[index];
    frame.replaceChildren();
    const image = document.createElement("img");
    image.src = photo.src;
    image.alt = photo.label;
    image.style.cssText = "width:100%;height:100%;object-fit:contain;background:#000";
    frame.appendChild(image);
    counter.textContent = (index + 1) + " / " + photos.length;
    label.textContent = photo.label;
    [previous, next].forEach((button) => { button.style.display = photos.length > 1 ? "" : "none"; });
  }

  const move = (step) => { index = (index + step + photos.length) % photos.length; draw(); };
  previous.addEventListener("click", () => move(-1));
  next.addEventListener("click", () => move(1));
  modalElement.addEventListener("keydown", (e) => { if (e.key === "ArrowRight") move(1); if (e.key === "ArrowLeft") move(-1); });

  // swipe
  const stage = modalElement.querySelector(".stage");
  let startX = null;
  stage.addEventListener("touchstart", (e) => { startX = e.touches[0].clientX; }, { passive: true });
  stage.addEventListener("touchend", (e) => {
    if (startX === null) return;
    const dx = e.changedTouches[0].clientX - startX;
    if (Math.abs(dx) > 40) move(dx < 0 ? 1 : -1);
    startX = null;
  });

  // several photos in one panel: arrows switch between them without opening the viewer
  document.querySelectorAll("[data-group]").forEach((panel) => {
    const first = Number(panel.dataset.viewerIndex);
    const size = photos.filter((p) => p.label === photos[first].label).length;
    const image = () => panel.querySelector(".ba-photo .ph-real");
    let at = 0;
    panel.querySelectorAll("[data-step]").forEach((button) => button.addEventListener("click", (e) => {
      e.stopPropagation();
      at = (at + Number(button.dataset.step) + size) % size;
      const target = image();
      if (target) target.src = photos[first + at].src;
      const counter = panel.querySelector(".ba-counter");
      if (counter) counter.lastChild.textContent = (at + 1) + " / " + size;
      panel.dataset.viewerIndex = String(first + at);
    }));
  });

  document.querySelectorAll("[data-viewer-index]").forEach((opener) => {
    const open = () => {
      index = Number(opener.dataset.viewerIndex);
      draw();
      bootstrap.Modal.getOrCreateInstance(modalElement).show();
    };
    opener.addEventListener("click", open);
    opener.addEventListener("keydown", (e) => { if (e.key === "Enter" || e.key === " ") { e.preventDefault(); open(); } });
  });
})();
