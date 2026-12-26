(() => {
    "use strict";
    const cfg = document.getElementById("nearScript").dataset;
    const button = document.getElementById("nearToggle");
    const status = document.getElementById("nearStatus");
    const list = document.getElementById("nearList");
    const key = "urban.near." + cfg.owner;
    const read = () => { try { return JSON.parse(sessionStorage.getItem(key)); } catch { return null; } };
    const save = value => {
        try {
            if (value == null) sessionStorage.removeItem(key);
            else sessionStorage.setItem(key, JSON.stringify(value));
        } catch { /* This page still works without session storage. */ }
    };
    let previous = read();
    let active = Array.isArray(previous);
    let generation = 0;
    let timer;
    let request;
    function show(text) {
        if (status) status.textContent = text;
        if (button) {
            button.textContent = active ? cfg.disable : cfg.enable;
            button.setAttribute("aria-pressed", String(active));
        }
    }
    function stop(message) {
        generation++;
        clearTimeout(timer);
        request?.abort();
        active = false;
        previous = null;
        save(null);
        list?.replaceChildren();
        show(message);
    }
    function render(rows, accuracy) {
        const fresh = rows.filter(row => !previous?.includes(row.id));
        if (fresh.length) {
            const closest = fresh[0];
            window.UrbanIssue.toast(cfg.alert + " · " + closest.title + " · " + closest.meters + " m", "info");
        }
        previous = rows.map(r => r.id);
        save(previous);
        show((rows.length ? cfg.found + " " + rows.length : cfg.empty) + " · " + cfg.accuracy + " ±" + Math.ceil(accuracy) + " m");
        if (!list) return;
        list.replaceChildren();
        for (const row of rows) {
            const a = document.createElement("a");
            a.href = "/Explore/Details/" + row.id;
            a.className = "near-row";
            const title = document.createElement("span");
            title.textContent = row.title + " · " + row.district + " #" + row.id;
            const distance = document.createElement("strong");
            distance.textContent = row.meters + " m";
            a.append(title, distance);
            list.append(a);
        }
    }
    function check() {
        clearTimeout(timer);
        if (!active || document.hidden) return;
        if (!window.isSecureContext || !navigator.geolocation) return stop(cfg.secure);
        const run = ++generation;
        show(cfg.wait);
        navigator.geolocation.getCurrentPosition(async ({ coords }) => {
            if (run !== generation) return;
            try {
                if (!Number.isFinite(coords.accuracy) || coords.accuracy > 100) {
                    list?.replaceChildren();
                    show(cfg.weak);
                    return;
                }
                request = new AbortController();
                const response = await fetch(cfg.url, {
                    method: "POST", signal: request.signal, cache: "no-store",
                    headers: { "Content-Type": "application/json", RequestVerificationToken: window.UrbanIssue.csrfToken() },
                    body: JSON.stringify({ latitude: coords.latitude, longitude: coords.longitude, accuracy: coords.accuracy })
                });
                if (!response.ok || response.redirected) throw new Error();
                const rows = await response.json();
                if (run === generation) render(rows, coords.accuracy);
            } catch {
                if (run === generation) { list?.replaceChildren(); show(cfg.error); }
            } finally {
                if (run === generation) timer = setTimeout(check, 60000);
            }
        }, error => {
            if (run !== generation) return;
            if (error.code === 1) return stop(cfg.denied);
            list?.replaceChildren();
            show(cfg.weak);
            timer = setTimeout(check, 60000);
        }, { enableHighAccuracy: true, timeout: 15000, maximumAge: 20000 });
    }
    button?.addEventListener("click", () => {
        if (active) return stop(cfg.off);
        active = true;
        check();
    });
    document.addEventListener("visibilitychange", () => {
        if (document.hidden) { generation++; clearTimeout(timer); request?.abort(); }
        else if (active) check();
    });
    if (active) check();
})();
