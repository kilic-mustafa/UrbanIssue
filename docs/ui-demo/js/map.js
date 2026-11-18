/* UrbanIssue demo — map helpers (Leaflet 1.9.4).
   OpenStreetMap tiles are used when they load; otherwise (offline / restricted environment)
   a stylized demo map of central Manisa is drawn. */
(function () {
  const UI = window.UI;
  const CFG = UI.MAP = { lat: 38.614, lng: 27.429, zoom: 13 }; // appsettings.json → Map:DefaultLat/Lng/Zoom
  const B = { n: 38.672, s: 38.556, w: 27.330, e: 27.530 }; // bounds of the stylized layer
  const W = 1420, H = 1000;
  const px = (lat, lng) => [((lng - B.w) / (B.e - B.w)) * W, ((B.n - lat) / (B.n - B.s)) * H];
  let svgCache = null;

  function rnd(s) { const x = Math.sin(s * 9301 + 49297) * 233280; return x - Math.floor(x); }

  function buildCity() {
    if (svgCache) return svgCache;
    const [cx, cy] = px(38.616, 27.425);
    let s = `<rect width="${W}" height="${H}" fill="#EEF0EA"/>`;
    // Mount Spil (south)
    s += `<path d="M0 ${H} L0 760 Q 200 700 380 735 Q 560 690 720 728 Q 900 680 1080 740 Q 1260 700 ${W} 750 L ${W} ${H} Z" fill="#DCE6D6"/>`;
    for (let i = 0; i < 5; i++) s += `<path d="M0 ${800 + i * 40} Q 300 ${770 + i * 38} 700 ${800 + i * 40} T ${W} ${805 + i * 40}" stroke="#cbd8c4" stroke-width="2" fill="none"/>`;
    s += `<text x="${W * 0.62}" y="900" font-size="22" font-weight="700" fill="#9db394" letter-spacing="6" font-family="Plus Jakarta Sans, sans-serif">SPİL DAĞI</text>`;
    // Gediz branch / creek
    s += `<path d="M0 120 Q 300 170 520 110 T 980 140 T ${W} 90" stroke="#C9DDF5" stroke-width="16" fill="none" stroke-linecap="round"/>`;
    // Blocks
    const bw = 46, gap = 9;
    for (let y = 230; y < 700; y += bw + gap) {
      for (let x = 70; x < W - 70; x += bw + gap) {
        const dx = (x - cx) / 600, dy = (y - cy) / 240;
        const r = dx * dx + dy * dy + rnd(x * 0.13 + y) * 0.35;
        if (r > 1.05) continue;
        const k = rnd(x + y * 3.1);
        const fill = k > 0.93 ? "#CFE8D5" : k > 0.86 ? "#E9E5DA" : "#E1DED5";
        const w = bw - (k > 0.5 ? 0 : 10), h = bw - (k > 0.7 ? 12 : 0);
        s += `<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="5" fill="${fill}"/>`;
      }
    }
    // Large parks
    s += `<rect x="${cx + 120}" y="${cy - 60}" width="120" height="70" rx="14" fill="#CFE8D5"/><rect x="${cx - 360}" y="${cy + 20}" width="95" height="80" rx="14" fill="#CFE8D5"/>`;
    // Roads: yellow = state road, thick white = main street (road-type detection uses the same list)
    const road = (d, w, c) => `<path d="${d}" stroke="#D3CFC2" stroke-width="${w + 4}" fill="none" stroke-linecap="round"/><path d="${d}" stroke="${c}" stroke-width="${w}" fill="none" stroke-linecap="round"/>`;
    roadDefs().forEach(r => { s += road(r.d, r.w, r.cls === "state" ? "#FFE8A3" : "#FFFFFF"); });
    // Railway
    s += `<path d="M0 ${cy + 190} Q ${cx} ${cy + 140} ${W} ${cy + 175}" stroke="#a3a9b8" stroke-width="3" fill="none" stroke-dasharray="14 8"/>`;
    svgCache = s;
    return s;
  }

  function roadDefs() {
    const [cx, cy] = px(38.616, 27.425);
    return [
      { cls: "main", w: 12, name: "Mustafa Kemal Paşa Cd.", d: `M0 ${cy + 15} Q ${cx - 300} ${cy - 10} ${cx} ${cy + 5} T ${W} ${cy - 40}` },
      { cls: "main", w: 9, name: "Atatürk Blv.", d: `M${cx - 40} 0 Q ${cx - 10} ${cy - 150} ${cx + 10} ${cy} T ${cx + 60} 740` },
      { cls: "main", w: 8, name: "Fatih Cd.", d: `M${cx - 500} 200 Q ${cx - 200} ${cy - 120} ${cx + 200} ${cy - 80} T ${W} 260` },
      { cls: "state", w: 14, name: "Devlet Yolu (Turgutlu yönü)", d: `M${cx + 80} ${cy + 20} Q ${cx + 400} ${cy + 120} ${W} ${cy + 260}` },
      { cls: "state", w: 14, name: "Devlet Yolu (Akhisar yönü)", d: `M${cx - 120} ${cy - 20} Q ${cx - 50} 200 ${cx + 260} 0` },
      { cls: "main", w: 8, name: "İzmir Cd.", d: `M0 ${cy + 120} Q ${cx - 300} ${cy + 140} ${cx - 120} ${cy + 60}` }
    ];
  }
  // Sample road paths into points (once)
  let roadSamples = null;
  function sampleRoads() {
    if (roadSamples) return roadSamples;
    const ns = "http://www.w3.org/2000/svg";
    const svg = document.createElementNS(ns, "svg");
    svg.setAttribute("style", "position:absolute;width:0;height:0;overflow:hidden");
    document.body.appendChild(svg);
    roadSamples = roadDefs().map(r => {
      const p = document.createElementNS(ns, "path"); p.setAttribute("d", r.d); svg.appendChild(p);
      const len = p.getTotalLength(), pts = [];
      for (let l = 0; l <= len; l += 4) { const q = p.getPointAtLength(l); pts.push([q.x, q.y]); }
      return Object.assign({ pts }, r);
    });
    svg.remove();
    return roadSamples;
  }
  /* Fake road-type detection (in the real app: the OSM road class + ref returned by Nominatim).
     Near a drawn state road / main street → that type, otherwise a local street. */
  UI.roadAt = (lat, lng) => {
    if (lat < B.s || lat > B.n || lng < B.w || lng > B.e) return { cls: "local", name: null };
    const [x, y] = px(lat, lng);
    let best = null, bd = 1e9;
    sampleRoads().forEach(r => r.pts.forEach(([a, b]) => { const d = (a - x) ** 2 + (b - y) ** 2; if (d < bd) { bd = d; best = r; } }));
    const dist = Math.sqrt(bd);
    if (best && dist <= (best.w + 4) / 2 + 5) return { cls: best.cls, name: best.name };
    return { cls: "local", name: null };
  };

  function addStylized(map) {
    const svg = document.createElementNS("http://www.w3.org/2000/svg", "svg");
    svg.setAttribute("viewBox", `0 0 ${W} ${H}`);
    svg.innerHTML = buildCity();
    L.svgOverlay(svg, [[B.s, B.w], [B.n, B.e]], { interactive: false }).addTo(map);
    // District labels
    UI.S.db.districts.forEach(d => {
      const inCity = d.name === "Şehzadeler" || d.name === "Yunusemre";
      L.tooltip({ permanent: true, direction: "center", className: "district-label", interactive: false })
        .setLatLng(inCity ? [d.lat + 0.012, d.lng + (d.name === "Yunusemre" ? -0.01 : 0.012)] : [d.lat, d.lng])
        .setContent(d.name).addTo(map);
    });
  }

  UI.makeMap = (el, opts = {}) => {
    const map = L.map(el, {
      zoomControl: !opts.static, dragging: !opts.static, scrollWheelZoom: !!opts.scroll, doubleClickZoom: !opts.static,
      touchZoom: !opts.static, boxZoom: !opts.static, keyboard: !opts.static, attributionControl: true, minZoom: 8, maxZoom: 18
    }).setView([opts.lat || CFG.lat, opts.lng || CFG.lng], opts.zoom || CFG.zoom);
    map.attributionControl.setPrefix(false);
    let fallback = false, removed = false;
    const useFallback = () => { if (fallback || removed) return; fallback = true; map.eachLayer(l => { if (l instanceof L.TileLayer) map.removeLayer(l); }); addStylized(map); };
    // Opened via file://, OSM tiles may be refused (no Referer) → stylized map
    if (UI.tilesBlocked || !/^https?:/.test(location.protocol)) useFallback();
    else {
      const tiles = L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", { maxZoom: 19, attribution: "© OpenStreetMap" });
      let loaded = false;
      tiles.on("tileload", () => { loaded = true; });
      tiles.on("tileerror", () => { if (!loaded) { UI.tilesBlocked = true; useFallback(); } });
      tiles.addTo(map);
      setTimeout(() => { if (!loaded && !removed) { UI.tilesBlocked = true; useFallback(); } }, 2500);
    }
    UI.lastMap = map; // for tests and debugging
    UI.onCleanup(() => { removed = true; try { map.stop(); map.off(); map.remove(); } catch (e) { /* ignore */ } });
    setTimeout(() => { if (!removed) map.invalidateSize(); }, 60);
    return map;
  };

  UI.pinIcon = (tone, icon, big) => L.divIcon({
    className: "", iconSize: big ? [40, 40] : [30, 30], iconAnchor: big ? [20, 46] : [15, 36], popupAnchor: [0, -34],
    html: `<div class="map-pin ${big ? "big" : ""}" style="background:var(--ui-${tone})"><i class="bi ${icon}"></i></div>`
  });

  UI.addIncidentMarkers = (map, list, hrefFor) => {
    const group = L.featureGroup();
    list.forEach(inc => {
      const c = UI.cat(inc.categoryId);
      const m = L.marker([inc.lat, inc.lng], { icon: UI.pinIcon(UI.STATUS_TONE[inc.status], c.icon), title: UI.catName(c) + " " + UI.track(inc.id) });
      const el = document.createElement("div");
      el.innerHTML = `<div class="d-flex gap-2 align-items-center mb-2">${UI.catChip(c)}<div><div class="fw-bold" style="font-size:13px">${UI.esc(UI.catName(c))}</div><div class="track-no" style="font-size:11px">${UI.track(inc.id)}</div></div></div>
        <div class="mb-2" style="font-size:12.5px;line-height:1.4">${UI.esc(inc.description.slice(0, 90))}${inc.description.length > 90 ? "…" : ""}</div>
        <div class="d-flex justify-content-between align-items-center">${UI.statusBadge(inc.status)}<a href="#${hrefFor(inc)}" class="fw-bold" style="font-size:12.5px">${UI.t("Common_Details")} →</a></div>`;
      m.bindPopup(el);
      group.addLayer(m);
    });
    group.addTo(map);
    if (list.length > 1) map.fitBounds(group.getBounds().pad(0.15), { maxZoom: 14 });
    else if (list.length === 1) map.setView([list[0].lat, list[0].lng], 15);
    return group;
  };

  // Fake reverse geocoding (Nominatim in the real app). Location → district + address
  const PROV = { s: 38.15, n: 39.40, w: 27.15, e: 29.10 };
  UI.inPilot = (lat, lng) => lat >= PROV.s && lat <= PROV.n && lng >= PROV.w && lng <= PROV.e;
  UI.resolveDistrict = (lat, lng) => {
    if (!UI.inPilot(lat, lng)) return null;
    if (lat > 38.55 && lat < 38.70 && lng > 27.30 && lng < 27.56) return UI.S.db.districts.find(d => d.name === (lng < 27.418 ? "Yunusemre" : "Şehzadeler"));
    let best = null, bd = 1e9;
    UI.S.db.districts.forEach(d => { const dd = (d.lat - lat) ** 2 + (d.lng - lng) ** 2; if (dd < bd) { bd = dd; best = d; } });
    return bd < 0.25 ? best : null;
  };
  const NB = {
    "Şehzadeler": ["Kuşlubahçe", "Tevfikiye", "Alay", "Nişancıpaşa", "Utku", "Karaağaçlı", "Ağaçlı", "Dilşikar"],
    "Yunusemre": ["Laleli", "Muradiye", "Güzelyurt", "Akmescit", "Keçiliköy", "Uncubozköy", "Yeni Mahalle"]
  };
  const ST = ["1203 Sk.", "2810 Sk.", "5615 Sk.", "3104 Sk.", "4201 Sk.", "6410 Sk.", "Lale Sk.", "Gül Sk.", "Menekşe Sk."];
  UI.fakeAddress = (lat, lng, d, road) => {
    const k = Math.abs(Math.round(lat * 1e4) + Math.round(lng * 1e4));
    const nbs = NB[d.name] || ["Merkez", "Cumhuriyet", "Atatürk", "Yeni"];
    const street = road && road.name ? road.name : ST[k % ST.length];
    return `${street} No: ${(k % 140) + 1}, ${nbs[k % nbs.length]} Mah., ${d.name} / Manisa`;
  };
})();
