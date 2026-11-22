/* UrbanIssue — location picker of the report wizard (PROJECT_PLAN 6.9).
   Leaflet map with a draggable pin, "use my location" and reverse geocoding (Nominatim, from the browser).
   The road class is not decided here: the OSM road type goes to /Lookup/RoadClass, the only place of that mapping.
   Public API: window.UrbanIssueMap.create(options) → { setPosition, invalidate, locate }. */
(function () {
  "use strict";

  const NOMINATIM = "https://nominatim.openstreetmap.org/reverse";

  /** "Şehzadeler Belediyesi" / "Yunusemre İlçesi" / "yunusemre" → "yunusemre" */
  function normalize(text) {
    return String(text || "")
      .toLocaleLowerCase("tr")
      .replace(/\s+(belediyesi|ilçesi|merkez)$/u, "")
      .replace(/\s+/g, ""); // "Yunus Emre" (OSM) and "Yunusemre" (ours) are the same place
  }

  function pinIcon() {
    return L.divIcon({
      className: "", iconSize: [40, 40], iconAnchor: [20, 46], popupAnchor: [0, -34],
      html: '<div class="map-pin big" style="background:var(--ui-blue)"><i class="bi bi-geo-alt-fill"></i></div>'
    });
  }

  /**
   * options: el, lat, lng, zoom, bounds {minLat,maxLat,minLng,maxLng}, cities [{id,name,districts:[{id,name}]}],
   *          language ("tr"|"en"), roadClassUrl, onChange(position), onGeolocationDenied()
   * onChange receives { lat, lng, inBounds, address, districtId, cityKnown, roadClass } (address/district are null until the lookup answers)
   */
  function create(options) {
    const map = L.map(options.el, { minZoom: 8, maxZoom: 18, scrollWheelZoom: true }).setView([options.lat, options.lng], options.zoom || 14);
    map.attributionControl.setPrefix(false);
    L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", { maxZoom: 19, attribution: "© OpenStreetMap" }).addTo(map);

    const marker = L.marker([options.lat, options.lng], { draggable: true, icon: pinIcon(), autoPan: true, keyboard: true }).addTo(map);
    let lookup = 0; // only the newest answer counts
    let timer = null;

    const inBounds = (lat, lng) => {
      const b = options.bounds;
      return !b || (lat >= b.minLat && lat <= b.maxLat && lng >= b.minLng && lng <= b.maxLng);
    };

    function findDistrict(address) {
      // the district is named in different fields depending on the place
      const fields = ["city_district", "county", "district", "municipality", "town", "city", "village"];
      const wanted = fields.map((f) => normalize(address[f])).filter(Boolean);
      for (const city of options.cities) {
        for (const district of city.districts) {
          if (wanted.includes(normalize(district.name))) return { cityId: city.id, districtId: district.id, districtName: district.name, cityName: city.name };
        }
      }
      return null;
    }

    /** false when the answer names a province that is not one of ours; null when it names none (then only the map rectangle decides) */
    function isKnownCity(address) {
      const named = ["state", "province", "region"].map((f) => normalize(address[f])).filter(Boolean);
      if (named.length === 0) return null;
      return options.cities.some((c) => named.includes(normalize(c.name)));
    }

    function shortAddress(data, district) {
      const a = data.address || {};
      const street = [a.road || a.pedestrian || a.footway, a.house_number ? "No: " + a.house_number : null].filter(Boolean).join(" ");
      const area = a.neighbourhood || a.quarter || a.suburb;
      const place = district ? district.districtName + " / " + district.cityName : [a.city_district || a.county || a.town, a.province || a.state].filter(Boolean).join(" / ");
      const text = [street, area, place].filter(Boolean).join(", ") || data.display_name || "";
      return text.slice(0, 300);
    }

    async function roadClassOf(data) {
      if (!data || data.category !== "highway") return null;
      const query = new URLSearchParams({ highway: data.type || "" });
      const reference = data.extratags && data.extratags.ref;
      if (reference) query.set("ref", reference);
      try {
        const response = await fetch(options.roadClassUrl + "?" + query.toString(), { credentials: "same-origin" });
        if (!response.ok) return null;
        return (await response.json()).roadClass || null;
      } catch { return null; }
    }

    async function resolve(lat, lng) {
      const id = ++lookup;
      const base = { lat, lng, inBounds: inBounds(lat, lng), address: null, districtId: null, cityKnown: null, roadClass: null, lookupFailed: false };
      options.onChange(base); // the pin moved: tell at once, the address follows
      if (!base.inBounds) return;

      let data = null;
      try {
        const url = NOMINATIM + "?" + new URLSearchParams({
          format: "jsonv2", lat: lat, lon: lng, zoom: 17, addressdetails: 1, extratags: 1, "accept-language": options.language || "tr"
        }).toString();
        const response = await fetch(url, { headers: { Accept: "application/json" } });
        if (response.ok) data = await response.json();
      } catch { data = null; }
      if (id !== lookup) return;

      if (!data || data.error) { options.onChange({ ...base, lookupFailed: true }); return; }
      const district = findDistrict(data.address || {});
      const roadClass = await roadClassOf(data);
      if (id !== lookup) return;
      options.onChange({
        ...base,
        address: shortAddress(data, district),
        districtId: district ? district.districtId : null,
        cityId: district ? district.cityId : null,
        cityKnown: isKnownCity(data.address || {}),
        roadClass
      });
    }

    function schedule(lat, lng) {
      clearTimeout(timer);
      timer = setTimeout(() => resolve(lat, lng), 350);
    }

    function setPosition(lat, lng, pan) {
      marker.setLatLng([lat, lng]);
      if (pan) map.setView([lat, lng], Math.max(map.getZoom(), 15));
      schedule(lat, lng);
    }

    marker.on("dragend", () => { const p = marker.getLatLng(); schedule(p.lat, p.lng); });
    map.on("click", (e) => { marker.setLatLng(e.latlng); schedule(e.latlng.lat, e.latlng.lng); });

    function locate() {
      if (!navigator.geolocation) { options.onGeolocationDenied(); return; }
      navigator.geolocation.getCurrentPosition(
        (p) => setPosition(p.coords.latitude, p.coords.longitude, true),
        () => options.onGeolocationDenied(),
        { timeout: 8000, enableHighAccuracy: true });
    }

    return {
      setPosition,
      locate,
      lookupNow: (lat, lng) => resolve(lat, lng),
      invalidate: () => map.invalidateSize()
    };
  }

  window.UrbanIssueMap = { create };
})();
