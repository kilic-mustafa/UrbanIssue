/* UrbanIssue — incident details: the still mini map and the full-screen photo viewer (PROJECT_PLAN 8.3). */
(function () {
  "use strict";

  // ---------- mini map (no interaction) ----------
  const mapElement = document.getElementById("dMap");
  if (mapElement && window.L) {
    const lat = parseFloat(mapElement.dataset.lat);
    const lng = parseFloat(mapElement.dataset.lng);
    const map = L.map(mapElement, {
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
