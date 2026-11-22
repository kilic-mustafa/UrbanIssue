/* UrbanIssue — Explore map (PROJECT_PLAN 6.5): the filtered public incidents as pins; a pin opens a small card with a link to the public page.
   The pins come from the JSON of #map-pins (already localized); texts are written with textContent (never as HTML). */
(function () {
  "use strict";

  const mapElement = document.getElementById("exMap");
  const pinsElement = document.getElementById("map-pins");
  if (!mapElement || !pinsElement || !window.L) return;

  const pins = JSON.parse(pinsElement.textContent);
  const map = L.map(mapElement, { minZoom: 8, maxZoom: 18, scrollWheelZoom: true })
    .setView([parseFloat(mapElement.dataset.lat), parseFloat(mapElement.dataset.lng)], parseInt(mapElement.dataset.zoom, 10) || 12);
  map.attributionControl.setPrefix(false);
  L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", { maxZoom: 19, attribution: "© OpenStreetMap" }).addTo(map);

  function element(tag, className, text) {
    const el = document.createElement(tag);
    if (className) el.className = className;
    if (text !== undefined) el.textContent = text;
    return el;
  }

  function popup(pin) {
    const root = element("div");
    const head = element("div", "d-flex gap-2 align-items-center mb-2");
    const chip = element("span", "icon-circle tone-" + pin.tone);
    chip.appendChild(element("i", "bi " + pin.icon));
    const titles = element("div");
    titles.appendChild(element("div", "fw-bold", pin.category));
    titles.appendChild(element("div", "track-no", "#" + pin.id));
    head.append(chip, titles);
    const text = element("div", "mb-2", pin.description);
    text.style.cssText = "font-size:12.5px;line-height:1.4";
    const foot = element("div", "d-flex justify-content-between align-items-center");
    foot.appendChild(element("span", "badge-pill tone-" + pin.tone, pin.status));
    const link = element("a", "fw-bold", mapElement.dataset.details + " →");
    link.href = pin.url;
    link.style.fontSize = "12.5px";
    foot.appendChild(link);
    root.append(head, text, foot);
    return root;
  }

  const group = L.featureGroup();
  pins.forEach((pin) => {
    const icon = L.divIcon({
      className: "", iconSize: [30, 30], iconAnchor: [15, 36], popupAnchor: [0, -34],
      html: '<div class="map-pin" style="background:var(--ui-' + pin.tone + ')"><i class="bi ' + pin.icon + '"></i></div>'
    });
    const marker = L.marker([pin.lat, pin.lng], { icon, title: pin.category + " #" + pin.id, keyboard: true });
    marker.bindPopup(popup(pin));
    group.addLayer(marker);
  });
  group.addTo(map);
  // show all pins; with none the map stays on the city
  if (pins.length > 0) map.fitBounds(group.getBounds().pad(0.15), { maxZoom: 15 });
})();
