/* UrbanIssue demo — core: state, business rules, helpers, router, layouts */
(function () {
  const UI = window.UI = {};
  const clone = o => JSON.parse(JSON.stringify(o));

  // ---------------- State ----------------
  const S = UI.S = {
    lang: "tr",
    user: null,
    db: clone(window.UI_SEED),
    cleanup: [],
    view: {}
  };
  try { const l = localStorage.getItem("ui-lang"); if (l === "en" || l === "tr") S.lang = l; } catch (e) { /* no storage */ }

  // ---------------- Localization ----------------
  const t = UI.t = (key, vars) => {
    let s = (window.I18N[S.lang] && window.I18N[S.lang][key]);
    if (s === undefined) s = window.I18N.tr[key];
    if (s === undefined) s = key;
    if (vars) Object.keys(vars).forEach(k => { s = s.split("{" + k + "}").join(vars[k]); });
    return s;
  };
  const esc = UI.esc = s => String(s ?? "").replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
  const locale = () => S.lang === "en" ? "en-GB" : "tr-TR";
  UI.fmtDate = (iso, time) => {
    const d = new Date(iso);
    const o = { day: "numeric", month: "short", year: "numeric" };
    if (time) { o.hour = "2-digit"; o.minute = "2-digit"; }
    return d.toLocaleString(locale(), Object.assign(o, { timeZone: "Europe/Istanbul" }));
  };
  UI.relTime = iso => {
    const diff = (Date.now() - new Date(iso).getTime()) / 1000;
    const rtf = new Intl.RelativeTimeFormat(S.lang, { numeric: "auto" });
    if (diff < 60) return t("Time_JustNow");
    if (diff < 3600) return rtf.format(-Math.round(diff / 60), "minute");
    if (diff < 86400) return rtf.format(-Math.round(diff / 3600), "hour");
    if (diff < 86400 * 30) return rtf.format(-Math.round(diff / 86400), "day");
    return UI.fmtDate(iso);
  };
  UI.num = n => Number(n).toLocaleString(locale());

  // ---------------- Lookup helpers ----------------
  const STATUS = UI.STATUS = ["New", "UnderReview", "InProgress", "Solved", "Rejected"];
  const STATUS_ICON = UI.STATUS_ICON = { New: "bi-stars", UnderReview: "bi-eye", InProgress: "bi-hourglass-split", Solved: "bi-check2-circle", Rejected: "bi-x-circle" };
  const STATUS_TONE = UI.STATUS_TONE = { New: "blue", UnderReview: "violet", InProgress: "sun", Solved: "mint", Rejected: "coral" };
  UI.STATUS_HEX = { New: "#2F6BFF", UnderReview: "#7C5CFF", InProgress: "#FFC531", Solved: "#12B886", Rejected: "#FF5C4D" };
  UI.isOpen = s => s === "New" || s === "UnderReview" || s === "InProgress";
  UI.statusBadge = s => `<span class="badge-pill st-${s}"><i class="bi ${STATUS_ICON[s]}" aria-hidden="true"></i>${t("Status_" + s)}</span>`;
  UI.cat = id => S.db.categories.find(c => c.id === id);
  UI.catName = c => c ? (S.lang === "en" ? c.en : c.tr) : "";
  UI.catChip = (c, cls = "") => `<span class="cat-chip tone-${c.tone} ${cls}"><i class="bi ${c.icon}" aria-hidden="true"></i></span>`;
  UI.catLine = c => `<span class="cat-line">${UI.catChip(c)}<span>${esc(UI.catName(c))}</span></span>`;
  UI.inst = id => S.db.institutions.find(i => i.id === id);
  // Institution logo: the logo file if present, otherwise (or if it fails to load) an initials badge
  UI.instLogo = (i, size = 44) => {
    if (!i) return "";
    const mono = esc(i.short || UI.initials(i.name));
    const fs = Math.max(10, Math.round(size * 0.27));
    return `<span class="inst-logo tone-${i.tone || "blue"}" style="width:${size}px;height:${size}px;font-size:${fs}px" aria-hidden="true"><span class="mono">${mono}</span>${i.logo ? `<img src="${esc(i.logo)}" alt="" onload="this.parentNode.classList.add('has-logo')" onerror="this.remove()">` : ""}</span>`;
  };
  UI.instName = id => { const i = UI.inst(id); return i ? i.name : t("Common_Unassigned"); };
  UI.user = id => S.db.users.find(u => u.id === id);
  UI.district = id => S.db.districts.find(d => d.id === id);
  UI.inc = id => S.db.incidents.find(i => i.id === Number(id));
  UI.track = id => "#" + id;
  UI.shortName = name => { const p = String(name || "").trim().split(/\s+/); return p.length > 1 ? `${p[0]} ${p[p.length - 1][0]}.` : p[0]; };
  UI.initials = name => String(name || "?").split(/\s+/).map(x => x[0]).slice(0, 2).join("").toUpperCase();
  const AV_TONES = ["blue", "mint", "violet", "sun", "coral"];
  UI.avatar = (name, cls = "", size) => { const h = [...String(name)].reduce((a, c) => a + c.charCodeAt(0), 0); const st = size ? ` style="width:${size}px;height:${size}px;font-size:${Math.round(size * 0.3)}px"` : ""; return `<span class="avatar tone-${AV_TONES[h % 5]} ${cls}"${st} aria-hidden="true">${esc(UI.initials(name))}</span>`; };
  UI.supportCount = inc => inc.supportBase + inc.supporters.length;

  // ---------------- Photos (demo images) ----------------
  let seed = 1;
  const rnd = s => { const x = Math.sin(s) * 10000; return x - Math.floor(x); };
  const TONE_HEX = { blue: ["#E5EDFF", "#bcd0ff", "#2F6BFF"], coral: ["#FFE8E5", "#ffc4bd", "#FF5C4D"], sun: ["#FFF4D1", "#ffe08a", "#FFC531"], mint: ["#DDF7EE", "#a8e9d2", "#12B886"], violet: ["#ECE7FF", "#cfc2ff", "#7C5CFF"] };
  function sceneSVG(tone, v, after) {
    const [soft, mid, vivid] = TONE_HEX[tone];
    let b = "";
    const base = 120 + v * 7;
    for (let i = 0; i < 9; i++) {
      const w = 26 + rnd(v * 31 + i) * 28, h = 40 + rnd(v * 17 + i * 3) * 70, x = i * 36 - 10 + rnd(i + v) * 8;
      b += `<rect x="${x.toFixed(0)}" y="${(base - h).toFixed(0)}" width="${w.toFixed(0)}" height="${h.toFixed(0)}" rx="4" fill="${mid}" opacity="${(0.45 + rnd(i * 7 + v) * 0.4).toFixed(2)}"/>`;
    }
    const sun = after ? `<circle cx="${250 - v * 20}" cy="38" r="16" fill="#FFC531" opacity=".85"/>` : "";
    return `<svg class="scene" viewBox="0 0 300 200" preserveAspectRatio="xMidYMid slice" aria-hidden="true"><defs><linearGradient id="g${tone}${v}${after ? 1 : 0}" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="${soft}"/><stop offset="1" stop-color="#ffffff"/></linearGradient></defs><rect width="300" height="200" fill="url(#g${tone}${v}${after ? 1 : 0})"/>${sun}${b}<rect y="${base}" width="300" height="${200 - base}" fill="${mid}" opacity=".55"/><path d="M0 ${base + 30} Q150 ${base + 10} 300 ${base + 34}" stroke="#fff" stroke-width="6" fill="none" opacity=".7" stroke-dasharray="18 12"/><circle cx="${60 + v * 70}" cy="${base + 42}" r="${10 + v * 3}" fill="${vivid}" opacity=".18"/></svg>`;
  }
  /* Real photo slots: img/photos/incident-<id>.jpg and incident-<id>-after.jpg per sample incident;
     fallback img/photos/<category>-1..3.jpg (before) and <category>-after.jpg (after).
     .jpg is tried first, then .png; if no file exists the illustration stays visible. */
  const PHOTO_SLUG = { 1: "trash", 2: "graffiti", 3: "road", 4: "sidewalk", 5: "water", 6: "lighting", 7: "park", 8: "traffic", 9: "vehicle", 10: "noise", 11: "other" };
  UI.photoErr = img => { if (!img.dataset.t) { img.dataset.t = "1"; img.src = img.src.replace(/\.jpg$/i, ".png"); return; } if (img.dataset.fb) { const f = img.dataset.fb; img.removeAttribute("data-fb"); img.removeAttribute("data-t"); img.src = f; return; } img.remove(); };
  UI.photo = (p, opts = {}) => {
    if (p.src) return `<div class="ph"><img src="${p.src}" alt="${esc(opts.alt || "")}">${opts.tag ? `<span class="ph-tag">${esc(opts.tag)}</span>` : ""}</div>`;
    const c = UI.cat(p.ph) || UI.cat(11);
    const after = p.type === "After";
    const tone = after ? "mint" : c.tone;
    const icon = after ? "bi-check-lg" : c.icon;
    const catFile = `img/photos/${PHOTO_SLUG[c.id] || "other"}-${after ? "after" : ((p.v || 0) % 3) + 1}.jpg`;
    const file = p.inc ? `img/photos/incident-${p.inc}${after ? "-after" : ""}.jpg` : catFile;
    return `<div class="ph" role="img" aria-label="${esc(opts.alt || UI.catName(c))}">${sceneSVG(tone, p.v || 0, after)}<span class="ph-icon tone-${tone}"><i class="bi ${icon}"></i></span><img class="ph-real" src="${file}"${p.inc ? ` data-fb="${catFile}"` : ""} alt="" onload="this.parentNode.classList.add('has-real')" onerror="UI.photoErr(this)">${opts.tag ? `<span class="ph-tag">${esc(opts.tag)}</span>` : ""}</div>`;
  };
  UI.cover = inc => UI.photo(inc.photos.find(p => p.type === "Before") || inc.photos[0], { alt: UI.catName(UI.cat(inc.categoryId)) });

  // ---------------- Toast ----------------
  UI.toast = (msg, kind = "ok") => {
    const icons = { ok: "bi-check-circle-fill", warn: "bi-exclamation-triangle-fill", err: "bi-x-octagon-fill", info: "bi-info-circle-fill" };
    const el = document.createElement("div");
    el.className = "ui-toast " + kind;
    el.setAttribute("role", "status");
    el.innerHTML = `<i class="bi ${icons[kind]}"></i><span></span>`;
    el.querySelector("span").textContent = msg;
    document.getElementById("toasts").appendChild(el);
    setTimeout(() => { el.style.transition = "opacity .3s"; el.style.opacity = "0"; setTimeout(() => el.remove(), 300); }, 3400);
  };

  // ---------------- Modal ----------------
  let modalInst = null;
  UI.modal = (title, body, footer, size) => {
    const m = document.getElementById("uiModal");
    m.querySelector(".modal-dialog").className = "modal-dialog modal-dialog-centered modal-dialog-scrollable" + (size ? " modal-" + size : "");
    m.querySelector(".modal-title").innerHTML = title;
    m.querySelector(".modal-body").innerHTML = body;
    const f = m.querySelector(".modal-footer");
    f.innerHTML = footer || "";
    f.style.display = footer ? "" : "none";
    modalInst = bootstrap.Modal.getOrCreateInstance(m);
    modalInst.show();
    return m;
  };
  UI.closeModal = () => modalInst && modalInst.hide();
  UI.confirm = (text, okLabel, danger) => new Promise(res => {
    let done = false;
    const m = UI.modal(t("Common_AreYouSure"), `<p class="mb-0 text-muted">${esc(text)}</p>`,
      `<button class="btn btn-outline-dark" data-bs-dismiss="modal">${t("Common_Cancel")}</button><button class="btn ${danger ? "btn-danger" : "btn-primary"}" id="cfOk">${esc(okLabel || t("Common_Confirm"))}</button>`, "sm");
    m.querySelector("#cfOk").onclick = () => { done = true; UI.closeModal(); res(true); };
    m.addEventListener("hidden.bs.modal", () => { if (!done) res(false); }, { once: true });
  });

  // ---------------- Business rules (the service layer in the real app) ----------------
  let DB = S.db;
  UI.resetDbRef = () => { DB = S.db; };
  const nowIso = () => new Date().toISOString();

  /* RoutingService: the most specific matching rule wins.
     Priority: road type + district > road type + city > district > city. No rule → the category's fallback (coordinator) institution; none → admin queue. */
  UI.resolveRoute = (categoryId, cityId, districtId, roadClass) => {
    const cands = DB.rules.filter(r => r.categoryId === categoryId && r.cityId === cityId
      && (r.districtId === districtId || r.districtId === null)
      && (!r.roadClass || r.roadClass === roadClass)
      && UI.inst(r.institutionId)?.active);
    const score = r => (r.roadClass ? 2 : 0) + (r.districtId !== null ? 1 : 0);
    cands.sort((a, b) => score(b) - score(a));
    if (cands[0]) return { institutionId: cands[0].institutionId, via: "rule", rule: cands[0] };
    const def = UI.cat(categoryId)?.defaultInstitutionId;
    if (def && UI.inst(def)?.active) return { institutionId: def, via: "default", rule: null };
    return { institutionId: null, via: null, rule: null };
  };
  UI.resolveInstitution = (categoryId, cityId, districtId, roadClass) => UI.resolveRoute(categoryId, cityId, districtId, roadClass).institutionId;
  UI.ROAD_CLASSES = ["state", "main", "local"];
  // Does this category have any road-type rule? (road type is never shown to citizens)
  UI.catUsesRoad = categoryId => DB.rules.some(r => r.categoryId === categoryId && r.roadClass);
  UI.roadLabel = rc => rc ? t("RoadClass_" + rc) : t("RoadClass_any");
  const instUsers = instId => DB.users.filter(u => u.role === "InstitutionUser" && u.institutionId === instId && u.active).map(u => u.id);
  const admins = () => DB.users.filter(u => u.role === "SuperAdmin").map(u => u.id);
  UI.notify = (userIds, type, incidentId) => {
    userIds.forEach(uid => {
      if (S.user && uid === S.user.id) return;
      DB.notifications.unshift({ id: DB.nextIds.notification++, userId: uid, type, incidentId, isRead: false, at: nowIso() });
    });
    UI.refreshBell();
  };

  UI.createIncident = f => {
    const id = DB.nextIds.incident++;
    const route = UI.resolveRoute(f.categoryId, 45, f.districtId, f.roadClass);
    const instId = route.institutionId;
    const at = nowIso();
    const inc = {
      id, citizenId: S.user.id, categoryId: f.categoryId, institutionId: instId, description: f.description,
      lat: f.lat, lng: f.lng, address: f.address, cityId: 45, districtId: f.districtId, roadClass: f.roadClass || "local", routedVia: route.via, isPublic: f.isPublic,
      status: "New", createdAt: at, updatedAt: at, solvedAt: null, rating: null, feedback: null, feedbackAt: null,
      photos: f.photos.map(p => Object.assign({ type: "Before" }, p)),
      history: [{ type: "Created", at, userId: S.user.id }], messages: [], comments: [], supporters: [], supportBase: 0
    };
    DB.incidents.unshift(inc);
    if (instId) UI.notify(instUsers(instId), "IncidentAssigned", id); else UI.notify(admins(), "IncidentAssigned", id);
    return inc;
  };
  UI.markUnderReview = inc => {
    if (inc.status !== "New") return false;
    inc.history.push({ type: "StatusChanged", at: nowIso(), oldStatus: "New", newStatus: "UnderReview", userId: S.user.id, note: null });
    inc.status = "UnderReview"; inc.updatedAt = nowIso();
    UI.notify([inc.citizenId], "StatusChanged", inc.id);
    return true;
  };
  UI.changeStatus = (inc, status, note, afterPhoto) => {
    const at = nowIso();
    inc.history.push({ type: "StatusChanged", at, oldStatus: inc.status, newStatus: status, userId: S.user.id, note: note || null });
    inc.status = status; inc.updatedAt = at;
    if (status === "Solved") { inc.solvedAt = at; if (afterPhoto) inc.photos.push(Object.assign({ type: "After" }, afterPhoto)); }
    UI.notify([inc.citizenId], "StatusChanged", inc.id);
    // PROJECT_PLAN 6.5.1: supporters are told when the issue is solved (the owner already got the status notification)
    if (status === "Solved") UI.notify(inc.supporters.filter(uid => uid !== inc.citizenId), "SupportedIncidentSolved", inc.id);
  };
  UI.transfer =(inc, toId, note, isAdmin) => {
    const at = nowIso();
    inc.history.push({ type: "Transferred", at, from: inc.institutionId, to: toId, note, userId: S.user.id, oldStatus: inc.status, newStatus: "New" });
    inc.institutionId = toId; inc.status = "New"; inc.updatedAt = at;
    UI.notify([inc.citizenId], "Transferred", inc.id);
    UI.notify(instUsers(toId), isAdmin ? "IncidentAssigned" : "Transferred", inc.id);
  };
  UI.sendMessage = (inc, body) => {
    const fromInst = S.user.role === "InstitutionUser";
    inc.messages.push({ id: Date.now(), fromInst, senderId: S.user.id, body, at: nowIso() });
    if (fromInst) UI.notify([inc.citizenId], "NewMessage", inc.id); else if (inc.institutionId) UI.notify(instUsers(inc.institutionId), "NewMessage", inc.id);
  };
  UI.addComment = (inc, body) => {
    inc.comments.push({ id: Date.now(), userId: S.user.id, body, at: nowIso() });
    if (inc.citizenId !== S.user.id) UI.notify([inc.citizenId], "NewComment", inc.id);
  };
  UI.toggleSupport = inc => {
    const i = inc.supporters.indexOf(S.user.id);
    if (i >= 0) { inc.supporters.splice(i, 1); return false; }
    inc.supporters.push(S.user.id); return true;
  };

  // Duplicate hint (PROJECT_PLAN 6.5.1): public, open, same category, within 150 m, not the citizen's own; nearest 3
  const distMeters = (aLat, aLng, bLat, bLng) => {
    const R = 6371000, rad = x => x * Math.PI / 180, dLat = rad(bLat - aLat), dLng = rad(bLng - aLng);
    const h = Math.sin(dLat / 2) ** 2 + Math.cos(rad(aLat)) * Math.cos(rad(bLat)) * Math.sin(dLng / 2) ** 2;
    return 2 * R * Math.asin(Math.sqrt(h));
  };
  UI.NEARBY_RADIUS = 150;
  UI.findNearby = (lat, lng, categoryId) => DB.incidents
    .filter(i => i.isPublic && UI.isOpen(i.status) && i.categoryId === categoryId && i.citizenId !== S.user.id)
    .map(i => ({ inc: i, meters: Math.round(distMeters(lat, lng, i.lat, i.lng)) }))
    .filter(x => x.meters <= UI.NEARBY_RADIUS)
    .sort((a, b) => a.meters - b.meters)
    .slice(0, 3);

  // Notification text: built from type + incident category in the current language at display time
  UI.notifText = nt => {
    const inc = UI.inc(nt.incidentId);
    const vars = { id: UI.track(nt.incidentId), cat: inc ? UI.catName(UI.cat(inc.categoryId)) : "", status: inc ? t("Status_" + inc.status) : "" };
    const role = S.user?.role;
    if (nt.type === "IncidentAssigned") return t(role === "SuperAdmin" ? (inc && inc.institutionId ? "Notification_AssignedAdmin" : "Notification_Unassigned") : "Notification_Assigned", vars);
    if (nt.type === "Transferred") return t(role === "Citizen" ? "Notification_TransferredCitizen" : "Notification_TransferredInst", vars);
    if (nt.type === "SupportedIncidentSolved") return t("Notification_SupportedSolved", vars);
    return t("Notification_" + nt.type, vars);
  };
  UI.NOTIF_ICON = { IncidentAssigned: ["bi-inbox-fill", "blue"], StatusChanged: ["bi-arrow-repeat", "violet"], Transferred: ["bi-arrow-left-right", "sun"], NewMessage: ["bi-chat-dots-fill", "mint"], NewComment: ["bi-chat-quote-fill", "coral"], SupportedIncidentSolved: ["bi-arrow-up-circle-fill", "mint"] };
  UI.myNotifs = () => S.user ? DB.notifications.filter(n => n.userId === S.user.id).sort((a, b) => b.at.localeCompare(a.at)) : [];
  UI.unread = () => UI.myNotifs().filter(n => !n.isRead).length;
  UI.refreshBell = () => {
    const c = UI.unread();
    document.querySelectorAll("[data-bell-count]").forEach(el => { el.textContent = c > 9 ? "9+" : c; el.style.display = c ? "" : "none"; });
    const m = UI.myNotifs().filter(n => !n.isRead && n.type === "NewMessage").length; // unread messages: badge of the "Messages" button
    document.querySelectorAll("[data-msg-count]").forEach(el => { el.textContent = m > 9 ? "9+" : m; el.style.display = m ? "" : "none"; });
  };
  UI.detailRouteFor = id => S.user?.role === "InstitutionUser" ? "inst-issue-" + id : S.user?.role === "SuperAdmin" ? "admin-issue-" + id : "issue-" + id;

  // ---------------- Session ----------------
  UI.login = (user, silent) => {
    S.user = user;
    if (user.lang && user.lang !== S.lang) UI.setLang(user.lang, true);
    if (!silent) UI.toast(t("Auth_Welcome", { name: user.name.split(" ")[0] }));
  };
  UI.logout = () => { S.user = null; UI.toast(t("Auth_LoggedOut"), "info"); UI.go("home"); };
  UI.homeFor = u => !u ? "home" : u.role === "Citizen" ? "issues" : u.role === "InstitutionUser" ? "inst" : "admin";
  UI.setLang = (l, noRender) => {
    S.lang = l;
    document.documentElement.lang = l;
    try { localStorage.setItem("ui-lang", l); } catch (e) { /* none */ }
    if (S.user) S.user.lang = l;
    if (!noRender) UI.render(true);
  };

  // ---------------- Router ----------------
  const routes = UI.routes = {};
  UI.route = (name, def) => { routes[name] = def; };
  UI.go = name => { if (location.hash.slice(1) === name) UI.render(); else location.hash = name; };
  UI.parse = () => {
    const h = decodeURIComponent(location.hash.slice(1)) || "home";
    if (routes[h]) return { name: h, def: routes[h], param: null };
    const m = h.match(/^(.*)-(\d+)$/);
    if (m && routes[m[1] + "-:id"]) return { name: m[1] + "-:id", def: routes[m[1] + "-:id"], param: Number(m[2]) };
    return { name: "404", def: routes["404"], param: null };
  };

  let lastLayoutKey = "";
  UI.render = force => {
    S.cleanup.forEach(fn => { try { fn(); } catch (e) { /* ignore */ } });
    S.cleanup = [];
    let { name, def, param } = UI.parse();
    // authorization
    if (def.roles && !S.user) {
      S.returnTo = location.hash.slice(1);
      UI.toast(t("Auth_LoginRequired"), "info");
      location.replace("#login");
      return;
    }
    if (def.guestOnly && S.user) { location.replace("#" + UI.homeFor(S.user)); return; }
    let forbidden = def.roles && !def.roles.includes(S.user.role);
    const layout = def.layout === "auto" ? (S.user && S.user.role !== "Citizen" ? "panel" : "site") : (def.layout || "site");
    const key = layout + "|" + (S.user?.id || "-") + "|" + S.lang;
    if (force || key !== lastLayoutKey) { UI.renderLayout(layout); lastLayoutKey = key; }
    UI.markNav(name, param);
    const view = document.getElementById("view");
    if (forbidden) { view.innerHTML = UI.errorPage(403); }
    else {
      const out = def.render(param);
      if (out === null) view.innerHTML = UI.errorPage(404);
      else view.innerHTML = out;
      if (out !== null && def.mount) def.mount(param);
    }
    UI.refreshBell();
    if (!S.keepScroll) window.scrollTo(0, 0);
    S.keepScroll = false;
    document.title = (def.title ? def.title(param) + " · " : "") + "UrbanIssue";
  };
  UI.rerender = () => { S.keepScroll = true; UI.render(); };
  UI.onCleanup = fn => S.cleanup.push(fn);

  UI.errorPage = code => `
    <div class="container error-page"><div>
      <div class="code ${code === 404 ? "text-primary" : ""}" style="${code === 403 ? "color:var(--ui-coral)" : ""}">${code}</div>
      <h2 class="mt-2">${t("Error_" + code + "_Title")}</h2>
      <p class="text-muted mx-auto" style="max-width:420px">${t("Error_" + code + "_Text")}</p>
      <a href="#${UI.homeFor(S.user)}" class="btn btn-primary mt-2"><i class="bi bi-house-door"></i>${t("Error_BackHome")}</a>
    </div></div>`;

  UI.empty = (icon, title, text, action) => `
    <div class="empty"><span class="icon-circle tone-blue"><i class="bi ${icon}"></i></span>
    <h3 class="h5">${title}</h3><p class="text-muted mx-auto" style="max-width:380px">${text}</p>${action || ""}</div>`;

  // ---------------- Layouts ----------------
  const brand = (href) => `<a href="#${href}" class="brand" aria-label="UrbanIssue"><span class="brand-mark"><i class="bi bi-geo-alt-fill"></i></span><span class="brand-text">UrbanIssue</span></a>`;
  const langSwitch = () => `<div class="lang-switch" role="group" aria-label="${t("Common_Language")}"><button data-lang="tr" class="${S.lang === "tr" ? "active" : ""}">TR</button><button data-lang="en" class="${S.lang === "en" ? "active" : ""}">EN</button></div>`;
  const userMenu = (dark) => {
    const u = S.user;
    const roleLbl = t("Role_" + u.role);
    return `<div class="dropdown">
      <button class="btn p-0 border-0 d-flex align-items-center gap-2" data-bs-toggle="dropdown" aria-expanded="false" aria-label="${t("Nav_Account")}">
        ${UI.avatar(u.name)}<span class="d-none d-xl-inline text-start lh-sm ${dark ? "text-white" : ""}"><span class="d-block fw-bold small">${esc(u.name)}</span><span class="d-block" style="font-size:11px;opacity:.7">${roleLbl}</span></span>
      </button>
      <ul class="dropdown-menu dropdown-menu-end">
        <li class="px-3 py-2"><div class="fw-bold">${esc(u.name)}</div><div class="small text-muted">${esc(u.email)}</div></li>
        <li><hr class="dropdown-divider"></li>
        ${u.role !== "Citizen" ? `<li><a class="dropdown-item" href="#${UI.homeFor(u)}"><i class="bi bi-grid-1x2"></i>${t("Nav_Panel")}</a></li>` : `<li><a class="dropdown-item" href="#issues"><i class="bi bi-inboxes"></i>${t("Nav_MyIssues")}</a></li>`}
        <li><a class="dropdown-item" href="#notifications"><i class="bi bi-bell"></i>${t("Nav_Notifications")}</a></li>
        <li><a class="dropdown-item" href="#profile"><i class="bi bi-person"></i>${t("Nav_Profile")}</a></li>
        <li><a class="dropdown-item" href="#password"><i class="bi bi-shield-lock"></i>${t("Nav_ChangePassword")}</a></li>
        <li><hr class="dropdown-divider"></li>
        <li><button class="dropdown-item text-danger" data-action="logout"><i class="bi bi-box-arrow-right text-danger"></i>${t("Nav_Logout")}</button></li>
      </ul></div>`;
  };
  const bell = () => `<a href="#notifications" class="bell" aria-label="${t("Nav_Notifications")}"><i class="bi bi-bell"></i><span class="count" data-bell-count style="display:none"></span></a>`;

  /** The phone menu of the site header: a drawer that slides in from the left (like the panel menu), with a backdrop. */
  UI.toggleNav = open => {
    const drawer = document.getElementById("mobileMenu"), backdrop = document.getElementById("navBackdrop"), button = document.getElementById("navToggle");
    if (!drawer || !button) return;
    const show = open === undefined ? !drawer.classList.contains("open") : open;
    drawer.classList.toggle("open", show);
    backdrop.classList.toggle("open", show);
    drawer.setAttribute("aria-hidden", String(!show));
    button.setAttribute("aria-expanded", String(show));
    document.body.classList.toggle("nav-open", show);
  };
  document.addEventListener("keydown", e => { if (e.key === "Escape") UI.toggleNav(false); });
  window.addEventListener("resize", () => { if (window.innerWidth >= 992) UI.toggleNav(false); });
  UI.renderLayout = layout => {
    document.body.className = "layout-" + layout + (layout === "site" && S.user && S.user.role === "Citizen" ? " has-bottom-nav" : "");
    const app = document.getElementById("app");
    const fab = `<button class="demo-tab" data-action="demo" aria-label="${t("Demo_SwitchRole")}"><i class="bi bi-person-badge"></i><span class="lbl">${t("Demo_TabLabel")}</span><span class="role">${S.user ? esc(t("Role_" + S.user.role)) : t("Role_Guest")}</span></button>`;
    const footer = `<footer class="site-footer"><div class="container d-flex flex-wrap gap-3 justify-content-between align-items-center">
          <div class="d-flex align-items-center gap-3">${brand("home")}</div>
          <div class="d-flex gap-3"><a href="#explore">${t("Nav_Explore")}</a><a href="#faq">${t("Nav_Faq")}</a><a href="#contact">${t("Nav_Contact")}</a></div>
          <div class="small">© 2026 UrbanIssue</div>
        </div></footer>`;
    if (layout === "auth") {
      app.innerHTML = `<div class="auth-topbar">${brand("home")}${langSwitch()}</div><main id="view"></main>${footer}${fab}`;
    } else if (layout === "site") {
      const u = S.user;
      let right = langSwitch();
      if (!u) right += `<a href="#login" class="btn btn-outline-dark btn-sm">${t("Nav_Login")}</a><a href="#register" class="btn btn-primary btn-sm d-none d-sm-inline-flex">${t("Nav_Register")}</a>`;
      else if (u.role === "Citizen") right += `<a href="#report" class="btn btn-primary btn-sm d-none d-lg-inline-flex"><i class="bi bi-plus-lg"></i>${t("Nav_Report")}</a>${bell()}${userMenu()}`;
      else right += `<a href="#${UI.homeFor(u)}" class="btn btn-dark btn-sm d-none d-sm-inline-flex"><i class="bi bi-grid-1x2"></i>${t("Nav_Panel")}</a>${bell()}${userMenu()}`;
      const links = [["explore", "Nav_Explore"]];
      if (u && u.role === "Citizen") links.push(["issues", "Nav_MyIssues"], ["messages", "Nav_Messages"]);
      links.push(["faq", "Nav_Faq"], ["contact", "Nav_Contact"]);
      const linkHtml = links.map(([r, k]) => `<a href="#${r}" data-nav="${r}">${t(k)}</a>`).join("");
      const NAV_ICONS = { explore: "bi-compass", issues: "bi-inboxes", messages: "bi-chat-dots", faq: "bi-question-circle", contact: "bi-envelope" };
      const drawerLinks = links.map(([r, k]) => `<a href="#${r}" data-nav="${r}"><i class="bi ${NAV_ICONS[r] || "bi-dot"}"></i>${t(k)}</a>`).join("");
      app.innerHTML = `
        <header class="site-nav" id="siteNav"><div class="container inner">
          ${brand("home")}
          <nav class="nav-links ms-3" aria-label="${t("Nav_Main")}">${linkHtml}</nav>
          <div class="ms-auto d-flex align-items-center gap-2">${right}</div>
          <button class="nav-toggle" type="button" data-action="nav" id="navToggle" aria-label="${t("Nav_Menu")}" aria-expanded="false" aria-controls="mobileMenu"><i class="bi bi-list"></i></button>
        </div>
        </header>
        <div class="nav-backdrop" id="navBackdrop" data-action="nav"></div>
        <aside class="nav-drawer" id="mobileMenu" aria-hidden="true" aria-label="${t("Nav_Main")}">
          <div class="nav-drawer-head">${brand("home")}<button class="nav-toggle ms-auto" type="button" data-action="nav" aria-label="${t("Nav_Menu")}"><i class="bi bi-list"></i></button></div>
          <nav class="nav-drawer-links">${drawerLinks}</nav>
        </aside>
        <main id="view"></main>
        ${footer}
        ${u && u.role === "Citizen" ? `<nav class="bottom-nav" aria-label="${t("Nav_Mobile")}"><div class="row-items">
          <a href="#explore" class="bn-item" data-nav="explore"><i class="bi bi-compass"></i>${t("Nav_Explore")}</a>
          <a href="#issues" class="bn-item" data-nav="issues"><i class="bi bi-inboxes"></i>${t("Nav_MyIssues")}</a>
          <a href="#report" class="bn-item bn-report" data-nav="report"><span class="plus"><i class="bi bi-plus-lg"></i></span><span>${t("Nav_ReportShort")}</span></a>
          <a href="#messages" class="bn-item" data-nav="messages"><i class="bi bi-chat-dots"></i>${t("Nav_Messages")}<span class="count" data-msg-count style="display:none"></span></a>
          <a href="#profile" class="bn-item" data-nav="profile"><i class="bi bi-person-circle"></i>${t("Nav_Profile")}</a>
        </div></nav>` : ""}${fab}`;
    } else {
      const u = S.user;
      const isAdmin = u.role === "SuperAdmin";
      const db = S.db;
      const link = (r, icon, key, n) => `<a href="#${r}" class="side-link" data-nav="${r}"><i class="bi ${icon}"></i><span>${t(key)}</span>${n ? `<span class="n">${n}</span>` : ""}</a>`;
      let side;
      if (isAdmin) {
        const un = db.incidents.filter(i => !i.institutionId).length;
        const cm = db.contactMessages.filter(m => !m.isRead).length;
        side = `<div class="grp">${t("Panel_General")}</div>${link("admin", "bi-speedometer2", "Panel_Dashboard")}${link("admin-issues", "bi-inboxes", "Panel_AllIssues", un)}
          <div class="grp">${t("Panel_Management")}</div>${link("admin-institutions", "bi-buildings", "Panel_Institutions")}${link("admin-users", "bi-person-badge", "Panel_InstitutionUsers")}${link("admin-citizens", "bi-people", "Panel_Citizens")}${link("admin-categories", "bi-tags", "Panel_Categories")}${link("admin-rules", "bi-diagram-3", "Panel_Rules")}
          <div class="grp">${t("Panel_Communication")}</div>${link("admin-messages", "bi-envelope", "Panel_ContactMessages", cm)}`;
      } else {
        const nNew = db.incidents.filter(i => i.institutionId === u.institutionId && i.status === "New").length;
        side = `<div class="grp">${t("Panel_General")}</div>${link("inst", "bi-speedometer2", "Panel_Dashboard")}${link("inst-issues", "bi-inboxes", "Panel_Requests", nNew)}${link("inst-map", "bi-map", "Panel_Map")}`;
      }
      side += `<div class="grp">${t("Panel_Account")}</div>${link("notifications", "bi-bell", "Nav_Notifications")}${link("profile", "bi-person", "Nav_Profile")}
        <div class="mt-4 p-3 rounded-4 tone-blue small"><div class="fw-bold mb-1"><i class="bi bi-globe2 me-1"></i>${t("Panel_PublicSite")}</div><div class="mb-2" style="opacity:.85">${t("Panel_PublicSiteText")}</div><a href="#explore" class="fw-bold">${t("Nav_Explore")} →</a></div>`;
      const ctx = isAdmin ? t("Panel_AdminCtx") : `${UI.instLogo(UI.inst(u.institutionId), 34)}<span>${esc(UI.instName(u.institutionId))}</span>`;
      app.innerHTML = `
        <header class="panel-top">
          <button class="menu-btn" data-action="side" aria-label="${t("Nav_Menu")}"><i class="bi bi-list"></i></button>
          ${brand(UI.homeFor(u))}<span class="ctx">${ctx}</span>
          <div class="ms-auto d-flex align-items-center gap-2">${langSwitch()}${bell()}${userMenu(true)}</div>
        </header>
        <div class="panel-shell"><aside class="panel-side" id="panelSide" aria-label="${t("Nav_Main")}">${side}</aside><div class="side-backdrop" data-action="side"></div><main class="panel-main" id="view"></main></div>${fab}`;
    }
  };
  UI.markNav = (name, param) => {
    const base = name.replace("-:id", "");
    const map = { "issue": "issues", "created": "issues", "explore-map": "explore", "explore": "explore", "inst-issue": "inst-issues", "admin-issue": "admin-issues", "admin-institution": "admin-institutions", "password": "profile" };
    const cur = map[base] || base;
    document.querySelectorAll("[data-nav]").forEach(a => a.classList.toggle("active", a.dataset.nav === cur));
    document.getElementById("panelSide")?.classList.remove("open");
    document.querySelector(".side-backdrop")?.classList.remove("open");
  };

  // ---------------- Global event handling ----------------
  document.addEventListener("click", e => {
    const a = e.target.closest("[data-action]");
    if (a) {
      const act = a.dataset.action;
      if (act === "logout") { e.preventDefault(); UI.logout(); }
      if (act === "demo") { e.preventDefault(); UI.demoPanel(); }
      if (act === "nav") UI.toggleNav();
      if (act === "side") { document.getElementById("panelSide")?.classList.toggle("open"); document.querySelector(".side-backdrop")?.classList.toggle("open"); }
    }
    if (e.target.closest("#mobileMenu a")) UI.toggleNav(false);   // a link of the phone menu closes it
    const l = e.target.closest("[data-lang]");
    if (l) UI.setLang(l.dataset.lang);
    const row = e.target.closest("[data-href]");
    if (row && !e.target.closest("a,button,input,select,label")) UI.go(row.dataset.href);
  });
  document.addEventListener("keydown", e => {
    const row = e.target.closest && e.target.closest("[data-href]");
    if (row && (e.key === "Enter" || e.key === " ") && e.target === row) { e.preventDefault(); UI.go(row.dataset.href); }
  });
  window.addEventListener("scroll", () => document.getElementById("siteNav")?.classList.toggle("scrolled", window.scrollY > 8), { passive: true });
  window.addEventListener("hashchange", () => UI.render());
  // Navbar bell counter: in the real app a fetch every 60 s (/Notifications/UnreadCount)
  setInterval(() => UI.refreshBell(), 60000);

  // ---------------- Share ----------------
  UI.share = async inc => {
    const url = location.href.split("#")[0] + "#explore-" + inc.id;
    const title = UI.catName(UI.cat(inc.categoryId)) + " " + UI.track(inc.id);
    try { if (navigator.share) { await navigator.share({ title, url }); return; } } catch (e) { if (e && e.name === "AbortError") return; }
    try { await navigator.clipboard.writeText(url); UI.toast(t("Share_Copied")); return; } catch (e) { /* no clipboard */ }
    const m = UI.modal(t("Share_Title"), `<p class="text-muted small">${t("Share_Text")}</p><div class="input-group"><input class="form-control" id="shareUrl" readonly value="${esc(url)}"><button class="btn btn-primary" id="shareCopy">${t("Common_Copy")}</button></div>`, null, "");
    m.querySelector("#shareUrl").select();
    m.querySelector("#shareCopy").onclick = () => { m.querySelector("#shareUrl").select(); try { document.execCommand("copy"); UI.toast(t("Share_Copied")); } catch (e) { /* none */ } };
  };

  // ---------------- Photo viewer ----------------
  UI.viewer = (photos, start, labels) => {
    let idx = start || 0;
    const m = document.getElementById("viewerModal");
    const stage = m.querySelector(".frame");
    const cnt = m.querySelector(".v-count");
    const lbl = m.querySelector(".v-label");
    const draw = () => {
      stage.innerHTML = UI.photo(photos[idx]);
      cnt.textContent = (idx + 1) + " / " + photos.length;
      lbl.textContent = labels ? labels[idx] : "";
      m.querySelectorAll(".nav-btn").forEach(b => b.style.display = photos.length > 1 ? "" : "none");
    };
    m.querySelector(".prev").onclick = () => { idx = (idx - 1 + photos.length) % photos.length; draw(); };
    m.querySelector(".next").onclick = () => { idx = (idx + 1) % photos.length; draw(); };
    let sx = null;
    const st = m.querySelector(".stage");
    st.ontouchstart = e => { sx = e.touches[0].clientX; };
    st.ontouchend = e => { if (sx === null) return; const dx = e.changedTouches[0].clientX - sx; if (Math.abs(dx) > 40) (dx < 0 ? m.querySelector(".next") : m.querySelector(".prev")).click(); sx = null; };
    m.onkeydown = e => { if (e.key === "ArrowRight") m.querySelector(".next").click(); if (e.key === "ArrowLeft") m.querySelector(".prev").click(); };
    draw();
    bootstrap.Modal.getOrCreateInstance(m).show();
  };

  // ---------------- Validation helpers ----------------
  UI.passwordOk = p => p.length >= 8 && /[a-zA-ZçğıöşüÇĞİÖŞÜ]/.test(p) && /\d/.test(p);
  UI.emailOk = e => /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(e);
  UI.setInvalid = (el, bad) => { el.classList.toggle("is-invalid", !!bad); return !bad; };

  // Demo file reading (PhotoStorageService in the real app)
  UI.readPhoto = file => new Promise((res, rej) => {
    const okType = ["image/jpeg", "image/png", "image/webp"].includes(file.type) && /\.(jpe?g|png|webp)$/i.test(file.name);
    if (!okType) return rej(t("Photo_InvalidType"));
    if (file.size > 5 * 1024 * 1024) return rej(t("Photo_TooLarge"));
    const r = new FileReader();
    r.onload = () => res({ src: r.result });
    r.onerror = () => rej(t("Photo_InvalidType"));
    r.readAsDataURL(file);
  });
})();
