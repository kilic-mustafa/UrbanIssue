/* UrbanIssue demo — institution panel and admin panel */
(function () {
  const UI = window.UI, S = UI.S, t = UI.t, esc = UI.esc;
  const INST = ["InstitutionUser"], ADMIN = ["SuperAdmin"];
  const DAY = 86400000;

  // ---------------- Chart helpers (Chart.js) ----------------
  Chart.defaults.font.family = "'Plus Jakarta Sans', system-ui, sans-serif";
  Chart.defaults.font.size = 12;
  Chart.defaults.color = "#667085";
  Chart.defaults.plugins.legend.display = false;
  Chart.defaults.plugins.tooltip.backgroundColor = "#14161F";
  Chart.defaults.plugins.tooltip.padding = 10;
  Chart.defaults.plugins.tooltip.cornerRadius = 10;
  Chart.defaults.plugins.tooltip.displayColors = false;
  const chart = (id, cfg) => { const el = document.getElementById(id); if (!el) return; const c = new Chart(el, cfg); UI.onCleanup(() => c.destroy()); return c; };
  const grid = { color: "#EFEDE7", drawTicks: false };
  const barOpts = (horizontal) => ({
    indexAxis: horizontal ? "y" : "x", responsive: true, maintainAspectRatio: false,
    scales: { x: { grid: horizontal ? grid : { display: false }, border: { display: false }, ticks: { precision: 0, padding: 6 } }, y: { grid: horizontal ? { display: false } : grid, border: { display: false }, ticks: { precision: 0, padding: 6 } } },
    interaction: { mode: "nearest", intersect: false }
  });
  const barDs = (data, colors) => ({ data, backgroundColor: colors, borderRadius: 4, borderSkipped: "start", barThickness: 18, maxBarThickness: 22 });
  const trend = list => {
    const days = [], vals = [];
    for (let i = 29; i >= 0; i--) {
      const d = new Date(Date.now() - i * DAY); d.setHours(0, 0, 0, 0);
      const e = d.getTime() + DAY;
      days.push(d.toLocaleDateString(S.lang === "en" ? "en-GB" : "tr-TR", { day: "numeric", month: "short" }));
      vals.push(list.filter(x => { const tt = new Date(x.createdAt).getTime(); return tt >= d.getTime() && tt < e; }).length);
    }
    return { days, vals };
  };
  const lineCfg = (labels, data) => ({
    type: "line", data: { labels, datasets: [{ data, borderColor: "#2F6BFF", backgroundColor: "rgba(47,107,255,.08)", fill: true, tension: .35, borderWidth: 2, pointRadius: 0, pointHoverRadius: 5, pointBackgroundColor: "#2F6BFF", pointBorderColor: "#fff", pointBorderWidth: 2 }] },
    options: { responsive: true, maintainAspectRatio: false, interaction: { mode: "index", intersect: false }, scales: { x: { grid: { display: false }, border: { display: false }, ticks: { maxTicksLimit: 7, maxRotation: 0 } }, y: { grid, border: { display: false }, beginAtZero: true, ticks: { precision: 0, maxTicksLimit: 5 } } } }
  });
  const statBox = (tone, icon, label, val, sub, href) => `<${href ? `a href="#${href}"` : "div"} class="stat-box tone-${tone} ${href ? "ui-card-hover" : ""}"><span class="lbl"><i class="bi ${icon}"></i>${label}</span><span class="val">${val}</span>${sub ? `<span class="sub">${sub}</span>` : ""}</${href ? "a" : "div"}>`;
  const avgSolveDays = list => { const s = list.filter(i => i.solvedAt); if (!s.length) return "–"; const d = s.reduce((a, i) => a + (new Date(i.solvedAt) - new Date(i.createdAt)), 0) / s.length / DAY; return d.toLocaleString(S.lang === "en" ? "en-GB" : "tr-TR", { maximumFractionDigits: 1 }); };
  const avgRating = list => { const r = list.filter(i => i.rating); return r.length ? (r.reduce((a, i) => a + i.rating, 0) / r.length).toFixed(1) : "–"; };
  const head = (crumb, title, actions) => `<div class="panel-head"><div><div class="crumb">${crumb}</div><h1>${title}</h1></div>${actions ? `<div class="d-flex gap-2 flex-wrap">${actions}</div>` : ""}</div>`;

  // ---------------- Request table ----------------
  const incTable = (list, hrefFor, cols) => {
    if (!list.length) return `<div class="ui-card">${UI.empty("bi-inbox", t("Panel_EmptyTitle"), t("Panel_EmptyText"))}</div>`;
    return `<div class="ui-card overflow-hidden"><div class="table-responsive-lg"><table class="ui-table responsive"><thead><tr>
      <th>${t("Panel_Col_Request")}</th><th>${t("Field_Category")}</th><th>${t("Field_District")}</th>${cols.inst ? `<th>${t("Panel_Col_Institution")}</th>` : ""}<th>${t("Panel_Col_Status")}</th>${cols.vis ? `<th>${t("Wizard_Visibility")}</th>` : ""}<th>${t("Panel_Col_Support")}</th><th>${t("Panel_Col_Date")}</th></tr></thead><tbody>
      ${list.map(inc => { const c = UI.cat(inc.categoryId); return `<tr class="clickable ${inc.status === "New" && !cols.inst ? "unread" : ""}" data-href="${hrefFor(inc)}" tabindex="0">
        <td class="td-main"><div class="d-flex gap-3 align-items-center"><div class="tbl-thumb">${UI.cover(inc)}</div><div style="min-width:0;max-width:340px"><div class="track-no small">${UI.track(inc.id)}</div><div class="${inc.status === "New" ? "fw-bold" : "fw-semibold"} text-truncate">${esc(inc.description)}</div></div></div></td>
        <td data-label="${t("Field_Category")}">${UI.catLine(c)}</td>
        <td data-label="${t("Field_District")}">${esc(UI.district(inc.districtId)?.name)}</td>
        ${cols.inst ? `<td data-label="${t("Panel_Col_Institution")}">${inc.institutionId ? `<span class="small fw-semibold">${esc(UI.instName(inc.institutionId))}</span>` : `<span class="badge-pill tone-coral"><i class="bi bi-exclamation-circle"></i>${t("Common_Unassigned")}</span>`}</td>` : ""}
        <td data-label="${t("Panel_Col_Status")}">${UI.statusBadge(inc.status)}</td>
        ${cols.vis ? `<td data-label="${t("Wizard_Visibility")}">${inc.isPublic ? `<i class="bi bi-globe2 text-muted"></i>` : `<i class="bi bi-lock-fill" style="color:var(--ui-violet-ink)"></i>`}<span class="small ms-1">${inc.isPublic ? t("Visibility_Public") : t("Visibility_Private")}</span></td>` : ""}
        <td data-label="${t("Panel_Col_Support")}"><span class="sup-count" title="${t("Duplicate_Affected", { n: UI.supportCount(inc) })}"><i class="bi bi-arrow-up-circle"></i>${UI.supportCount(inc)}</span></td>
        <td data-label="${t("Panel_Col_Date")}" class="small text-muted text-nowrap">${UI.fmtDate(inc.createdAt)}<div style="font-size:11px">${UI.relTime(inc.createdAt)}</div></td></tr>`; }).join("")}
      </tbody></table></div><div class="pager"><span>${t("Common_PageInfo", { from: 1, to: list.length, total: list.length })}</span><span class="d-flex gap-1"><button class="btn btn-sm btn-outline-dark" disabled><i class="bi bi-chevron-left"></i></button><button class="btn btn-sm btn-dark">1</button><button class="btn btn-sm btn-outline-dark" disabled><i class="bi bi-chevron-right"></i></button></span></div></div>`;
  };

  // ---------------- Shared left column (request details) ----------------
  const leftCol = inc => {
    const c = UI.cat(inc.categoryId), cu = UI.user(inc.citizenId), tone = UI.STATUS_TONE[inc.status];
    const photos = inc.photos.filter(p => p.type === "Before").concat(inc.photos.filter(p => p.type === "After"));
    return `<div class="status-strip tone-${tone}"><span class="icon-circle sm vivid-${tone}"><i class="bi ${UI.STATUS_ICON[inc.status]}"></i></span><div class="flex-grow-1">${t("Panel_StatusIs", { status: t("Status_" + inc.status) })}<div class="small fw-semibold" style="opacity:.8">${t("Panel_LastUpdate")}: ${UI.fmtDate(inc.updatedAt, true)}</div></div><span class="track-no">${UI.track(inc.id)}</span></div>
      <div class="ui-card ui-card-pad mt-3"><div class="info-grid">
        <div class="k">${t("Field_Category")}</div><div class="v">${UI.catLine(c)}</div>
        <div class="k">${t("Panel_Col_Status")}</div><div class="v">${UI.statusBadge(inc.status)}</div>
        <div class="k">${t("Panel_Col_Date")}</div><div class="v">${UI.fmtDate(inc.createdAt, true)}</div>
        <div class="k">${t("Panel_Col_Support")}</div><div class="v"><span class="sup-count"><i class="bi bi-arrow-up-circle"></i>${UI.supportCount(inc)}</span></div>
        <div class="k">${t("Field_Address")}</div><div class="v">${esc(inc.address)}</div>
        ${UI.catUsesRoad(inc.categoryId) ? `<div class="k">${t("Field_RoadClass")}</div><div class="v">${esc(UI.roadLabel(inc.roadClass))}</div>` : ""}
        <div class="k">${t("Panel_Coordinates")}</div><div class="v font-monospace small">${inc.lat.toFixed(5)}, ${inc.lng.toFixed(5)}</div>
        <div class="k">${t("Wizard_Visibility")}</div><div class="v">${inc.isPublic ? t("Visibility_Public") : `<span style="color:var(--ui-violet-ink)"><i class="bi bi-lock-fill me-1"></i>${t("Visibility_Private")}</span>`}</div>
      </div></div>
      <div class="ui-card overflow-hidden mt-3"><div class="map border-0 rounded-0" style="height:240px" id="pMap"></div></div>
      <div class="ui-card ui-card-pad mt-3"><div class="d-flex justify-content-between mb-2"><h2 class="h6 fw-bold mb-0">${t("Panel_Photos")}</h2><span class="small text-muted">${photos.length}</span></div>
        <div class="photo-grid">${photos.map((p, i) => `<div class="cell" data-pv="${i}" role="button" tabindex="0" aria-label="${t("Detail_OpenPhoto")}">${UI.photo(p, { tag: p.type === "After" ? t("Detail_After") : t("Detail_Before") })}</div>`).join("")}</div></div>
      <div class="ui-card ui-card-pad mt-3"><h2 class="h6 fw-bold mb-2">${t("Detail_Description")}</h2><p class="mb-0" style="line-height:1.6">${esc(inc.description)}</p></div>
      <div class="ui-card ui-card-pad mt-3"><h2 class="h6 fw-bold mb-3">${t("Panel_Citizen")}</h2><div class="d-flex gap-3 align-items-center">${UI.avatar(cu.name)}<div><div class="fw-bold">${esc(cu.name)}</div><div class="small text-muted">${esc(cu.email)}${cu.phone ? " · " + esc(cu.phone) : ""}</div></div></div></div>`;
  };
  const mountLeft = inc => {
    const map = UI.makeMap(document.getElementById("pMap"), { lat: inc.lat, lng: inc.lng, zoom: 15 });
    L.marker([inc.lat, inc.lng], { icon: UI.pinIcon(UI.STATUS_TONE[inc.status], UI.cat(inc.categoryId).icon, true) }).addTo(map);
    const photos = inc.photos.filter(p => p.type === "Before").concat(inc.photos.filter(p => p.type === "After"));
    const labels = photos.map(p => p.type === "After" ? t("Detail_After") : t("Detail_Before"));
    document.querySelectorAll("[data-pv]").forEach(el => { const o = () => UI.viewer(photos, Number(el.dataset.pv), labels); el.onclick = o; el.onkeydown = e => { if (e.key === "Enter") o(); }; });
  };

  // ================= INSTITUTION PANEL =================
  const myInc = () => S.db.incidents.filter(i => i.institutionId === S.user.institutionId); // data isolation: own institution only

  UI.route("inst", {
    roles: INST, layout: "panel", title: () => t("Panel_Dashboard"),
    render() {
      const l = myInc();
      const cnt = s => l.filter(i => i.status === s).length;
      const last30 = l.filter(i => Date.now() - new Date(i.createdAt) < 30 * DAY).length;
      const recent = l.slice().sort((a, b) => b.createdAt.localeCompare(a.createdAt)).slice(0, 5);
      return head(esc(UI.instName(S.user.institutionId)), t("Panel_Hello", { name: esc(S.user.name.split(" ")[0]) })) + `
        <div class="row g-3">${UI.STATUS.map(s => `<div class="col-6 col-md-4 col-xl"><a href="#inst-issues" data-stfilter="${s}" class="d-block h-100">${statBox(UI.STATUS_TONE[s], UI.STATUS_ICON[s], t("Status_" + s), cnt(s))}</a></div>`).join("")}</div>
        <div class="row g-3 mt-1">
          <div class="col-md-4">${statBox("white", "bi-stopwatch", t("Stats_AvgSolve"), avgSolveDays(l), t("Stats_Days"))}</div>
          <div class="col-md-4">${statBox("white", "bi-star", t("Stats_AvgRating"), avgRating(l) + `<span class="fs-6 text-muted"> / 5</span>`, t("Stats_RatingCount", { n: l.filter(i => i.rating).length }))}</div>
          <div class="col-md-4">${statBox("white", "bi-calendar-range", t("Stats_Last30"), last30, t("Stats_NewRequests"))}</div>
        </div>
        <div class="row g-3 mt-1">
          <div class="col-xl-7"><div class="ui-card chart-card h-100"><h3>${t("Stats_Trend")}</h3><div class="hint">${t("Stats_TrendHint")}</div><div class="chart-wrap"><canvas id="cTrend" aria-label="${t("Stats_Trend")}" role="img"></canvas></div></div></div>
          <div class="col-xl-5"><div class="ui-card chart-card h-100"><h3>${t("Stats_ByStatus")}</h3><div class="hint">${t("Stats_ByStatusHint")}</div><div class="chart-wrap"><canvas id="cStatus" role="img" aria-label="${t("Stats_ByStatus")}"></canvas></div></div></div>
          <div class="col-xl-5"><div class="ui-card chart-card h-100"><h3>${t("Stats_ByCategory")}</h3><div class="hint">${t("Stats_ByCategoryHint")}</div><div class="chart-wrap"><canvas id="cCat" role="img" aria-label="${t("Stats_ByCategory")}"></canvas></div></div></div>
          <div class="col-xl-7"><div class="ui-card h-100"><div class="d-flex justify-content-between align-items-center p-3 pb-2"><h3 class="h6 fw-bold mb-0">${t("Panel_RecentRequests")}</h3><a href="#inst-issues" class="small fw-bold">${t("Home_SeeAll")} →</a></div>
            ${recent.map(inc => `<a href="#inst-issue-${inc.id}" class="d-flex gap-3 align-items-center px-3 py-2 border-top" style="color:inherit"><div class="tbl-thumb">${UI.cover(inc)}</div><div class="flex-grow-1" style="min-width:0"><div class="fw-semibold text-truncate small">${esc(inc.description)}</div><div class="small text-muted">${UI.track(inc.id)} · ${UI.relTime(inc.createdAt)}</div></div>${UI.statusBadge(inc.status)}</a>`).join("") || `<div class="p-3 text-muted small">${t("Panel_EmptyText")}</div>`}
          </div></div>
        </div>`;
    },
    mount() {
      const l = myInc();
      document.querySelectorAll("[data-stfilter]").forEach(a => a.onclick = () => { IF.status = a.dataset.stfilter; });
      const tr = trend(l);
      chart("cTrend", lineCfg(tr.days, tr.vals));
      chart("cStatus", { type: "bar", data: { labels: UI.STATUS.map(s => t("Status_" + s)), datasets: [barDs(UI.STATUS.map(s => l.filter(i => i.status === s).length), UI.STATUS.map(s => UI.STATUS_HEX[s]))] }, options: barOpts(false) });
      const cats = S.db.categories.map(c => [UI.catName(c), l.filter(i => i.categoryId === c.id).length]).filter(x => x[1]).sort((a, b) => b[1] - a[1]);
      chart("cCat", { type: "bar", data: { labels: cats.map(x => x[0]), datasets: [barDs(cats.map(x => x[1]), "#2F6BFF")] }, options: barOpts(true) });
    }
  });

  // Sorting of request lists (PROJECT_PLAN 6.5.1). "priority" (default): open requests only, most supported first, newest on ties; closed ones are not listed. "newest": every status.
  const sortIncidents = (l, sort) => sort === "priority"
    ? l.filter(i => UI.isOpen(i.status)).sort((a, b) => UI.supportCount(b) - UI.supportCount(a) || b.createdAt.localeCompare(a.createdAt))
    : l.sort((a, b) => b.createdAt.localeCompare(a.createdAt));
  const sortSelect = (id, value) => `<select class="form-select ms-auto" id="${id}" style="width:auto;min-width:170px" aria-label="${t("Panel_Sort")}"><option value="priority" ${value === "priority" ? "selected" : ""}>${t("Panel_SortPriority")}</option><option value="newest" ${value === "newest" ? "selected" : ""}>${t("Panel_SortNewest")}</option></select>`;
  const statusChoices = sort => sort === "priority" ? UI.STATUS.filter(UI.isOpen) : UI.STATUS;

  const IF = S.view.instFilter = { cat: "", status: "", from: "", to: "", sort: "priority" };
  const applyIF = (l, mode = "list") => {
    if (IF.cat) l = l.filter(i => i.categoryId === Number(IF.cat));
    if (IF.status) l = l.filter(i => i.status === IF.status);
    if (IF.from) l = l.filter(i => i.createdAt.slice(0, 10) >= IF.from);
    if (IF.to) l = l.filter(i => i.createdAt.slice(0, 10) <= IF.to);
    return sortIncidents(l, mode === "list" ? IF.sort : "newest"); // the map always shows every status
  };
  const instFilterBar = mode => `<div class="ui-card filter-bar">
      <div class="seg"><button data-go="inst-issues" class="${mode === "list" ? "active" : ""}"><i class="bi bi-list-ul"></i>${t("Panel_List")}</button><button data-go="inst-map" class="${mode === "map" ? "active" : ""}"><i class="bi bi-map"></i>${t("Panel_Map")}</button></div>
      <select class="form-select" id="fCat" aria-label="${t("Field_Category")}"><option value="">${t("Explore_AllCategories")}</option>${S.db.categories.map(c => `<option value="${c.id}" ${IF.cat == c.id ? "selected" : ""}>${esc(UI.catName(c))}</option>`).join("")}</select>
      <select class="form-select" id="fSt" aria-label="${t("Panel_Col_Status")}"><option value="">${t("Panel_AllStatuses")}</option>${statusChoices(mode === "list" ? IF.sort : "newest").map(s => `<option value="${s}" ${IF.status === s ? "selected" : ""}>${t("Status_" + s)}</option>`).join("")}</select>
      <div class="d-flex align-items-center gap-1"><input type="date" class="form-control" id="fFrom" value="${IF.from}" aria-label="${t("Panel_DateFrom")}" style="min-width:140px"><span class="text-muted">–</span><input type="date" class="form-control" id="fTo" value="${IF.to}" aria-label="${t("Panel_DateTo")}" style="min-width:140px"></div>
      ${IF.cat || IF.status || IF.from || IF.to ? `<button class="btn btn-sm btn-link" id="fClear">${t("Common_ClearFilters")}</button>` : ""}
      ${mode === "list" ? sortSelect("fSort", IF.sort) : ""}
    </div>`;
  const bindIF = () => {
    document.querySelectorAll("[data-go]").forEach(b => b.onclick = () => UI.go(b.dataset.go));
    const set = (id, k) => document.getElementById(id).onchange = e => { IF[k] = e.target.value; UI.rerender(); };
    set("fCat", "cat"); set("fSt", "status"); set("fFrom", "from"); set("fTo", "to");
    const so = document.getElementById("fSort");
    if (so) so.onchange = e => { IF.sort = e.target.value; if (IF.sort === "priority" && IF.status && !UI.isOpen(IF.status)) IF.status = ""; UI.rerender(); };
    const c = document.getElementById("fClear"); if (c) c.onclick = () => { Object.assign(IF, { cat: "", status: "", from: "", to: "" }); UI.rerender(); };
  };
  UI.route("inst-issues", {
    roles: INST, layout: "panel", title: () => t("Panel_Requests"),
    render() {
      const l = applyIF(myInc());
      return head(esc(UI.instName(S.user.institutionId)), t("Panel_Requests")) + instFilterBar("list") + incTable(l, i => "inst-issue-" + i.id, {});
    },
    mount: bindIF
  });
  UI.route("inst-map", {
    roles: INST, layout: "panel", title: () => t("Panel_Map"),
    render() {
      return head(esc(UI.instName(S.user.institutionId)), t("Panel_MapTitle")) + instFilterBar("map") + `<div class="map tall" id="iMap"></div><div class="legend-row mt-3">${UI.STATUS.map(s => `<span><span class="d dot-${s}"></span>${t("Status_" + s)}</span>`).join("")}</div>`;
    },
    mount() { bindIF(); const map = UI.makeMap(document.getElementById("iMap"), { scroll: true }); UI.addIncidentMarkers(map, applyIF(myInc(), "map").slice(0, 500), i => "inst-issue-" + i.id); }
  });

  // Institution request details
  const MT = S.view.manage = { tab: "status", pick: null, after: null };
  UI.route("inst-issue-:id", {
    roles: INST, layout: "panel", title: id => UI.track(id),
    render(id) {
      const inc = UI.inc(id);
      if (!inc || inc.institutionId !== S.user.institutionId) return null; // another institution's request → 404 (existence is not leaked)
      if (MT.id !== inc.id) { MT.id = inc.id; MT.tab = "status"; MT.pick = null; MT.after = null; MT.viewedToast = UI.markUnderReview(inc); }
      const others = S.db.institutions.filter(i => i.active && i.id !== inc.institutionId);
      const closed = inc.status === "Solved" || inc.status === "Rejected";
      const opts = [["InProgress", "bi-hourglass-split"], ["Solved", "bi-check2-circle"], ["Rejected", "bi-x-circle"]];
      let tabBody = "";
      if (MT.tab === "status") {
        tabBody = `<div class="small text-muted mb-2">${closed ? t("Manage_ReopenHint") : t("Manage_PickStatus")}</div>
          <div class="status-pick">${opts.map(([s, ic]) => `<button type="button" data-pick="${s}" class="${MT.pick === s ? "sel-" + s : ""}" ${inc.status === s || (closed && s !== "InProgress") ? "disabled" : ""}><i class="bi ${ic}"></i>${closed && s === "InProgress" ? t("Manage_Reopen") : t("Status_" + s)}</button>`).join("")}</div>
          <label class="form-label mt-3" for="mNote">${t("Manage_Note")} <span class="fw-normal small text-muted">${MT.pick === "Rejected" ? `· <b style="color:var(--ui-coral-ink)">${t("Manage_NoteRequired")}</b>` : "· " + t("Manage_NoteOptional")}</span></label>
          <textarea class="form-control" id="mNote" rows="3" maxlength="500" placeholder="${t("Manage_NotePh")}"></textarea><div class="invalid-msg">${t("Manage_NoteRequiredMsg")}</div>
          ${MT.pick === "Solved" ? `<div class="mt-3"><div class="form-label">${t("Manage_AfterPhoto")} <span class="fw-normal small text-muted">· ${t("Manage_NoteOptional")}</span></div>
            ${MT.after ? `<div class="d-flex gap-2 align-items-center"><div style="width:72px;height:72px;border-radius:12px;overflow:hidden">${UI.photo(MT.after)}</div><button type="button" class="btn btn-sm btn-soft-danger" id="mAfterRm">${t("Common_Remove")}</button></div>`
              : `<label class="mini-drop d-block" for="mAfter"><i class="bi bi-camera me-1"></i>${t("Manage_AddAfter")}<input type="file" id="mAfter" class="visually-hidden" accept=".jpg,.jpeg,.png,.webp"></label><button type="button" class="btn btn-link btn-sm p-0 mt-1" id="mAfterSample">${t("Wizard_UseSample")}</button>`}</div>` : ""}
          <button class="btn btn-primary w-100 mt-3" id="mSave" ${MT.pick ? "" : "disabled"}><i class="bi bi-check2"></i>${t("Manage_Update")}</button>
          <div class="small text-muted mt-2"><i class="bi bi-bell me-1"></i>${t("Manage_NotifyHint")}</div>`;
      } else if (MT.tab === "transfer") {
        tabBody = `<div class="small text-muted mb-3">${t("Manage_TransferHint")}</div>
          <label class="form-label" for="tInst">${t("Manage_TargetInst")}</label><select class="form-select" id="tInst"><option value="">${t("Common_Select")}</option>${others.map(i => `<option value="${i.id}">${esc(i.name)}</option>`).join("")}</select><div class="invalid-msg">${t("Validation_Required")}</div>
          <label class="form-label mt-3" for="tNote">${t("Manage_Note")} <span class="small fw-bold" style="color:var(--ui-coral-ink)">· ${t("Manage_NoteRequired")}</span></label><textarea class="form-control" id="tNote" rows="3" maxlength="500" placeholder="${t("Manage_TransferNotePh")}"></textarea><div class="invalid-msg">${t("Manage_NoteRequiredMsg")}</div>
          <button class="btn btn-dark w-100 mt-3" id="tSave"><i class="bi bi-arrow-left-right"></i>${t("Manage_Transfer")}</button>`;
      } else {
        tabBody = `<div class="chat" id="chat" style="max-height:340px">${UI.chat(inc, "inst")}</div>
          <form id="iMsg" class="d-flex gap-2 mt-3"><label class="visually-hidden" for="iMsgBody">${t("Detail_WriteMessage")}</label><input class="form-control" id="iMsgBody" maxlength="1000" placeholder="${t("Chat_PlaceholderInst")}"><button class="btn btn-primary btn-icon" aria-label="${t("Common_Send")}"><i class="bi bi-send-fill"></i></button></form>
          <div class="small text-muted mt-2"><i class="bi bi-lock me-1"></i>${t("Chat_PrivateNote")}</div>`;
      }
      return `<div class="panel-head"><div><div class="crumb"><a href="#inst-issues">${t("Panel_Requests")}</a> / ${UI.track(inc.id)}</div><h1>${esc(UI.catName(UI.cat(inc.categoryId)))}</h1></div><a href="#inst-issues" class="btn btn-outline-dark"><i class="bi bi-arrow-left"></i>${t("Common_Back")}</a></div>
        <div class="row g-4"><div class="col-xl-7">${leftCol(inc)}</div>
        <div class="col-xl-5"><div class="manage-card">
          <div class="ui-card ui-card-pad"><h2 class="h5 fw-bold mb-3">${t("Manage_Title")}</h2>
            <div class="manage-tabs" role="tablist">${[["status", "bi-arrow-repeat", "Manage_TabStatus"], ["transfer", "bi-arrow-left-right", "Manage_TabTransfer"], ["msg", "bi-chat-dots", "Manage_TabMessage"]].map(([k, ic, l]) => `<button role="tab" data-tab="${k}" class="${MT.tab === k ? "active" : ""}"><i class="bi ${ic}"></i>${t(l)}${k === "msg" && inc.messages.length ? ` <span class="badge-pill tone-blue" style="padding:0 .4rem">${inc.messages.length}</span>` : ""}</button>`).join("")}</div>
            ${tabBody}</div>
          <div class="ui-card ui-card-pad mt-3"><h2 class="h6 fw-bold mb-3">${t("Detail_Timeline")}</h2>${UI.timeline(inc, true)}</div>
        </div></div></div>`;
    },
    mount(id) {
      const inc = UI.inc(id);
      mountLeft(inc);
      if (MT.viewedToast) { UI.toast(t("Manage_AutoUnderReview"), "info"); MT.viewedToast = false; }
      document.querySelectorAll("[data-tab]").forEach(b => b.onclick = () => { MT.tab = b.dataset.tab; UI.rerender(); });
      document.querySelectorAll("[data-pick]").forEach(b => b.onclick = () => { MT.pick = b.dataset.pick; const n = document.getElementById("mNote").value; UI.rerender(); document.getElementById("mNote").value = n; });
      const g = x => document.getElementById(x);
      if (g("mAfter")) g("mAfter").onchange = async e => { try { MT.after = await UI.readPhoto(e.target.files[0]); const n = g("mNote").value; UI.rerender(); g("mNote").value = n; } catch (m) { UI.toast(m, "err"); } };
      if (g("mAfterSample")) g("mAfterSample").onclick = () => { MT.after = { ph: inc.categoryId, v: 1 }; const n = g("mNote").value; UI.rerender(); g("mNote").value = n; };
      if (g("mAfterRm")) g("mAfterRm").onclick = () => { MT.after = null; const n = g("mNote").value; UI.rerender(); g("mNote").value = n; };
      if (g("mSave")) g("mSave").onclick = () => {
        const note = g("mNote").value.trim();
        if (MT.pick === "Rejected" && !UI.setInvalid(g("mNote"), !note)) return;
        UI.changeStatus(inc, MT.pick, note, MT.pick === "Solved" ? MT.after : null);
        UI.toast(t("Manage_Updated", { status: t("Status_" + MT.pick) }));
        MT.pick = null; MT.after = null;
        UI.render(true);
      };
      if (g("tSave")) g("tSave").onclick = async () => {
        let ok = UI.setInvalid(g("tInst"), !g("tInst").value);
        ok = UI.setInvalid(g("tNote"), !g("tNote").value.trim()) && ok;
        if (!ok) return;
        const to = Number(g("tInst").value), note = g("tNote").value.trim();
        if (!(await UI.confirm(t("Manage_TransferConfirm", { inst: UI.instName(to) }), t("Manage_Transfer")))) return;
        UI.transfer(inc, to, note);
        MT.id = null;
        UI.toast(t("Manage_Transferred"));
        UI.go("inst-issues");
      };
      if (g("chat")) g("chat").scrollTop = g("chat").scrollHeight;
      if (g("iMsg")) g("iMsg").onsubmit = e => { e.preventDefault(); const v = g("iMsgBody").value.trim(); if (!v) return; UI.sendMessage(inc, v); UI.toast(t("Chat_Sent")); UI.rerender(); };
    }
  });

  // ================= ADMIN PANEL =================
  const D = () => S.db;
  UI.route("admin", {
    roles: ADMIN, layout: "panel", title: () => t("Panel_Dashboard"),
    render() {
      const db = D();
      const un = db.incidents.filter(i => !i.institutionId).length;
      return head(t("Panel_AdminCtx"), t("Panel_Hello", { name: esc(S.user.name.split(" ")[0]) })) + `
        ${un ? `<a href="#admin-issues" data-unq class="queue-alert tone-coral mb-3"><span class="icon-circle vivid-coral"><i class="bi bi-exclamation-triangle"></i></span><div class="flex-grow-1"><div class="fw-bold">${t("Admin_QueueTitle", { n: un })}</div><div class="small" style="opacity:.85">${t("Admin_QueueText")}</div></div><span class="fw-bold">${t("Admin_QueueCta")} →</span></a>` : ""}
        <div class="row g-3">
          <div class="col-6 col-xl-3">${statBox("blue", "bi-people", t("Admin_TotalCitizens"), db.users.filter(u => u.role === "Citizen").length, "", "admin-citizens")}</div>
          <div class="col-6 col-xl-3">${statBox("violet", "bi-buildings", t("Admin_TotalInstitutions"), db.institutions.filter(i => i.active).length, t("Admin_InstUsers", { n: db.users.filter(u => u.role === "InstitutionUser").length }), "admin-institutions")}</div>
          <div class="col-6 col-xl-3">${statBox("mint", "bi-inboxes", t("Admin_TotalIssues"), db.incidents.length, t("Admin_SolvedCount", { n: db.incidents.filter(i => i.status === "Solved").length }), "admin-issues")}</div>
          <div class="col-6 col-xl-3">${statBox("coral", "bi-hourglass-split", t("Common_Unassigned"), un, t("Admin_WaitingAssign"), "admin-issues")}</div>
        </div>
        <div class="row g-3 mt-1">
          <div class="col-xl-6"><div class="ui-card chart-card h-100"><h3>${t("Stats_ByInstitution")}</h3><div class="hint">${t("Stats_ByInstitutionHint")}</div><div class="chart-wrap"><canvas id="aInst" role="img" aria-label="${t("Stats_ByInstitution")}"></canvas></div></div></div>
          <div class="col-xl-6"><div class="ui-card chart-card h-100"><h3>${t("Stats_ByCategory")}</h3><div class="hint">${t("Stats_ByCategoryHint")}</div><div class="chart-wrap"><canvas id="aCat" role="img" aria-label="${t("Stats_ByCategory")}"></canvas></div></div></div>
          <div class="col-xl-7"><div class="ui-card chart-card h-100"><h3>${t("Stats_Trend")}</h3><div class="hint">${t("Stats_TrendHintAll")}</div><div class="chart-wrap"><canvas id="aTrend" role="img" aria-label="${t("Stats_Trend")}"></canvas></div></div></div>
          <div class="col-xl-5"><div class="ui-card chart-card h-100"><h3>${t("Stats_ByDistrict")}</h3><div class="hint">${t("Stats_ByDistrictHint")}</div><div class="chart-wrap"><canvas id="aDist" role="img" aria-label="${t("Stats_ByDistrict")}"></canvas></div></div></div>
        </div>`;
    },
    mount() {
      const db = D();
      const uq = document.querySelector("[data-unq]"); if (uq) uq.onclick = () => { AF.tab = "unassigned"; };
      const inst = db.institutions.map(i => [i.short, db.incidents.filter(x => x.institutionId === i.id).length]);
      inst.push([t("Common_Unassigned"), db.incidents.filter(x => !x.institutionId).length]);
      chart("aInst", { type: "bar", data: { labels: inst.map(x => x[0]), datasets: [barDs(inst.map(x => x[1]), inst.map((x, i) => i === inst.length - 1 ? "#FF5C4D" : "#2F6BFF"))] }, options: barOpts(false) });
      const cats = db.categories.map(c => [UI.catName(c), db.incidents.filter(i => i.categoryId === c.id).length]).filter(x => x[1]).sort((a, b) => b[1] - a[1]);
      chart("aCat", { type: "bar", data: { labels: cats.map(x => x[0]), datasets: [barDs(cats.map(x => x[1]), "#2F6BFF")] }, options: barOpts(true) });
      const tr = trend(db.incidents); chart("aTrend", lineCfg(tr.days, tr.vals));
      const ds = db.districts.map(d => [d.name, db.incidents.filter(i => i.districtId === d.id).length]).filter(x => x[1]).sort((a, b) => b[1] - a[1]);
      chart("aDist", { type: "bar", data: { labels: ds.map(x => "Manisa / " + x[0]), datasets: [barDs(ds.map(x => x[1]), "#2F6BFF")] }, options: barOpts(true) });
    }
  });

  const AF = S.view.adminFilter = { tab: "all", inst: "", cat: "", status: "", sort: "priority" };
  UI.route("admin-issues", {
    roles: ADMIN, layout: "panel", title: () => t("Panel_AllIssues"),
    render() {
      let l = D().incidents.slice();
      const un = l.filter(i => !i.institutionId).length;
      if (AF.tab === "unassigned") l = l.filter(i => !i.institutionId);
      if (AF.inst) l = l.filter(i => i.institutionId === Number(AF.inst));
      if (AF.cat) l = l.filter(i => i.categoryId === Number(AF.cat));
      if (AF.status) l = l.filter(i => i.status === AF.status);
      l = sortIncidents(l, AF.sort);
      return head(t("Panel_AdminCtx"), t("Panel_AllIssues")) + `<div class="ui-card filter-bar">
        <div class="seg"><button data-tab="all" class="${AF.tab === "all" ? "active" : ""}">${t("Common_All")}</button><button data-tab="unassigned" class="${AF.tab === "unassigned" ? "active" : ""}"><i class="bi bi-exclamation-circle"></i>${t("Common_Unassigned")}<span class="n">${un}</span></button></div>
        <select class="form-select" id="aI" aria-label="${t("Panel_Col_Institution")}"><option value="">${t("Admin_AllInstitutions")}</option>${D().institutions.map(i => `<option value="${i.id}" ${AF.inst == i.id ? "selected" : ""}>${esc(i.name)}</option>`).join("")}</select>
        <select class="form-select" id="aC" aria-label="${t("Field_Category")}"><option value="">${t("Explore_AllCategories")}</option>${D().categories.map(c => `<option value="${c.id}" ${AF.cat == c.id ? "selected" : ""}>${esc(UI.catName(c))}</option>`).join("")}</select>
        <select class="form-select" id="aS" aria-label="${t("Panel_Col_Status")}"><option value="">${t("Panel_AllStatuses")}</option>${statusChoices(AF.sort).map(s => `<option value="${s}" ${AF.status === s ? "selected" : ""}>${t("Status_" + s)}</option>`).join("")}</select>
        ${sortSelect("aSort", AF.sort)}
      </div>` + incTable(l, i => "admin-issue-" + i.id, { inst: true, vis: true });
    },
    mount() {
      document.querySelectorAll("[data-tab]").forEach(b => b.onclick = () => { AF.tab = b.dataset.tab; UI.rerender(); });
      [["aI", "inst"], ["aC", "cat"], ["aS", "status"]].forEach(([id, k]) => document.getElementById(id).onchange = e => { AF[k] = e.target.value; UI.rerender(); });
      document.getElementById("aSort").onchange = e => { AF.sort = e.target.value; if (AF.sort === "priority" && AF.status && !UI.isOpen(AF.status)) AF.status = ""; UI.rerender(); };
    }
  });

  const AM = S.view.adminManage = { tab: "assign" };
  UI.route("admin-issue-:id", {
    roles: ADMIN, layout: "panel", title: id => UI.track(id),
    render(id) {
      const inc = UI.inc(id);
      if (!inc) return null;
      if (AM.id !== inc.id) { AM.id = inc.id; AM.tab = inc.institutionId ? "status" : "assign"; }
      let body = "";
      if (AM.tab === "assign") {
        const suggested = UI.resolveInstitution(inc.categoryId, 45, inc.districtId, inc.roadClass);
        body = `<div class="small text-muted mb-3">${inc.institutionId ? t("Admin_ReassignHint") : t("Admin_AssignHint")}</div>
          <label class="form-label" for="asInst">${t("Manage_TargetInst")}</label><select class="form-select" id="asInst"><option value="">${t("Common_Select")}</option>${D().institutions.filter(i => i.active && i.id !== inc.institutionId).map(i => `<option value="${i.id}">${esc(i.name)}</option>`).join("")}</select><div class="invalid-msg">${t("Validation_Required")}</div>
          ${!suggested ? `<div class="small mt-2 p-2 rounded-3 tone-sun"><i class="bi bi-lightbulb me-1"></i>${t("Admin_NoRuleTip")} <a href="#admin-rules">${t("Panel_Rules")} →</a></div>` : ""}
          <label class="form-label mt-3" for="asNote">${t("Manage_Note")} <span class="fw-normal small text-muted">· ${t("Manage_NoteOptional")}</span></label><textarea class="form-control" id="asNote" rows="2" maxlength="500"></textarea>
          <button class="btn btn-primary w-100 mt-3" id="asSave"><i class="bi bi-building-check"></i>${t("Admin_Assign")}</button>`;
      } else if (AM.tab === "status") {
        body = `<label class="form-label" for="stSel">${t("Panel_Col_Status")}</label><select class="form-select" id="stSel">${UI.STATUS.map(s => `<option value="${s}" ${inc.status === s ? "selected" : ""}>${t("Status_" + s)}</option>`).join("")}</select>
          <label class="form-label mt-3" for="stNote">${t("Manage_Note")}</label><textarea class="form-control" id="stNote" rows="2" maxlength="500"></textarea><div class="invalid-msg">${t("Manage_NoteRequiredMsg")}</div>
          <button class="btn btn-primary w-100 mt-3" id="stSave"><i class="bi bi-check2"></i>${t("Manage_Update")}</button>`;
      } else {
        body = `<div class="d-flex justify-content-between align-items-center p-3 rounded-4" style="background:var(--ui-bg)"><div><div class="fw-bold">${t("Wizard_Visibility")}</div><div class="small text-muted">${inc.isPublic ? t("Visibility_PublicText") : t("Visibility_PrivateText")}</div></div><div class="form-check form-switch m-0"><input class="form-check-input" type="checkbox" role="switch" id="visSw" ${inc.isPublic ? "checked" : ""} aria-label="${t("Visibility_Public")}"></div></div>
          <div class="mt-3 p-3 rounded-4 tone-coral"><div class="fw-bold mb-1">${t("Admin_DeleteTitle")}</div><div class="small mb-2">${t("Admin_DeleteText")}</div><button class="btn btn-danger btn-sm" id="delInc"><i class="bi bi-trash3"></i>${t("Admin_DeleteIssue")}</button></div>`;
      }
      return `<div class="panel-head"><div><div class="crumb"><a href="#admin-issues">${t("Panel_AllIssues")}</a> / ${UI.track(inc.id)}</div><h1>${esc(UI.catName(UI.cat(inc.categoryId)))}</h1></div><a href="#admin-issues" class="btn btn-outline-dark"><i class="bi bi-arrow-left"></i>${t("Common_Back")}</a></div>
        <div class="row g-4"><div class="col-xl-7">${leftCol(inc)}
          <div class="ui-card ui-card-pad mt-3"><h2 class="h6 fw-bold mb-2">${t("Detail_Comments")} <span class="text-muted">(${inc.comments.length})</span></h2>${inc.comments.length ? inc.comments.map(c => { const u = UI.user(c.userId); return `<div class="comment">${UI.avatar(u.name)}<div class="flex-grow-1"><div class="d-flex justify-content-between"><span class="fw-bold small">${esc(u.name)}</span><span class="small text-muted">${UI.relTime(c.at)}</span></div><div class="small mt-1">${esc(c.body)}</div></div><button class="btn btn-sm btn-soft-danger align-self-start" data-delc="${c.id}" aria-label="${t("Common_Delete")}"><i class="bi bi-trash3"></i></button></div>`; }).join("") : `<div class="small text-muted">${t("Detail_NoComments")}</div>`}</div>
        </div>
        <div class="col-xl-5"><div class="manage-card">
          <div class="ui-card ui-card-pad"><div class="d-flex justify-content-between align-items-center mb-3"><h2 class="h5 fw-bold mb-0">${t("Manage_Title")}</h2>${inc.institutionId ? `<span class="small fw-semibold text-muted text-truncate ms-2" style="max-width:200px">${esc(UI.instName(inc.institutionId))}</span>` : `<span class="badge-pill tone-coral">${t("Common_Unassigned")}</span>`}</div>
            <div class="manage-tabs">${[["assign", "bi-building-check", "Admin_TabAssign"], ["status", "bi-arrow-repeat", "Manage_TabStatus"], ["other", "bi-sliders", "Admin_TabOther"]].map(([k, ic, l]) => `<button data-tab="${k}" class="${AM.tab === k ? "active" : ""}"><i class="bi ${ic}"></i>${t(l)}</button>`).join("")}</div>${body}</div>
          <div class="ui-card ui-card-pad mt-3"><h2 class="h6 fw-bold mb-3">${t("Detail_Timeline")}</h2>${UI.timeline(inc, true)}</div>
          ${inc.messages.length ? `<div class="ui-card ui-card-pad mt-3"><h2 class="h6 fw-bold mb-1">${t("Detail_Messages")}</h2><div class="small text-muted">${t("Admin_MessagesInfo", { n: inc.messages.length })}</div></div>` : ""}
        </div></div></div>`;
    },
    mount(id) {
      const inc = UI.inc(id); const g = x => document.getElementById(x);
      mountLeft(inc);
      document.querySelectorAll("[data-tab]").forEach(b => b.onclick = () => { AM.tab = b.dataset.tab; UI.rerender(); });
      if (g("asSave")) g("asSave").onclick = () => {
        if (!UI.setInvalid(g("asInst"), !g("asInst").value)) return;
        UI.transfer(inc, Number(g("asInst").value), g("asNote").value.trim() || null, true);
        UI.toast(t("Admin_Assigned", { inst: UI.instName(inc.institutionId) })); AM.tab = "status"; UI.render(true);
      };
      if (g("stSave")) g("stSave").onclick = () => {
        const s = g("stSel").value, n = g("stNote").value.trim();
        if (s === inc.status) return UI.toast(t("Admin_SameStatus"), "warn");
        if (s === "Rejected" && !UI.setInvalid(g("stNote"), !n)) return;
        UI.changeStatus(inc, s, n); UI.toast(t("Manage_Updated", { status: t("Status_" + s) })); UI.rerender();
      };
      if (g("visSw")) g("visSw").onchange = e => { inc.isPublic = e.target.checked; UI.toast(t("Admin_VisibilityChanged")); UI.rerender(); };
      if (g("delInc")) g("delInc").onclick = async () => {
        if (!(await UI.confirm(t("Admin_DeleteConfirm", { id: UI.track(inc.id) }), t("Common_Delete"), true))) return;
        D().incidents = D().incidents.filter(i => i.id !== inc.id); D().notifications = D().notifications.filter(n => n.incidentId !== inc.id);
        UI.toast(t("Admin_Deleted"), "info"); UI.render(true); UI.go("admin-issues");
      };
      document.querySelectorAll("[data-delc]").forEach(b => b.onclick = async () => {
        if (!(await UI.confirm(t("Detail_DeleteCommentQ"), t("Common_Delete"), true))) return;
        inc.comments = inc.comments.filter(c => String(c.id) !== b.dataset.delc); UI.toast(t("Detail_CommentDeleted"), "info"); UI.rerender();
      });
    }
  });

  // ---------- Institutions ----------
  const activeBadge = a => a ? `<span class="badge-pill tone-mint"><i class="bi bi-check-circle"></i>${t("Common_Active")}</span>` : `<span class="badge-pill" style="background:#EEECE6;color:#667085"><i class="bi bi-pause-circle"></i>${t("Common_Passive")}</span>`;
  const instLogo = i => UI.instLogo(i, 44);
  const instForm = i => `<form id="instF" novalidate><div class="row g-3">
      <div class="col-12"><label class="form-label" for="iN">${t("Admin_InstName")}</label><input class="form-control" id="iN" maxlength="150" value="${esc(i?.name || "")}"><div class="invalid-msg" id="iNMsg">${t("Validation_Required")}</div></div>
      <div class="col-12"><label class="form-label" for="iD">${t("Field_Description")}</label><textarea class="form-control" id="iD" rows="2" maxlength="500">${esc(i?.description || "")}</textarea></div>
      <div class="col-sm-6"><label class="form-label" for="iE">${t("Admin_ContactEmail")}</label><input class="form-control" id="iE" value="${esc(i?.email || "")}"></div>
      <div class="col-sm-6"><label class="form-label" for="iP">${t("Admin_ContactPhone")}</label><input class="form-control" id="iP" value="${esc(i?.phone || "")}"></div>
      <div class="col-12"><div class="form-label">${t("Admin_Logo")}</div>
        <div class="d-flex align-items-center gap-3 p-3 rounded-4" style="border:1px dashed var(--ui-border);background:#fff">
          <div id="iLogoPrev"></div>
          <div class="flex-grow-1"><div class="small text-muted mb-2">${t("Admin_LogoHint")}</div>
            <div class="d-flex gap-2 flex-wrap"><label class="btn btn-sm btn-soft mb-0" for="iLogo"><i class="bi bi-upload"></i>${t("Admin_LogoUpload")}</label><input type="file" id="iLogo" class="visually-hidden" accept=".jpg,.jpeg,.png,.webp,image/jpeg,image/png,image/webp"><button type="button" class="btn btn-sm btn-soft-danger" id="iLogoRm">${t("Common_Remove")}</button></div>
            <div class="small mt-1 d-none" id="iLogoErr" style="color:var(--ui-coral-ink)"></div></div>
        </div></div></div></form>`;
  const openInstForm = (i) => {
    const m = UI.modal(i ? t("Admin_EditInstitution") : t("Admin_NewInstitution"), instForm(i), `<button class="btn btn-outline-dark" data-bs-dismiss="modal">${t("Common_Cancel")}</button><button class="btn btn-primary" id="iSave">${t("Common_Save")}</button>`, "lg");
    let logo = i ? (i.logo || null) : null;
    const prev = () => { const nm = m.querySelector("#iN").value.trim() || (i && i.name) || "?"; m.querySelector("#iLogoPrev").innerHTML = UI.instLogo({ name: nm, short: i ? i.short : UI.initials(nm).slice(0, 3), tone: i ? i.tone : "violet", logo }, 64); };
    prev();
    m.querySelector("#iN").addEventListener("input", prev);
    m.querySelector("#iLogo").onchange = async e => {
      const err = m.querySelector("#iLogoErr"); err.classList.add("d-none");
      try { logo = (await UI.readPhoto(e.target.files[0])).src; prev(); } catch (msg) { err.textContent = msg; err.classList.remove("d-none"); }
      e.target.value = "";
    };
    m.querySelector("#iLogoRm").onclick = () => { logo = null; prev(); };
    m.querySelector("#iSave").onclick = () => {
      const n = m.querySelector("#iN"), name = n.value.trim();
      const dup = D().institutions.some(x => x.name.toLowerCase() === name.toLowerCase() && x !== i);
      m.querySelector("#iNMsg").textContent = dup ? t("Admin_InstNameTaken") : t("Validation_Required");
      if (!UI.setInvalid(n, !name || dup)) return;
      const vals = { name, logo, description: m.querySelector("#iD").value.trim(), email: m.querySelector("#iE").value.trim(), phone: m.querySelector("#iP").value.trim() };
      if (i) Object.assign(i, vals); else D().institutions.push(Object.assign({ id: D().nextIds.institution++, short: UI.initials(name).slice(0, 3), tone: "violet", active: true, createdAt: new Date().toISOString() }, vals));
      UI.closeModal(); UI.toast(t("Common_Saved")); UI.render(true);
    };
  };
  UI.route("admin-institutions", {
    roles: ADMIN, layout: "panel", title: () => t("Panel_Institutions"),
    render() {
      const db = D();
      return head(t("Panel_Management"), t("Panel_Institutions"), `<button class="btn btn-primary" id="newInst"><i class="bi bi-plus-lg"></i>${t("Admin_NewInstitution")}</button>`) + `
        <div class="ui-card overflow-hidden"><table class="ui-table responsive"><thead><tr><th>${t("Admin_Institution")}</th><th>${t("Admin_Contact")}</th><th>${t("Admin_Users")}</th><th>${t("Admin_Rules")}</th><th>${t("Admin_OpenIssues")}</th><th>${t("Panel_Col_Status")}</th><th></th></tr></thead><tbody>
        ${db.institutions.map(i => `<tr class="clickable" data-href="admin-institution-${i.id}" tabindex="0">
          <td class="td-main"><div class="d-flex gap-3 align-items-center">${instLogo(i)}<div><div class="fw-bold">${esc(i.name)}</div><div class="small text-muted text-truncate" style="max-width:300px">${esc(i.description || "")}</div></div></div></td>
          <td data-label="${t("Admin_Contact")}" class="small">${esc(i.email || "–")}<div class="text-muted">${esc(i.phone || "")}</div></td>
          <td data-label="${t("Admin_Users")}">${db.users.filter(u => u.institutionId === i.id).length}</td>
          <td data-label="${t("Admin_Rules")}">${db.rules.filter(r => r.institutionId === i.id).length}</td>
          <td data-label="${t("Admin_OpenIssues")}">${db.incidents.filter(x => x.institutionId === i.id && UI.isOpen(x.status)).length}</td>
          <td data-label="${t("Panel_Col_Status")}">${activeBadge(i.active)}</td>
          <td class="text-end"><div class="form-check form-switch d-inline-block m-0"><input class="form-check-input" type="checkbox" role="switch" data-toggle-inst="${i.id}" ${i.active ? "checked" : ""} aria-label="${t("Common_Active")}"></div></td></tr>`).join("")}
        </tbody></table></div>`;
    },
    mount() {
      document.getElementById("newInst").onclick = () => openInstForm(null);
      document.querySelectorAll("[data-toggle-inst]").forEach(sw => sw.onchange = () => { const i = UI.inst(Number(sw.dataset.toggleInst)); i.active = sw.checked; UI.toast(sw.checked ? t("Admin_Activated") : t("Admin_Deactivated"), "info"); UI.rerender(); });
    }
  });

  // Bulk rule creation (area of responsibility)
  const openRuleForm = presetInst => {
    const db = D();
    const m = UI.modal(t("Admin_AddArea"), `<form novalidate>
      ${presetInst ? `<div class="p-3 rounded-4 tone-blue small mb-3"><i class="bi bi-buildings me-1"></i><b>${esc(UI.instName(presetInst))}</b></div>` : `<label class="form-label" for="rI">${t("Admin_Institution")}</label><select class="form-select mb-3" id="rI"><option value="">${t("Common_Select")}</option>${db.institutions.filter(i => i.active).map(i => `<option value="${i.id}">${esc(i.name)}</option>`).join("")}</select>`}
      <div class="row g-3"><div class="col-sm-4"><label class="form-label" for="rC">${t("Field_City")}</label><select class="form-select" id="rC">${db.cities.map(c => `<option value="${c.id}">${esc(c.name)}</option>`).join("")}</select></div>
      <div class="col-sm-4"><label class="form-label" for="rD">${t("Field_District")}</label><select class="form-select" id="rD"><option value="">${t("Admin_WholeCity")}</option>${db.districts.map(d => `<option value="${d.id}">${esc(d.name)}</option>`).join("")}</select></div>
      <div class="col-sm-4"><label class="form-label" for="rR">${t("Field_RoadClass")}</label><select class="form-select" id="rR"><option value="">${t("RoadClass_any")}</option>${UI.ROAD_CLASSES.map(rc => `<option value="${rc}">${t("RoadClass_" + rc)}</option>`).join("")}</select></div></div>
      <div class="small text-muted mt-2"><i class="bi bi-info-circle me-1"></i>${t("Admin_RoadClassHint")}</div>
      <div class="form-label mt-3">${t("Admin_PickCategories")}</div>
      <div class="row g-2">${db.categories.filter(c => c.active).map(c => `<div class="col-sm-6"><label class="d-flex align-items-center gap-2 p-2 rounded-3 border" style="cursor:pointer"><input class="form-check-input m-0" type="checkbox" value="${c.id}" data-rc>${UI.catChip(c)}<span class="small fw-semibold">${esc(UI.catName(c))}</span></label></div>`).join("")}</div>
      <div class="alert alert-danger rounded-4 small mt-3 d-none" id="rErr"></div></form>`,
      `<button class="btn btn-outline-dark" data-bs-dismiss="modal">${t("Common_Cancel")}</button><button class="btn btn-primary" id="rSave">${t("Admin_CreateRules")}</button>`, "lg");
    m.querySelector("#rSave").onclick = () => {
      const err = m.querySelector("#rErr");
      const instId = presetInst || Number(m.querySelector("#rI")?.value);
      const dist = m.querySelector("#rD").value ? Number(m.querySelector("#rD").value) : null;
      const rc = m.querySelector("#rR").value || null;
      const cats = [...m.querySelectorAll("[data-rc]:checked")].map(x => Number(x.value));
      if (!instId || !cats.length) { err.textContent = t("Admin_RuleFormInvalid"); err.classList.remove("d-none"); return; }
      // Conflict check: one rule per (category, city, district, road type)
      const conflicts = cats.map(c => db.rules.find(r => r.categoryId === c && r.cityId === 45 && r.districtId === dist && (r.roadClass || null) === rc)).filter(Boolean);
      if (conflicts.length) {
        err.innerHTML = t("Admin_RuleConflict") + "<ul class='mb-0 mt-1'>" + conflicts.map(r => `<li>${esc(UI.catName(UI.cat(r.categoryId)))} → <b>${esc(UI.instName(r.institutionId))}</b></li>`).join("") + "</ul>";
        err.classList.remove("d-none"); return;
      }
      cats.forEach(c => db.rules.push({ id: db.nextIds.rule++, categoryId: c, cityId: 45, districtId: dist, roadClass: rc, institutionId: instId, createdAt: new Date().toISOString() }));
      UI.closeModal(); UI.toast(t("Admin_RulesCreated", { n: cats.length })); UI.render(true);
    };
  };
  const ruleRows = (rules, showInst) => rules.length ? rules.map(r => `<tr>
      <td class="td-main">${UI.catLine(UI.cat(r.categoryId))}</td>
      <td data-label="${t("Admin_Region")}">Manisa${r.districtId ? " / " + esc(UI.district(r.districtId).name) : ` <span class="badge-pill tone-blue ms-1" style="padding:.1rem .5rem">${t("Admin_WholeCity")}</span>`}</td>
      <td data-label="${t("Field_RoadClass")}">${r.roadClass ? `<span class="badge-pill ${r.roadClass === "state" ? "tone-coral" : r.roadClass === "main" ? "tone-sun" : "tone-mint"}" style="padding:.1rem .55rem">${t("RoadClass_" + r.roadClass)}</span>` : `<span class="small text-muted">${t("RoadClass_any")}</span>`}</td>
      ${showInst ? `<td data-label="${t("Admin_Institution")}" class="small fw-semibold">${esc(UI.instName(r.institutionId))}</td>` : ""}
      <td data-label="${t("Panel_Col_Date")}" class="small text-muted">${UI.fmtDate(r.createdAt)}</td>
      <td class="text-end"><button class="btn btn-sm btn-soft-danger" data-delrule="${r.id}" aria-label="${t("Common_Delete")}"><i class="bi bi-trash3"></i></button></td></tr>`).join("")
    : `<tr><td colspan="6">${UI.empty("bi-diagram-3", t("Admin_NoRules"), t("Admin_NoRulesText"))}</td></tr>`;
  const bindRuleDelete = () => document.querySelectorAll("[data-delrule]").forEach(b => b.onclick = async () => {
    if (!(await UI.confirm(t("Admin_DeleteRuleQ"), t("Common_Delete"), true))) return;
    D().rules = D().rules.filter(r => r.id !== Number(b.dataset.delrule)); UI.toast(t("Admin_RuleDeleted"), "info"); UI.rerender();
  });

  UI.route("admin-institution-:id", {
    roles: ADMIN, layout: "panel", title: id => UI.instName(id),
    render(id) {
      const i = UI.inst(id); if (!i) return null;
      const db = D();
      const users = db.users.filter(u => u.institutionId === i.id);
      const rules = db.rules.filter(r => r.institutionId === i.id).sort((a, b) => (a.districtId || 0) - (b.districtId || 0) || a.categoryId - b.categoryId);
      const l = db.incidents.filter(x => x.institutionId === i.id);
      return `<div class="panel-head"><div><div class="crumb"><a href="#admin-institutions">${t("Panel_Institutions")}</a> / ${esc(i.name)}</div><h1 class="d-flex align-items-center gap-3">${instLogo(i)}${esc(i.name)}</h1></div><div class="d-flex gap-2"><button class="btn btn-outline-dark" id="editInst"><i class="bi bi-pencil"></i>${t("Common_Edit")}</button></div></div>
        <div class="row g-3 mb-3">
          <div class="col-6 col-lg-3">${statBox("white", "bi-inboxes", t("Admin_TotalIssues"), l.length)}</div>
          <div class="col-6 col-lg-3">${statBox("sun", "bi-hourglass-split", t("Admin_OpenIssues"), l.filter(x => UI.isOpen(x.status)).length)}</div>
          <div class="col-6 col-lg-3">${statBox("mint", "bi-check2-circle", t("Status_Solved"), l.filter(x => x.status === "Solved").length)}</div>
          <div class="col-6 col-lg-3">${statBox("white", "bi-star", t("Stats_AvgRating"), avgRating(l))}</div></div>
        <div class="row g-4">
          <div class="col-xl-4"><div class="ui-card ui-card-pad"><h2 class="h6 fw-bold mb-3">${t("Admin_InstInfo")}</h2><div class="info-grid" style="grid-template-columns:110px 1fr">
            <div class="k">${t("Panel_Col_Status")}</div><div class="v">${activeBadge(i.active)}</div>
            <div class="k">${t("Admin_ContactEmail")}</div><div class="v">${esc(i.email || "–")}</div>
            <div class="k">${t("Admin_ContactPhone")}</div><div class="v">${esc(i.phone || "–")}</div>
            <div class="k">${t("Field_Description")}</div><div class="v fw-normal">${esc(i.description || "–")}</div>
            <div class="k">${t("Admin_CreatedAt")}</div><div class="v">${UI.fmtDate(i.createdAt)}</div></div></div>
            <div class="ui-card ui-card-pad mt-3"><div class="d-flex justify-content-between align-items-center mb-2"><h2 class="h6 fw-bold mb-0">${t("Admin_Users")}</h2><button class="btn btn-sm btn-soft" id="addUser"><i class="bi bi-plus-lg"></i>${t("Common_Add")}</button></div>
              ${users.map(u => `<div class="d-flex gap-2 align-items-center py-2 border-top">${UI.avatar(u.name)}<div class="flex-grow-1" style="min-width:0"><div class="fw-semibold small">${esc(u.name)}</div><div class="text-muted text-truncate" style="font-size:12px">${esc(u.email)}</div></div>${u.active ? "" : `<span class="badge-pill" style="background:#EEECE6;color:#667085">${t("Common_Passive")}</span>`}</div>`).join("") || `<div class="small text-muted">${t("Admin_NoUsers")}</div>`}</div></div>
          <div class="col-xl-8"><div class="ui-card overflow-hidden"><div class="d-flex justify-content-between align-items-center p-3"><div><h2 class="h6 fw-bold mb-0">${t("Admin_Areas")}</h2><div class="small text-muted">${t("Admin_AreasHint")}</div></div><button class="btn btn-sm btn-primary" id="addArea"><i class="bi bi-plus-lg"></i>${t("Admin_AddArea")}</button></div>
            <table class="ui-table responsive"><thead><tr><th>${t("Field_Category")}</th><th>${t("Admin_Region")}</th><th>${t("Field_RoadClass")}</th><th>${t("Panel_Col_Date")}</th><th></th></tr></thead><tbody>${ruleRows(rules, false)}</tbody></table></div></div>
        </div>`;
    },
    mount(id) {
      const i = UI.inst(id);
      document.getElementById("editInst").onclick = () => openInstForm(i);
      document.getElementById("addArea").onclick = () => openRuleForm(i.id);
      document.getElementById("addUser").onclick = () => openUserForm(null, i.id);
      bindRuleDelete();
    }
  });

  // ---------- Institution users ----------
  const openUserForm = (u, presetInst) => {
    const db = D();
    const m = UI.modal(u ? t("Admin_EditUser") : t("Admin_NewUser"), `<form novalidate><div class="row g-3">
      <div class="col-12"><label class="form-label" for="uN">${t("Field_FullName")}</label><input class="form-control" id="uN" value="${esc(u?.name || "")}"><div class="invalid-msg">${t("Validation_Required")}</div></div>
      <div class="col-sm-6"><label class="form-label" for="uE">${t("Field_Email")}</label><input class="form-control" id="uE" value="${esc(u?.email || "")}" ${u ? "disabled" : ""}><div class="invalid-msg" id="uEMsg">${t("Validation_Email")}</div></div>
      <div class="col-sm-6"><label class="form-label" for="uI">${t("Admin_Institution")}</label><select class="form-select" id="uI">${db.institutions.filter(i => i.active).map(i => `<option value="${i.id}" ${(u?.institutionId || presetInst) === i.id ? "selected" : ""}>${esc(i.name)}</option>`).join("")}</select></div>
      ${u ? "" : `<div class="col-12"><label class="form-label" for="uP">${t("Admin_TempPassword")}</label><input class="form-control" id="uP" type="text" autocomplete="off">${UI.passRules("uRules")}<div class="small text-muted mt-1">${t("Admin_TempPasswordHint")}</div></div>`}
      </div></form>`, `<button class="btn btn-outline-dark" data-bs-dismiss="modal">${t("Common_Cancel")}</button><button class="btn btn-primary" id="uSave">${t("Common_Save")}</button>`, "lg");
    if (!u) UI.bindPassRules("uP", "uRules");
    m.querySelector("#uSave").onclick = () => {
      let ok = UI.setInvalid(m.querySelector("#uN"), !m.querySelector("#uN").value.trim());
      if (!u) {
        const em = m.querySelector("#uE").value.trim(), taken = db.users.some(x => x.email.toLowerCase() === em.toLowerCase());
        m.querySelector("#uEMsg").textContent = taken ? t("Validation_EmailTaken") : t("Validation_Email");
        ok = UI.setInvalid(m.querySelector("#uE"), !UI.emailOk(em) || taken) && ok;
        const p = UI.passwordOk(m.querySelector("#uP").value); m.querySelector("#uP").classList.toggle("is-invalid", !p); ok = ok && p;
      }
      if (!ok) return;
      if (u) { u.name = m.querySelector("#uN").value.trim(); u.institutionId = Number(m.querySelector("#uI").value); }
      else db.users.push({ id: "i" + db.nextIds.user++, role: "InstitutionUser", institutionId: Number(m.querySelector("#uI").value), name: m.querySelector("#uN").value.trim(), email: m.querySelector("#uE").value.trim(), phone: "", lang: "tr", active: true, createdAt: new Date().toISOString() });
      UI.closeModal(); UI.toast(t("Common_Saved")); UI.rerender();
    };
  };
  const openResetPw = u => {
    const m = UI.modal(t("Admin_ResetPassword"), `<p class="small text-muted">${t("Admin_ResetPasswordText", { name: esc(u.name) })}</p><label class="form-label" for="rpP">${t("Field_NewPassword")}</label><input class="form-control" id="rpP" type="text" autocomplete="off">${UI.passRules("rpRules")}`,
      `<button class="btn btn-outline-dark" data-bs-dismiss="modal">${t("Common_Cancel")}</button><button class="btn btn-primary" id="rpSave">${t("Admin_ResetPassword")}</button>`, "");
    UI.bindPassRules("rpP", "rpRules");
    m.querySelector("#rpSave").onclick = () => { const p = m.querySelector("#rpP"); if (!UI.passwordOk(p.value)) { p.classList.add("is-invalid"); return; } UI.closeModal(); UI.toast(t("Admin_PasswordReset")); };
  };
  const userActions = u => `<div class="d-flex gap-1 justify-content-end">
      ${u.role === "InstitutionUser" ? `<button class="btn btn-sm btn-outline-dark" data-uedit="${u.id}" aria-label="${t("Common_Edit")}"><i class="bi bi-pencil"></i></button>` : `<button class="btn btn-sm btn-outline-dark" data-cdetail="${u.id}" aria-label="${t("Common_Details")}"><i class="bi bi-eye"></i></button>`}
      <button class="btn btn-sm btn-outline-dark" data-upw="${u.id}" title="${t("Admin_ResetPassword")}" aria-label="${t("Admin_ResetPassword")}"><i class="bi bi-key"></i></button>
      <div class="form-check form-switch m-0 ms-1 d-flex align-items-center"><input class="form-check-input" type="checkbox" role="switch" data-uact="${u.id}" ${u.active ? "checked" : ""} aria-label="${t("Common_Active")}"></div></div>`;
  const bindUserActions = () => {
    document.querySelectorAll("[data-uedit]").forEach(b => b.onclick = () => openUserForm(UI.user(b.dataset.uedit)));
    document.querySelectorAll("[data-upw]").forEach(b => b.onclick = () => openResetPw(UI.user(b.dataset.upw)));
    document.querySelectorAll("[data-uact]").forEach(sw => sw.onchange = () => { const u = UI.user(sw.dataset.uact); u.active = sw.checked; UI.toast(sw.checked ? t("Admin_Activated") : t("Admin_UserDeactivated"), "info"); UI.rerender(); });
    document.querySelectorAll("[data-cdetail]").forEach(b => b.onclick = () => {
      const u = UI.user(b.dataset.cdetail); const l = D().incidents.filter(i => i.citizenId === u.id);
      UI.modal(esc(u.name), `<div class="d-flex gap-3 align-items-center mb-3">${UI.avatar(u.name)}<div><div class="small">${esc(u.email)}</div><div class="small text-muted">${esc(u.phone || "–")} · ${t("Profile_MemberSince", { date: UI.fmtDate(u.createdAt) })}</div></div></div>
        <div class="small-caps mb-2">${t("Admin_CitizenIssues", { n: l.length })}</div>${l.map(i => `<a href="#admin-issue-${i.id}" class="d-flex gap-2 align-items-center py-2 border-top" style="color:inherit" data-bs-dismiss="modal"><div class="tbl-thumb">${UI.cover(i)}</div><div class="flex-grow-1 small" style="min-width:0"><div class="fw-semibold text-truncate">${esc(i.description)}</div><div class="text-muted">${UI.track(i.id)}</div></div>${UI.statusBadge(i.status)}</a>`).join("") || `<div class="small text-muted">${t("My_EmptyTitle")}</div>`}`, null, "lg");
    });
  };
  UI.route("admin-users", {
    roles: ADMIN, layout: "panel", title: () => t("Panel_InstitutionUsers"),
    render() {
      const us = D().users.filter(u => u.role === "InstitutionUser");
      return head(t("Panel_Management"), t("Panel_InstitutionUsers"), `<button class="btn btn-primary" id="newUser"><i class="bi bi-person-plus"></i>${t("Admin_NewUser")}</button>`) + `
        <div class="p-3 rounded-4 tone-blue small mb-3"><i class="bi bi-info-circle me-1"></i>${t("Admin_UsersInfo")}</div>
        <div class="ui-card overflow-hidden"><table class="ui-table responsive"><thead><tr><th>${t("Field_FullName")}</th><th>${t("Admin_Institution")}</th><th>${t("Admin_CreatedAt")}</th><th>${t("Panel_Col_Status")}</th><th class="text-end">${t("Common_Actions")}</th></tr></thead><tbody>
        ${us.map(u => `<tr><td class="td-main"><div class="d-flex gap-2 align-items-center">${UI.avatar(u.name)}<div><div class="fw-bold">${esc(u.name)}</div><div class="small text-muted">${esc(u.email)}</div></div></div></td><td data-label="${t("Admin_Institution")}" class="small fw-semibold">${esc(UI.instName(u.institutionId))}</td><td data-label="${t("Admin_CreatedAt")}" class="small text-muted">${UI.fmtDate(u.createdAt)}</td><td data-label="${t("Panel_Col_Status")}">${activeBadge(u.active)}</td><td>${userActions(u)}</td></tr>`).join("")}
        </tbody></table></div>`;
    },
    mount() { document.getElementById("newUser").onclick = () => openUserForm(null); bindUserActions(); }
  });

  // ---------- Citizens ----------
  const CQ = S.view.citizenQ = { q: "" };
  UI.route("admin-citizens", {
    roles: ADMIN, layout: "panel", title: () => t("Panel_Citizens"),
    render() {
      const q = CQ.q.toLocaleLowerCase("tr");
      const us = D().users.filter(u => u.role === "Citizen" && (!q || u.name.toLocaleLowerCase("tr").includes(q) || u.email.toLowerCase().includes(q)));
      return head(t("Panel_Management"), t("Panel_Citizens")) + `
        <div class="ui-card filter-bar"><div class="position-relative flex-grow-1" style="max-width:420px"><i class="bi bi-search position-absolute text-muted" style="left:14px;top:50%;transform:translateY(-50%)"></i><input class="form-control w-100" style="padding-left:2.4rem" id="cq" placeholder="${t("Admin_SearchCitizens")}" value="${esc(CQ.q)}" aria-label="${t("Admin_SearchCitizens")}"></div><span class="small text-muted ms-auto">${t("Explore_Count", { n: us.length })}</span></div>
        <div class="ui-card overflow-hidden"><table class="ui-table responsive"><thead><tr><th>${t("Field_FullName")}</th><th>${t("Field_Phone")}</th><th>${t("Profile_Reports")}</th><th>${t("Admin_CreatedAt")}</th><th>${t("Panel_Col_Status")}</th><th class="text-end">${t("Common_Actions")}</th></tr></thead><tbody>
        ${us.map(u => `<tr><td class="td-main"><div class="d-flex gap-2 align-items-center">${UI.avatar(u.name)}<div><div class="fw-bold">${esc(u.name)}</div><div class="small text-muted">${esc(u.email)}</div></div></div></td><td data-label="${t("Field_Phone")}" class="small">${esc(u.phone || "–")}</td><td data-label="${t("Profile_Reports")}">${D().incidents.filter(i => i.citizenId === u.id).length}</td><td data-label="${t("Admin_CreatedAt")}" class="small text-muted">${UI.fmtDate(u.createdAt)}</td><td data-label="${t("Panel_Col_Status")}">${activeBadge(u.active)}</td><td>${userActions(u)}</td></tr>`).join("") || `<tr><td colspan="6">${UI.empty("bi-search", t("Explore_EmptyTitle"), t("Admin_NoCitizenMatch"))}</td></tr>`}
        </tbody></table></div>`;
    },
    mount() {
      const q = document.getElementById("cq");
      q.oninput = e => { CQ.q = e.target.value; const pos = e.target.selectionStart; UI.rerender(); const n = document.getElementById("cq"); n.focus(); n.setSelectionRange(pos, pos); };
      bindUserActions();
    }
  });

  // ---------- Categories ----------
  const TONES = ["blue", "coral", "sun", "mint", "violet"];
  const openCatForm = c => {
    const m = UI.modal(c ? t("Admin_EditCategory") : t("Admin_NewCategory"), `<form novalidate><div class="row g-3">
      <div class="col-sm-6"><label class="form-label" for="kTr">${t("Admin_NameTr")}</label><input class="form-control" id="kTr" maxlength="80" value="${esc(c?.tr || "")}"><div class="invalid-msg">${t("Validation_Required")}</div></div>
      <div class="col-sm-6"><label class="form-label" for="kEn">${t("Admin_NameEn")}</label><input class="form-control" id="kEn" maxlength="80" value="${esc(c?.en || "")}"><div class="invalid-msg">${t("Validation_Required")}</div></div>
      <div class="col-sm-6"><label class="form-label" for="kIc">${t("Admin_Icon")}</label><input class="form-control font-monospace" id="kIc" value="${esc(c?.icon || "bi-tag")}"><div class="small text-muted mt-1">Bootstrap Icons</div></div>
      <div class="col-sm-6"><div class="form-label">${t("Admin_Tone")}</div><div class="d-flex gap-2" id="kTones">${TONES.map(x => `<button type="button" class="btn btn-icon vivid-${x} ${(c?.tone || "blue") === x ? "border border-3 border-dark" : ""}" data-tone="${x}" aria-label="${x}"></button>`).join("")}</div></div>
      <div class="col-12"><label class="form-label" for="kDef">${t("Admin_DefaultInst")}</label><select class="form-select" id="kDef"><option value="">${t("Admin_NoDefault")}</option>${D().institutions.filter(i => i.active).map(i => `<option value="${i.id}" ${c && c.defaultInstitutionId === i.id ? "selected" : ""}>${esc(i.name)}</option>`).join("")}</select><div class="small text-muted mt-1">${t("Admin_DefaultInstHint")}</div></div>
      <div class="col-12"><div class="form-label">${t("Admin_Preview")}</div><div id="kPrev" class="d-inline-flex"></div></div></div></form>`,
      `<button class="btn btn-outline-dark" data-bs-dismiss="modal">${t("Common_Cancel")}</button><button class="btn btn-primary" id="kSave">${t("Common_Save")}</button>`, "lg");
    let tone = c?.tone || "blue";
    const prev = () => { m.querySelector("#kPrev").innerHTML = `<span class="cat-opt" style="min-height:auto;width:200px">${UI.catChip({ tone, icon: m.querySelector("#kIc").value })}<span>${esc((UI.S.lang === "en" ? m.querySelector("#kEn").value : m.querySelector("#kTr").value) || "…")}</span></span>`; };
    m.querySelectorAll("[data-tone]").forEach(b => b.onclick = () => { tone = b.dataset.tone; m.querySelectorAll("[data-tone]").forEach(x => x.classList.toggle("border", x === b)); m.querySelectorAll("[data-tone]").forEach(x => { x.classList.toggle("border-3", x === b); x.classList.toggle("border-dark", x === b); }); prev(); });
    ["kTr", "kEn", "kIc"].forEach(id => m.querySelector("#" + id).oninput = prev); prev();
    m.querySelector("#kSave").onclick = () => {
      let ok = UI.setInvalid(m.querySelector("#kTr"), !m.querySelector("#kTr").value.trim());
      ok = UI.setInvalid(m.querySelector("#kEn"), !m.querySelector("#kEn").value.trim()) && ok;
      if (!ok) return;
      const v = { tr: m.querySelector("#kTr").value.trim(), en: m.querySelector("#kEn").value.trim(), icon: m.querySelector("#kIc").value.trim() || "bi-tag", tone, defaultInstitutionId: m.querySelector("#kDef").value ? Number(m.querySelector("#kDef").value) : null };
      if (c) Object.assign(c, v); else D().categories.push(Object.assign({ id: D().nextIds.category++, sort: D().categories.length + 1, active: true }, v));
      UI.closeModal(); UI.toast(t("Common_Saved")); UI.rerender();
    };
  };
  UI.route("admin-categories", {
    roles: ADMIN, layout: "panel", title: () => t("Panel_Categories"),
    render() {
      const cs = D().categories.slice().sort((a, b) => a.sort - b.sort);
      return head(t("Panel_Management"), t("Panel_Categories"), `<button class="btn btn-primary" id="newCat"><i class="bi bi-plus-lg"></i>${t("Admin_NewCategory")}</button>`) + `
        <div class="ui-card overflow-hidden"><table class="ui-table responsive"><thead><tr><th style="width:90px">${t("Admin_Order")}</th><th>${t("Admin_NameTr")}</th><th>${t("Admin_NameEn")}</th><th>${t("Admin_DefaultInstShort")}</th><th>${t("Admin_UsedIn")}</th><th>${t("Panel_Col_Status")}</th><th class="text-end">${t("Common_Actions")}</th></tr></thead><tbody>
        ${cs.map((c, i) => `<tr style="${c.active ? "" : "opacity:.55"}"><td data-label="${t("Admin_Order")}"><div class="d-flex gap-1"><button class="btn btn-sm btn-outline-dark px-2" data-up="${c.id}" ${i === 0 ? "disabled" : ""} aria-label="${t("Admin_MoveUp")}"><i class="bi bi-arrow-up"></i></button><button class="btn btn-sm btn-outline-dark px-2" data-down="${c.id}" ${i === cs.length - 1 ? "disabled" : ""} aria-label="${t("Admin_MoveDown")}"><i class="bi bi-arrow-down"></i></button></div></td>
          <td class="td-main"><div class="d-flex gap-2 align-items-center">${UI.catChip(c)}<span class="fw-bold">${esc(c.tr)}</span></div></td><td data-label="${t("Admin_NameEn")}">${esc(c.en)}</td>
          <td data-label="${t("Admin_DefaultInstShort")}" class="small">${c.defaultInstitutionId ? `<span class="d-inline-flex align-items-center gap-2">${UI.instLogo(UI.inst(c.defaultInstitutionId), 26)}<span class="fw-semibold">${esc(UI.instName(c.defaultInstitutionId))}</span></span>` : `<span class="text-muted">${t("Admin_NoDefault")}</span>`}</td>
          <td data-label="${t("Admin_UsedIn")}">${D().incidents.filter(x => x.categoryId === c.id).length}</td><td data-label="${t("Panel_Col_Status")}">${activeBadge(c.active)}</td>
          <td><div class="d-flex gap-1 justify-content-end align-items-center"><button class="btn btn-sm btn-outline-dark" data-kedit="${c.id}" aria-label="${t("Common_Edit")}"><i class="bi bi-pencil"></i></button><div class="form-check form-switch m-0 ms-1"><input class="form-check-input" type="checkbox" role="switch" data-kact="${c.id}" ${c.active ? "checked" : ""} aria-label="${t("Common_Active")}"></div></div></td></tr>`).join("")}
        </tbody></table></div>`;
    },
    mount() {
      document.getElementById("newCat").onclick = () => openCatForm(null);
      const cs = () => D().categories.slice().sort((a, b) => a.sort - b.sort);
      const move = (id, dir) => { const l = cs(); const i = l.findIndex(c => c.id === id); const j = i + dir; [l[i].sort, l[j].sort] = [l[j].sort, l[i].sort]; UI.rerender(); };
      document.querySelectorAll("[data-up]").forEach(b => b.onclick = () => move(Number(b.dataset.up), -1));
      document.querySelectorAll("[data-down]").forEach(b => b.onclick = () => move(Number(b.dataset.down), 1));
      document.querySelectorAll("[data-kedit]").forEach(b => b.onclick = () => openCatForm(UI.cat(Number(b.dataset.kedit))));
      document.querySelectorAll("[data-kact]").forEach(sw => sw.onchange = () => { UI.cat(Number(sw.dataset.kact)).active = sw.checked; UI.toast(sw.checked ? t("Admin_Activated") : t("Admin_Deactivated"), "info"); UI.rerender(); });
    }
  });

  // ---------- Routing rules ----------
  const RF = S.view.ruleFilter = { inst: "", cat: "", dist: "", road: "" };
  UI.route("admin-rules", {
    roles: ADMIN, layout: "panel", title: () => t("Panel_Rules"),
    render() {
      let rs = D().rules.slice();
      if (RF.inst) rs = rs.filter(r => r.institutionId === Number(RF.inst));
      if (RF.cat) rs = rs.filter(r => r.categoryId === Number(RF.cat));
      if (RF.dist === "all") rs = rs.filter(r => r.districtId === null); else if (RF.dist) rs = rs.filter(r => r.districtId === Number(RF.dist));
      if (RF.road === "any") rs = rs.filter(r => !r.roadClass); else if (RF.road) rs = rs.filter(r => r.roadClass === RF.road);
      rs.sort((a, b) => a.institutionId - b.institutionId || (a.districtId || 0) - (b.districtId || 0));
      return head(t("Panel_Management"), t("Panel_Rules"), `<button class="btn btn-primary" id="newRule"><i class="bi bi-plus-lg"></i>${t("Admin_BulkAddRules")}</button>`) + `
        <div class="p-3 rounded-4 tone-violet small mb-3 d-flex gap-2"><i class="bi bi-signpost-split"></i><div>${t("Admin_RulesInfo")}</div></div>
        <div class="ui-card filter-bar">
          <select class="form-select" id="rfI" aria-label="${t("Admin_Institution")}"><option value="">${t("Admin_AllInstitutions")}</option>${D().institutions.map(i => `<option value="${i.id}" ${RF.inst == i.id ? "selected" : ""}>${esc(i.name)}</option>`).join("")}</select>
          <select class="form-select" id="rfC" aria-label="${t("Field_Category")}"><option value="">${t("Explore_AllCategories")}</option>${D().categories.map(c => `<option value="${c.id}" ${RF.cat == c.id ? "selected" : ""}>${esc(UI.catName(c))}</option>`).join("")}</select>
          <select class="form-select" id="rfD" aria-label="${t("Admin_Region")}"><option value="">${t("Explore_AllDistricts")}</option><option value="all" ${RF.dist === "all" ? "selected" : ""}>Manisa (${t("Admin_WholeCity")})</option>${D().districts.map(d => `<option value="${d.id}" ${RF.dist == d.id ? "selected" : ""}>${esc(d.name)}</option>`).join("")}</select>
          <select class="form-select" id="rfR" aria-label="${t("Field_RoadClass")}"><option value="">${t("Admin_AllRoadClasses")}</option><option value="any" ${RF.road === "any" ? "selected" : ""}>${t("Admin_RoadGeneralOnly")}</option>${UI.ROAD_CLASSES.map(rc => `<option value="${rc}" ${RF.road === rc ? "selected" : ""}>${t("RoadClass_" + rc)}</option>`).join("")}</select>
          <span class="small text-muted ms-auto">${t("Admin_RuleCount", { n: rs.length })}</span></div>
        <div class="ui-card overflow-hidden"><table class="ui-table responsive"><thead><tr><th>${t("Field_Category")}</th><th>${t("Admin_Region")}</th><th>${t("Field_RoadClass")}</th><th>${t("Admin_Institution")}</th><th>${t("Panel_Col_Date")}</th><th></th></tr></thead><tbody>${ruleRows(rs, true)}</tbody></table></div>`;
    },
    mount() {
      document.getElementById("newRule").onclick = () => openRuleForm(null);
      [["rfI", "inst"], ["rfC", "cat"], ["rfD", "dist"], ["rfR", "road"]].forEach(([id, k]) => document.getElementById(id).onchange = e => { RF[k] = e.target.value; UI.rerender(); });
      bindRuleDelete();
    }
  });

  // ---------- Contact messages ----------
  UI.route("admin-messages", {
    roles: ADMIN, layout: "panel", title: () => t("Panel_ContactMessages"),
    render() {
      const ms = D().contactMessages.slice().sort((a, b) => b.at.localeCompare(a.at));
      return head(t("Panel_Communication"), t("Panel_ContactMessages")) + (ms.length ? `<div class="ui-card overflow-hidden"><table class="ui-table responsive"><thead><tr><th>${t("Field_Subject")}</th><th>${t("Admin_Sender")}</th><th>${t("Panel_Col_Date")}</th><th>${t("Panel_Col_Status")}</th></tr></thead><tbody>
        ${ms.map(m => `<tr class="clickable ${m.isRead ? "" : "unread"}" data-cm="${m.id}" tabindex="0"><td class="td-main"><div class="${m.isRead ? "fw-semibold" : "fw-bold"}">${esc(m.subject)}</div><div class="small text-muted text-truncate" style="max-width:380px">${esc(m.body)}</div></td><td data-label="${t("Admin_Sender")}" class="small">${esc(m.name)}<div class="text-muted">${esc(m.email)}</div></td><td data-label="${t("Panel_Col_Date")}" class="small text-muted">${UI.relTime(m.at)}</td><td data-label="${t("Panel_Col_Status")}">${m.isRead ? `<span class="badge-pill" style="background:#EEECE6;color:#667085">${t("Admin_Read")}</span>` : `<span class="badge-pill tone-blue"><i class="bi bi-envelope"></i>${t("Admin_Unread")}</span>`}</td></tr>`).join("")}
        </tbody></table></div>` : `<div class="ui-card">${UI.empty("bi-envelope-open", t("Admin_NoMessages"), t("Admin_NoMessagesText"))}</div>`);
    },
    mount() {
      document.querySelectorAll("[data-cm]").forEach(r => { const open = () => {
        const m = D().contactMessages.find(x => x.id === Number(r.dataset.cm)); m.isRead = true;
        UI.modal(esc(m.subject), `<div class="d-flex gap-2 align-items-center mb-3">${UI.avatar(m.name)}<div><div class="fw-bold small">${esc(m.name)}</div><div class="small text-muted">${esc(m.email)} · ${UI.fmtDate(m.at, true)}</div></div></div><p style="white-space:pre-wrap;line-height:1.6" class="mb-0">${esc(m.body)}</p>`, `<button class="btn btn-primary" data-bs-dismiss="modal">${t("Common_Close")}</button>`, "");
        UI.render(true);
      }; r.onclick = open; r.onkeydown = e => { if (e.key === "Enter") open(); }; });
    }
  });
})();
