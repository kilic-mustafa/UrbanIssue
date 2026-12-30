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
    function render(rows) {
        const fresh = rows.filter(row => !row.mine && !previous?.includes(row.id));
        if (fresh.length) {
            const closest = fresh[0];
            window.UrbanIssue.toast(cfg.alert + " · " + closest.title + " · " + closest.meters + " m", "info");
        }
        previous = rows.map(r => r.id);
        save(previous);
        show(rows.length ? cfg.found.replace("{n}", rows.length) : cfg.empty);
        if (!list) return;
        list.replaceChildren();
        for (const row of rows) list.append(card(row));
    }
    function element(tag, className, ...children) {
        const node = document.createElement(tag);
        if (className) node.className = className;
        node.append(...children);
        return node;
    }
    function icon(name) {
        const node = element("i", "bi " + name);
        node.setAttribute("aria-hidden", "true");
        return node;
    }
    // the same card as the feed (_IssueCard), with the distance on the photo
    function card(row) {
        const photo = element("div", "ph", element("span", "ph-icon tone-" + row.tone, icon(row.icon)));
        if (row.cover) {
            photo.className = "ph has-real";
            const image = element("img", "ph-real");
            image.src = row.cover;
            image.alt = "";
            photo.append(image);
        }
        const cover = element("div", "cover", photo,
            element("span", "badge-pill st-" + row.status, icon(row.statusIcon), row.statusLabel),
            element("strong", "near-distance", row.meters + " m"));
        const votes = element("span", row.mine ? "sup-count" : "vote" + (row.supported ? " on" : ""),
            icon(row.supported ? "bi-arrow-up-circle-fill" : "bi-arrow-up-circle"), element("span", "n", String(row.supports)));
        if (!row.mine) {
            // explore.js handles the support click of every [data-vote]
            votes.setAttribute("data-vote", row.id);
            votes.setAttribute("role", "button");
            votes.setAttribute("tabindex", "0");
            votes.setAttribute("aria-pressed", String(row.supported));
        }
        const body = element("div", "body",
            element("span", "cat-line", element("span", "cat-chip tone-" + row.tone, icon(row.icon)), element("span", "", row.title)),
            element("div", "desc", row.description),
            element("div", "small text-muted", icon("bi-geo-alt me-1"), row.district + ", " + row.city + (row.mine ? " · " + cfg.mine : "")),
            element("div", "meta", element("span", "", icon("bi-clock me-1"), row.time), votes));
        const link = element("a", "ui-card ui-card-hover issue-card", cover, body);
        link.href = (row.mine ? "/Incidents/Details/" : "/Explore/Details/") + row.id;
        return element("div", "col-sm-6 col-lg-4 col-xl-3", link);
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
                if (!Number.isFinite(coords.accuracy) || coords.accuracy > 500) {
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
                if (run === generation) render(rows);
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
        if (active) return stop("");
        active = true;
        check();
    });
    document.addEventListener("visibilitychange", () => {
        if (document.hidden) { generation++; clearTimeout(timer); request?.abort(); }
        else if (active) check();
    });
    if (active) check();
})();
