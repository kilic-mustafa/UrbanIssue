/* UrbanIssue demo — citizen screens and shared detail parts */
(function () {
  const UI = window.UI, S = UI.S, t = UI.t, esc = UI.esc;
  const ALL = ["Citizen", "InstitutionUser", "SuperAdmin"];

  // ================= Shared detail parts =================
  UI.baHeader = (inc, backRoute, overlay) => {
    const before = inc.photos.filter(p => p.type === "Before");
    const after = inc.photos.filter(p => p.type === "After");
    // each panel counts its own photos, and only when it has more than one
    // with several photos in a panel, arrows switch between them without opening the viewer
    const arrows = n => n > 1 ? `<button type="button" class="ba-nav prev" data-ba-step="-1" aria-label="${t("Common_Back")}"><i class="bi bi-chevron-left"></i></button><button type="button" class="ba-nav next" data-ba-step="1" aria-label="${t("Common_Next")}"><i class="bi bi-chevron-right"></i></button>` : "";
    const counter = n => n > 1 ? `<span class="ba-counter" aria-label="${n}"><i class="bi bi-images"></i></span>` : "";
    return `<div class="ba-header" id="baHeader">
      <div class="ba-panel" data-ba="0" data-ba-group="before" role="button" tabindex="0" aria-label="${t("Detail_OpenPhoto")}"><span class="ba-label">${t("Detail_Before")}</span><div class="ba-photo">${UI.photo(before[0], { alt: t("Detail_Before") })}</div>${arrows(before.length)}${counter(before.length)}</div>
      ${after.length ? `<div class="ba-panel" data-ba="${before.length}" data-ba-group="after" role="button" tabindex="0" aria-label="${t("Detail_OpenPhoto")}"><span class="ba-label">${t("Detail_After")}</span><div class="ba-photo">${UI.photo(after[0], { alt: t("Detail_After") })}</div>${arrows(after.length)}${counter(after.length)}</div>`
        : `<div class="ba-panel" style="cursor:default"><span class="ba-label">${t("Detail_After")}</span><div class="ba-wait"><i class="bi bi-camera"></i>${t("Detail_AfterWaiting")}</div></div>`}
      ${overlay || ""}
    </div>`;
  };
  UI.mountBA = inc => {
    const photos = inc.photos.filter(p => p.type === "Before").concat(inc.photos.filter(p => p.type === "After"));
    const labels = photos.map(p => p.type === "After" ? t("Detail_After") : t("Detail_Before"));
    document.querySelectorAll("[data-ba]").forEach(el => {
      const group = photos.filter(p => p.type === (el.dataset.baGroup === "after" ? "After" : "Before"));
      const offset = Number(el.dataset.ba);
      let idx = 0;
      el.querySelectorAll("[data-ba-step]").forEach(b => b.onclick = e => {
        e.stopPropagation();
        idx = (idx + Number(b.dataset.baStep) + group.length) % group.length;
        el.querySelector(".ba-photo").innerHTML = UI.photo(group[idx], { alt: labels[offset] });
        el.dataset.ba = offset + idx;
      });
      const open = () => UI.viewer(photos, Number(el.dataset.ba), labels);
      el.onclick = open;
      el.onkeydown = e => { if (e.key === "Enter" || e.key === " ") { e.preventDefault(); open(); } };
    });
  };
  UI.summaryLine = (inc, bare) => {
    const c = UI.cat(inc.categoryId);
    const tone = UI.STATUS_TONE[inc.status];
    const line = `<div class="summary-line">
      <span class="icon-circle lg vivid-${tone}"><i class="bi ${c.icon}"></i></span>
      <div class="flex-grow-1 min-w-0"><div class="d-flex gap-2 align-items-center flex-wrap">${UI.statusBadge(inc.status)}<span class="track-no">${UI.track(inc.id)}</span>${!inc.isPublic ? `<span class="badge-pill tone-violet"><i class="bi bi-lock-fill"></i>${t("Visibility_Private")}</span>` : ""}</div>
      <div class="h5 fw-bold mb-0 mt-1">${esc(UI.catName(c))}</div><div class="small text-muted"><i class="bi bi-calendar3 me-1"></i>${UI.fmtDate(inc.createdAt, true)}</div></div>
    </div>`;
    return bare ? line : `<div class="ui-card ui-card-pad">${line}</div>`;
  };
  // Detail tabs (citizen details and public details): one topic at a time. tabs = [[key, icon, label, count?]]
  UI.detailTabs = (tabs, active) => `<div class="seg detail-tabs" role="tablist">${tabs.map(([k, ic, label, n]) => `<button type="button" role="tab" data-dtab="${k}" aria-selected="${k === active}" class="${k === active ? "active" : ""}"><i class="bi ${ic}"></i>${label}${n ? `<span class="n">${n}</span>` : ""}</button>`).join("")}</div>`;
  UI.mountDetailTabs = (incId, defaultTab, onShow) => {
    const V = S.view.dtab = S.view.dtab && S.view.dtab.id === incId ? S.view.dtab : { id: incId, tab: defaultTab };
    const show = k => {
      V.tab = k;
      document.querySelectorAll("[data-dpanel]").forEach(p => { p.hidden = p.dataset.dpanel !== k; });
      document.querySelectorAll("[data-dtab]").forEach(b => { const on = b.dataset.dtab === k; b.classList.toggle("active", on); b.setAttribute("aria-selected", on); });
      if (onShow) onShow(k);
    };
    document.querySelectorAll("[data-dtab]").forEach(b => { b.onclick = () => show(b.dataset.dtab); });
    show(document.querySelector('[data-dpanel="' + V.tab + '"]') ? V.tab : defaultTab);
    return show;
  };
  // ---- the detail pages (own and public share one layout): the photos as before, a short summary, the actions, then the tabs ----
  UI.supportLine = inc => inc.isPublic ? UI.voteBtn(inc, true) : "";
  /** "Send message" on the own page (the conversation lives on the Messages page); only while there is somebody to write to or something to read */
  UI.messageBtn = inc => inc.institutionId && (["New", "UnderReview", "InProgress"].includes(inc.status) || inc.messages.length)
    ? `<a href="#messages-${inc.id}" class="btn btn-primary btn-lg"><i class="bi bi-chat-dots-fill me-2"></i>${t("Detail_SendMessage")}</a>` : "";
  /** the support count as information (not clickable), shown in the info line of both detail pages */
  UI.supportInfo = inc => inc.isPublic ? `<span class="line-count" title="${esc(t("Detail_Support"))}" aria-label="${t("Detail_Support")}: ${UI.supportCount(inc)}"><i class="bi ${inc.status === "Solved" || inc.status === "Rejected" ? "bi-lock-fill" : "bi-arrow-up-circle"}"></i>${UI.supportCount(inc)}</span>` : "";
  /** info line (number | status | support count), then the photos; the public page puts its actions right under the photos (UI.detailBar) */
  UI.detailTop = (inc, backRoute) => {
    const c = UI.cat(inc.categoryId);
    return `<div class="detail-top pt-3">
      <div class="detail-line">
        <span class="dl"><span class="dl-k">${t("Detail_LabelNumber")}:</span><span class="track-no">${UI.track(inc.id)}</span></span>
        <span class="dl-sep" aria-hidden="true">|</span>
        <span class="dl">${UI.statusBadge(inc.status)}${!inc.isPublic ? `<span class="badge-pill tone-violet"><i class="bi bi-lock-fill"></i>${t("Visibility_Private")}</span>` : ""}</span>
        ${inc.isPublic ? `<span class="dl-sep" aria-hidden="true">|</span>${UI.supportInfo(inc)}` : ""}
        <h1 class="visually-hidden">${esc(UI.catName(c))}</h1>
      </div>
      <div class="detail-photos">${UI.baHeader(inc, backRoute)}</div>
    </div>`;
  };
  /** own page: "view in Explore" under the message button */
  UI.publicBtn = inc => inc.isPublic ? `<a href="#explore-${inc.id}" class="btn btn-explore btn-lg"><i class="bi bi-compass me-2"></i>${t("Detail_ViewPublic")}</a>` : "";
  /** own page: plain buttons at the end of the body, stacked, not sticky */
  UI.detailStack = buttons => buttons ? `<div class="detail-stack">${buttons}</div>` : "";
  /** public page: the main row (support, share) right under the photos; the owner's "go to my report" is a plain button after it (UI.detailStack) */
  UI.detailBar = actions => actions ? `<div class="detail-bar"><div class="detail-actions">${actions}</div></div>` : "";
  UI.commentsPanel = inc => {
    const me = S.user;
    const canInteract = me && me.role === "Citizen";
    return `<div class="ui-card ui-card-pad">
      ${inc.comments.length ? inc.comments.map(cm => { const cu = UI.user(cm.userId); const mine = me && me.id === cm.userId; return `<div class="comment">${UI.avatar(cu.name)}<div class="flex-grow-1"><div class="d-flex justify-content-between gap-2"><span class="fw-bold small">${esc(UI.shortName(cu.name))}${cm.userId === inc.citizenId ? ` <span class="badge-pill tone-blue ms-1" style="font-size:10px;padding:.1rem .45rem">${t("Detail_Owner")}</span>` : ""}</span><span class="small text-muted">${UI.relTime(cm.at)}</span></div><div class="mt-1">${esc(cm.body)}</div>${mine ? `<button class="btn btn-link p-0 small text-danger mt-1" data-del-comment="${cm.id}"><i class="bi bi-trash3 me-1"></i>${t("Common_Delete")}</button>` : ""}</div></div>`; }).join("") : `<div class="chat-empty">${t("Detail_NoComments")}</div>`}
      ${canInteract ? `<form id="cmForm" class="mt-3 d-flex gap-2"><label class="visually-hidden" for="cmBody">${t("Detail_WriteComment")}</label><input class="form-control" id="cmBody" maxlength="500" placeholder="${t("Detail_WriteComment")}"><button class="btn btn-primary"><i class="bi bi-send-fill"></i></button></form>`
        : `<div class="mt-3 p-3 rounded-4 tone-blue small d-flex justify-content-between align-items-center gap-2 flex-wrap"><span><i class="bi bi-lock me-1"></i>${me ? t("Detail_CitizensOnly") : t("Detail_LoginToComment")}</span>${!me ? `<a href="#login" class="fw-bold">${t("Nav_Login")} →</a>` : ""}</div>`}
    </div>`;
  };
  /** tabs and their panels; a private incident has no comments tab (nobody else can see it) */
  UI.detailBody = (inc, showNotes) => {
    const tab = S.view.dtab && S.view.dtab.id === inc.id ? S.view.dtab.tab : "overview";
    const tabs = [["overview", "bi-card-text", t("Detail_TabOverview")]];
    if (inc.isPublic) tabs.push(["comments", "bi-chat-quote", t("Detail_Comments"), inc.comments.length]);
    tabs.push(["history", "bi-clock-history", t("Detail_Timeline")]);
    return `<div class="mt-3">${UI.detailTabs(tabs, tab)}</div>
      <div class="mt-3" data-dpanel="overview"><div class="ui-card overflow-hidden">
        <div class="ov-row"><div class="ov-label">${t("Detail_Owner")}</div><div class="fw-bold d-inline-flex align-items-center gap-2">${UI.avatar(UI.user(inc.citizenId).name)}${esc(UI.shortName(UI.user(inc.citizenId).name))}</div></div>
        <div class="ov-row"><div class="ov-label">${t("Field_Description")}</div><p class="mb-0" style="font-size:1.05rem;line-height:1.6">${esc(inc.description)}</p></div>
        <div class="ov-row"><div class="ov-label">${t("Field_Location")}</div><div class="map border-0 rounded-3" id="dMap"></div><div class="small mt-2"><i class="bi bi-geo-alt-fill me-1" style="color:var(--ui-coral)"></i>${esc(inc.address)}</div></div>
        <div class="ov-row"><div class="ov-label">${t("Field_Category")}</div><div class="fw-bold"><i class="bi ${UI.cat(inc.categoryId).icon} me-2"></i>${esc(UI.catName(UI.cat(inc.categoryId)))}</div></div>
        <div class="ov-row"><div class="ov-label">${t("Wizard_ResponsibleInst")}</div><div class="fw-bold">${inc.institutionId ? `<span class="d-inline-flex align-items-center gap-2">${UI.instLogo(UI.inst(inc.institutionId), 26)}${esc(UI.instName(inc.institutionId))}</span>` : `<span class="text-muted"><i class="bi bi-hourglass-split me-1"></i>${t("Wizard_NoRule")}</span>`}</div></div>
      </div></div>
      ${inc.isPublic ? `<div class="mt-3" data-dpanel="comments" hidden>${UI.commentsPanel(inc)}</div>` : ""}
      <div class="mt-3" data-dpanel="history" hidden><div class="ui-card ui-card-pad">${UI.timeline(inc, showNotes)}</div></div>`;
  };
  UI.mountDetail = inc => {
    UI.mountBA(inc);
    const map = UI.makeMap(document.getElementById("dMap"), { static: true, lat: inc.lat, lng: inc.lng, zoom: 15 });
    L.marker([inc.lat, inc.lng], { icon: UI.pinIcon(UI.STATUS_TONE[inc.status], UI.cat(inc.categoryId).icon, true), interactive: false }).addTo(map);
    UI.mountDetailTabs(inc.id, "overview", k => { if (k === "overview") { map.invalidateSize(); map.setView([inc.lat, inc.lng], 15); } });
    document.querySelectorAll("[data-share]").forEach(b => b.onclick = () => UI.share(inc));
    const f = document.getElementById("cmForm");
    if (f) f.onsubmit = e => { e.preventDefault(); const v = document.getElementById("cmBody").value.trim(); if (!v) return; UI.addComment(inc, v); UI.toast(t("Detail_CommentAdded")); UI.rerender(); };
    document.querySelectorAll("[data-del-comment]").forEach(b => b.onclick = async () => {
      if (!(await UI.confirm(t("Detail_DeleteCommentQ"), t("Common_Delete"), true))) return;
      inc.comments = inc.comments.filter(c => String(c.id) !== b.dataset.delComment); UI.toast(t("Detail_CommentDeleted"), "info"); UI.rerender();
    });
  };
  const actor = h => {
    const u = UI.user(h.userId);
    if (!u) return "";
    if (u.role === "InstitutionUser") return UI.instName(u.institutionId);
    if (u.role === "SuperAdmin") return t("Role_SuperAdmin");
    return UI.shortName(u.name);
  };
  UI.timeline = (inc, showNotes) => {
    const first = inc.history.find(h => h.type === "Transferred");
    const initialInst = first ? first.from : inc.institutionId;
    const items = inc.history.slice().reverse().map((h, idx) => {
      let tone, icon, title, sub = "";
      if (h.type === "Created") {
        tone = "blue"; icon = "bi-send-fill"; title = t("History_Created");
        sub = initialInst ? t("History_RoutedTo", { inst: esc(UI.instName(initialInst)) }) + (inc.routedVia === "default" ? ` · ${t("History_ViaDefault")}` : "") : t("History_Unrouted");
      } else if (h.type === "Transferred") {
        tone = "sun"; icon = "bi-arrow-left-right";
        title = h.from ? t("History_Transferred") : t("History_AdminAssigned");
        sub = h.from ? `${esc(UI.instName(h.from))} → <b>${esc(UI.instName(h.to))}</b>` : `<b>${esc(UI.instName(h.to))}</b>`;
      } else {
        tone = UI.STATUS_TONE[h.newStatus]; icon = UI.STATUS_ICON[h.newStatus];
        title = (h.oldStatus === "Solved" || h.oldStatus === "Rejected") && h.newStatus === "InProgress" ? t("History_Reopened") : t("History_StatusTo", { status: t("Status_" + h.newStatus) });
        if (h.newStatus === "UnderReview" && !h.note) sub = t("History_UnderReviewAuto");
      }
      const note = showNotes && h.note ? `<div class="tl-note"><i class="bi bi-chat-left-quote me-1 text-muted"></i>${esc(h.note)}</div>` : "";
      return `<li><span class="tl-dot ${idx === 0 ? "vivid-" + tone : "tone-" + tone}"><i class="bi ${icon}"></i></span>
        <div class="tl-title">${title}</div>${sub ? `<div class="small text-muted">${sub}</div>` : ""}
        <div class="tl-time">${UI.fmtDate(h.at, true)}${h.type !== "Created" ? " · " + esc(actor(h)) : ""}</div>${note}</li>`;
    });
    return `<ul class="timeline">${items.join("")}</ul>`;
  };
  UI.chat = (inc, perspective) => {
    if (!inc.messages.length) return `<div class="chat-empty"><i class="bi bi-chat-dots d-block fs-3 mb-1"></i>${t("Chat_Empty")}</div>`;
    return inc.messages.map(m => {
      const mine = perspective === "inst" ? m.fromInst : !m.fromInst;
      const sender = UI.user(m.senderId);
      const who = m.fromInst ? (sender ? UI.instName(sender.institutionId) : t("Role_InstitutionUser")) : (sender ? (perspective === "inst" ? sender.name : t("Chat_You")) : "");
      return `<div class="bubble ${mine ? "me" : "them"}"><div class="who">${esc(mine ? t("Chat_You") : who)}</div>${esc(m.body)}<div class="at">${UI.fmtDate(m.at, true)}</div></div>`;
    }).join("");
  };
  UI.celebrateSVG = size => `<svg width="${size}" height="${size}" viewBox="0 0 120 120" aria-hidden="true">
      <circle cx="60" cy="62" r="40" fill="#12B886"/><circle cx="60" cy="62" r="40" fill="none" stroke="#DDF7EE" stroke-width="8" opacity=".6"/>
      <path d="M42 63 L55 76 L80 49" stroke="#fff" stroke-width="9" fill="none" stroke-linecap="round" stroke-linejoin="round"/>
      <rect x="14" y="20" width="10" height="10" rx="2" fill="#FFC531" transform="rotate(20 19 25)"/><circle cx="102" cy="26" r="6" fill="#FF5C4D"/>
      <rect x="96" y="88" width="9" height="9" rx="2" fill="#7C5CFF" transform="rotate(-25 100 92)"/><circle cx="16" cy="92" r="5" fill="#2F6BFF"/>
      <path d="M86 10 l4 8 l-8 0z" fill="#2F6BFF"/><path d="M30 108 q6 -8 12 0" stroke="#FFC531" stroke-width="4" fill="none" stroke-linecap="round"/>
      <circle cx="60" cy="8" r="4" fill="#FFC531"/><circle cx="110" cy="60" r="3.5" fill="#12B886"/><circle cx="6" cy="58" r="3.5" fill="#FF5C4D"/></svg>`;
  UI.starsHTML = (val, readonly) => `<div class="stars ${readonly ? "readonly" : ""}" role="${readonly ? "img" : "radiogroup"}" aria-label="${t("Feedback_Rating")}: ${val || 0}/5">${[1, 2, 3, 4, 5].map(i => `<button type="button" data-star="${i}" class="${i <= (val || 0) ? "on" : ""}" ${readonly ? "tabindex='-1'" : ""} aria-label="${i}"><i class="bi bi-star-fill"></i></button>`).join("")}</div>`;

  // ================= My issues =================
  const MY = S.view.my = { status: "all" };
  UI.route("issues", {
    roles: ["Citizen"], title: () => t("Nav_MyIssues"),
    render() {
      const mine = S.db.incidents.filter(i => i.citizenId === S.user.id).sort((a, b) => b.createdAt.localeCompare(a.createdAt));
      const keys = ["all", "New", "UnderReview", "InProgress", "Solved", "Rejected"];
      const cnt = k => k === "all" ? mine.length : mine.filter(i => i.status === k).length;
      const list = MY.status === "all" ? mine : mine.filter(i => i.status === MY.status);
      const open = mine.filter(i => UI.isOpen(i.status)).length;
      return `<div class="container">
        <div class="page-head d-flex flex-wrap justify-content-between align-items-end gap-3">
          <div><span class="small-caps">${t("My_Eyebrow", { name: esc(S.user.name.split(" ")[0]) })}</span><h1 class="mt-2">${t("Nav_MyIssues")}</h1><p class="text-muted mb-0 mt-1">${t("My_Lead", { open, total: mine.length })}</p></div></div>
        <div class="seg mb-3">${keys.map(k => `<button data-f="${k}" class="${MY.status === k ? "active" : ""}">${k === "all" ? t("Common_All") : t("Status_" + k)}<span class="n">${cnt(k)}</span></button>`).join("")}</div>
        ${list.length ? `<div class="ui-card">${list.map((inc, i) => {
          const c = UI.cat(inc.categoryId);
          return `<a href="#issue-${inc.id}" class="issue-row ${i ? "border-top" : ""}">
            <div class="thumb">${UI.cover(inc)}</div>
            <div class="grow"><div class="d-flex gap-2 align-items-center mb-1 flex-wrap">${UI.statusBadge(inc.status)}<span class="track-no small">${UI.track(inc.id)}</span>${!inc.isPublic ? `<i class="bi bi-lock-fill small" style="color:var(--ui-violet-ink)" title="${t("Visibility_Private")}"></i>` : ""}</div>
              <div class="title">${esc(inc.description)}</div>
              <div class="small text-muted d-flex flex-wrap gap-x-3 gap-2 mt-1"><span><i class="bi ${c.icon} me-1"></i>${esc(UI.catName(c))}</span><span><i class="bi bi-buildings me-1"></i>${esc(UI.instName(inc.institutionId))}</span><span><i class="bi bi-clock me-1"></i>${UI.relTime(inc.updatedAt)}</span></div></div>
            <i class="bi bi-chevron-right text-muted d-none d-sm-block"></i></a>`;
        }).join("")}</div>
        <div class="text-center small text-muted mt-3">${t("Common_PageInfo", { from: 1, to: list.length, total: list.length })}</div>`
        : `<div class="ui-card">${UI.empty("bi-inbox", MY.status === "all" ? t("My_EmptyTitle") : t("My_EmptyFilterTitle"), MY.status === "all" ? t("My_EmptyText") : t("My_EmptyFilterText"), MY.status === "all" ? `<a href="#report" class="btn btn-primary"><i class="bi bi-camera-fill"></i>${t("Home_CtaReport")}</a>` : "")}</div>`}
      </div>`;
    },
    mount() { document.querySelectorAll("[data-f]").forEach(b => b.onclick = () => { MY.status = b.dataset.f; UI.rerender(); }); }
  });

  // ================= Report an issue (5-step wizard) =================
  // Demo only: the pin starts ~35 m from open issue #1050 (potholes), so the duplicate hint of step 4 can be tried at once
  const newWiz = () => ({ step: 1, photos: [], lat: 38.6096, lng: 27.4294, districtId: 15, roadClass: "local", roadAuto: true, address: "", categoryId: null, description: "", isPublic: true, outside: false });
  const STEP_KEYS = ["Photo", "Details", "Location", "Category", "Confirm"];
  UI.route("report", {
    roles: ["Citizen"], title: () => t("Wizard_Title"),
    render() {
      const W = S.view.wiz = S.view.wiz || newWiz();
      if (!W.address) { const d = UI.district(W.districtId), r = UI.roadAt(W.lat, W.lng); W.roadClass = r.cls; W.address = UI.fakeAddress(W.lat, W.lng, d, r); }
      return `<div class="container"><div class="wizard">
        <div class="wiz-top">
          <div class="d-flex align-items-center gap-2 mb-2">
            <button class="btn btn-icon btn-outline-dark" id="wBack" aria-label="${t("Common_Back")}"><i class="bi bi-arrow-left"></i></button>
            <div class="flex-grow-1"><div class="small text-muted fw-semibold">${t("Wizard_StepOf", { n: `<span id="wN">${W.step}</span>`, total: 5 })}</div><div class="fw-bold" id="wTitle"></div></div>
            <a href="#issues" class="btn btn-sm btn-outline-dark">${t("Common_Cancel")}</a>
          </div>
          <div class="wiz-progress"><div id="wBar"></div></div>
          <div class="wiz-steps d-none d-sm-flex">${STEP_KEYS.map((k, i) => `<span data-sl="${i + 1}"><i class="bi bi-circle-fill" style="font-size:6px"></i>${t("Wizard_Step_" + k)}</span>`).join("")}</div>
        </div>
        <form id="wForm" novalidate>
          <!-- 1 Photo -->
          <section class="wiz-step" data-step="1">
            <h1 class="h3 mt-3">${t("Wizard_PhotoTitle")}</h1><p class="text-muted">${t("Wizard_PhotoLead")}</p>
            <label class="drop-zone d-block" id="dz" for="wFile">
              <span class="icon-circle tone-blue mb-3"><i class="bi bi-camera-fill"></i></span>
              <div class="fw-bold fs-5">${t("Wizard_AddPhoto")}</div><div class="text-muted small mt-1">${t("Wizard_PhotoRules")}</div>
              <input type="file" id="wFile" accept=".jpg,.jpeg,.png,.webp,image/jpeg,image/png,image/webp" multiple class="visually-hidden">
            </label>
            <div class="d-flex justify-content-between align-items-center mt-3 mb-2"><span class="fw-bold small" id="wRemain"></span><button type="button" class="btn btn-link btn-sm p-0 fw-semibold" id="wSample"><i class="bi bi-image me-1"></i>${t("Wizard_UseSample")}</button></div>
            <div class="thumbs" id="wThumbs"></div>
            <div class="alert alert-danger rounded-4 small mt-3 d-none" id="wPhotoErr" role="alert"></div>
          </section>
          <!-- 3 Location -->
          <section class="wiz-step" data-step="3">
            <h1 class="h3 mt-3">${t("Wizard_LocTitle")}</h1><p class="text-muted">${t("Wizard_LocLead")}</p>
            <div class="position-relative"><div class="map" id="wMap"></div>
              <button type="button" class="btn btn-light btn-sm position-absolute shadow-sm" style="top:12px;right:12px;z-index:500;background:#fff" id="wGeo"><i class="bi bi-crosshair"></i>${t("Wizard_UseMyLocation")}</button></div>
            <div class="alert rounded-4 small mt-3 d-none tone-coral border-0" id="wOutside" role="alert"><i class="bi bi-exclamation-triangle-fill me-1"></i><span></span></div>
            <div class="row g-3 mt-1">
              <div class="col-12"><label class="form-label" for="wAddr">${t("Field_Address")} <span class="text-muted fw-normal small">· ${t("Wizard_AddrHint")}</span></label><input class="form-control" id="wAddr" maxlength="300"><div class="invalid-msg">${t("Validation_Required")}</div></div>
              <div class="col-sm-6"><label class="form-label" for="wCity">${t("Field_City")}</label><select class="form-select" id="wCity">${S.db.cities.map(c => `<option value="${c.id}">${esc(c.name)}</option>`).join("")}</select></div>
              <div class="col-sm-6"><label class="form-label" for="wDist">${t("Field_District")}</label><select class="form-select" id="wDist"><option value="">${t("Common_Select")}</option>${S.db.districts.map(d => `<option value="${d.id}">${esc(d.name)}</option>`).join("")}</select><div class="invalid-msg">${t("Validation_Required")}</div></div>
            </div>
          </section>
          <!-- 4 Category -->
          <section class="wiz-step" data-step="4">
            <h1 class="h3 mt-3">${t("Wizard_CatTitle")}</h1><p class="text-muted">${t("Wizard_CatLead")}</p>
            <div class="cat-grid" role="radiogroup" aria-label="${t("Field_Category")}">${S.db.categories.filter(c => c.active).sort((a, b) => a.sort - b.sort).map(c => `<button type="button" class="cat-opt" role="radio" data-cat="${c.id}">${UI.catChip(c)}<span>${esc(UI.catName(c))}</span></button>`).join("")}</div>
            <div class="alert alert-danger rounded-4 small mt-3 d-none" id="wCatErr">${t("Wizard_CatRequired")}</div>
            <div class="mt-4 d-none" id="wDuplicate" aria-live="polite"></div>
          </section>
          <!-- 2 Description -->
          <section class="wiz-step" data-step="2">
            <h1 class="h3 mt-3">${t("Wizard_DetailTitle")}</h1><p class="text-muted">${t("Wizard_DetailLead")}</p>
            <label class="form-label" for="wDesc">${t("Field_Description")}</label>
            <textarea class="form-control" id="wDesc" rows="5" maxlength="500" placeholder="${t("Wizard_DescPlaceholder")}"></textarea>
            <div class="d-flex justify-content-between mt-1"><div class="invalid-msg">${t("Validation_Required")}</div><span class="small text-muted ms-auto" id="wCount">0 / 500</span></div>
            <div class="form-label mt-4">${t("Wizard_Visibility")}</div>
            <div class="row g-3">
              <div class="col-sm-6"><div class="visibility-opt" data-vis="1" role="radio" tabindex="0"><span class="icon-circle tone-mint"><i class="bi bi-globe2"></i></span><div><div class="fw-bold">${t("Visibility_Public")}</div><div class="small text-muted">${t("Visibility_PublicText")}</div></div></div></div>
              <div class="col-sm-6"><div class="visibility-opt" data-vis="0" role="radio" tabindex="0"><span class="icon-circle tone-violet"><i class="bi bi-lock-fill"></i></span><div><div class="fw-bold">${t("Visibility_Private")}</div><div class="small text-muted">${t("Visibility_PrivateText")}</div></div></div></div>
            </div>
          </section>
          <!-- 5 Confirm -->
          <section class="wiz-step" data-step="5">
            <h1 class="h3 mt-3">${t("Wizard_ConfirmTitle")}</h1><p class="text-muted">${t("Wizard_ConfirmLead")}</p>
            <div id="wSummary"></div>
          </section>
          <div class="wiz-actions"><button type="button" class="btn btn-outline-dark d-none d-sm-flex" id="wPrev" style="flex:0 0 auto">${t("Common_Back")}</button><button type="submit" class="btn btn-primary btn-lg" id="wNext"></button></div>
        </form></div></div>`;
    },
    mount() {
      const W = S.view.wiz;
      const $ = id => document.getElementById(id);
      let map = null, marker = null;

      const drawThumbs = () => {
        $("wThumbs").innerHTML = [0, 1, 2, 3].map(i => W.photos[i]
          ? `<div class="thumb-slot">${UI.photo(W.photos[i])}<button type="button" class="rm" data-rm="${i}" aria-label="${t("Common_Remove")}"><i class="bi bi-x-lg"></i></button></div>`
          : `<div class="thumb-slot"><i class="bi bi-image"></i></div>`).join("");
        $("wRemain").textContent = t("Wizard_PhotosRemaining", { n: 4 - W.photos.length });
        $("dz").style.opacity = W.photos.length >= 4 ? ".5" : "";
        $("wThumbs").querySelectorAll("[data-rm]").forEach(b => b.onclick = () => { W.photos.splice(Number(b.dataset.rm), 1); drawThumbs(); });
      };
      const photoErr = msg => { const e = $("wPhotoErr"); e.textContent = msg; e.classList.toggle("d-none", !msg); };
      const addFiles = async files => {
        photoErr("");
        for (const f of files) {
          if (W.photos.length >= 4) { photoErr(t("Wizard_MaxPhotos")); break; }
          try { W.photos.push(await UI.readPhoto(f)); } catch (msg) { photoErr(`${f.name}: ${msg}`); }
        }
        drawThumbs();
      };
      $("wFile").onchange = e => { addFiles([...e.target.files]); e.target.value = ""; };
      const dz = $("dz");
      ["dragenter", "dragover"].forEach(ev => dz.addEventListener(ev, e => { e.preventDefault(); dz.classList.add("drag"); }));
      ["dragleave", "drop"].forEach(ev => dz.addEventListener(ev, e => { e.preventDefault(); dz.classList.remove("drag"); }));
      dz.addEventListener("drop", e => addFiles([...e.dataTransfer.files]));
      $("wSample").onclick = () => { if (W.photos.length >= 4) return photoErr(t("Wizard_MaxPhotos")); W.photos.push({ ph: W.categoryId || 3, v: W.photos.length % 3 }); photoErr(""); drawThumbs(); };
      drawThumbs();

      // Location
      const setLoc = (lat, lng, pan) => {
        W.lat = lat; W.lng = lng;
        const d = UI.resolveDistrict(lat, lng);
        W.outside = !d;
        const o = $("wOutside");
        o.classList.toggle("d-none", !!d);
        o.querySelector("span").textContent = t("Wizard_OutOfArea", { cities: S.db.cities.map(c => c.name).join(", ") });
        const road = UI.roadAt(lat, lng);
        W.roadClass = road.cls; W.roadAuto = true; // in the background; never shown to the citizen
        if (d) { W.districtId = d.id; W.address = UI.fakeAddress(lat, lng, d, road); $("wDist").value = d.id; $("wAddr").value = W.address; }
        else { W.districtId = null; $("wDist").value = ""; $("wAddr").value = ""; W.address = ""; }
        if (marker) marker.setLatLng([lat, lng]);
        if (pan && map) map.setView([lat, lng], d ? Math.max(map.getZoom(), 14) : 10);
      };
      const initMap = () => {
        if (map) { map.invalidateSize(); return; }
        map = UI.makeMap($("wMap"), { lat: W.lat, lng: W.lng, zoom: 14, scroll: true });
        marker = L.marker([W.lat, W.lng], { draggable: true, icon: UI.pinIcon("blue", "bi-geo-alt-fill", true), autoPan: true, keyboard: true, title: t("Wizard_DragPin") }).addTo(map);
        marker.on("dragend", () => { const p = marker.getLatLng(); setLoc(p.lat, p.lng); });
        map.on("click", e => setLoc(e.latlng.lat, e.latlng.lng));
      };
      $("wAddr").value = W.address;
      $("wDist").value = W.districtId || "";
      $("wAddr").oninput = e => { W.address = e.target.value; };
      $("wDist").onchange = e => { W.districtId = e.target.value ? Number(e.target.value) : null; if (W.districtId) { W.outside = false; $("wOutside").classList.add("d-none"); } };
      $("wGeo").onclick = () => {
        const fallback = () => { UI.toast(t("Wizard_GeoDenied"), "warn"); setLoc(38.6159 + (Math.random() - .5) * .01, 27.4202 + (Math.random() - .5) * .02, true); };
        if (!navigator.geolocation) return fallback();
        try { navigator.geolocation.getCurrentPosition(p => { setLoc(p.coords.latitude, p.coords.longitude, true); UI.toast(t("Wizard_GeoOk")); }, fallback, { timeout: 5000 }); } catch (e) { fallback(); }
      };

      // Category
      const drawCats = () => document.querySelectorAll("[data-cat]").forEach(b => { const on = Number(b.dataset.cat) === W.categoryId; b.classList.toggle("selected", on); b.setAttribute("aria-checked", on); });
      // Duplicate hint (PROJECT_PLAN 6.5.1): nearby open issue of the same category → "Support" instead of a new report
      const duplicateKey = () => `${W.categoryId}|${W.lat.toFixed(5)}|${W.lng.toFixed(5)}`;
      const renderDuplicate = (scrollTo = false) => {
        const box = $("wDuplicate");
        const list = W.categoryId && W.duplicateSkip !== duplicateKey() ? UI.findNearby(W.lat, W.lng, W.categoryId) : [];
        box.classList.toggle("d-none", !list.length);
        if (!list.length) { box.innerHTML = ""; return; }
        box.innerHTML = `<div class="ui-card ui-card-pad duplicate-card">
          <div class="d-flex align-items-start gap-3 mb-3"><span class="icon-circle tone-sun"><i class="bi bi-exclamation-triangle-fill"></i></span>
            <div><div class="fw-bold">${t("Duplicate_Title")}</div><div class="small text-muted">${t("Duplicate_Lead")}</div></div></div>
          <div class="d-grid gap-3">${list.map(({ inc, meters }) => `
            <div class="duplicate-item">
              <div class="duplicate-photo">${UI.cover(inc)}</div>
              <div class="flex-grow-1" style="min-width:0">
                <div class="fw-semibold duplicate-desc">${esc(inc.description)}</div>
                <div class="small text-muted text-truncate"><i class="bi bi-geo-alt me-1"></i>${esc(inc.address)}</div>
                <div class="d-flex flex-wrap align-items-center gap-2 mt-2">${UI.statusBadge(inc.status)}<span class="small text-muted fw-semibold">${t("Duplicate_Away", { n: meters })}</span>${UI.voteBtn(inc)}</div>
              </div>
              <button type="button" class="btn btn-primary btn-sm align-self-center" data-duplicate-support="${inc.id}"><i class="bi bi-arrow-up-circle"></i>${t("Detail_Support")}</button>
            </div>`).join("")}</div>
          <div class="mt-3"><button type="button" class="btn btn-outline-dark w-100" id="wDuplicateNo">${t("Duplicate_NotSame")}</button></div></div>`;
        box.querySelectorAll("[data-duplicate-support]").forEach(b => b.onclick = () => {
          const inc = UI.inc(b.dataset.duplicateSupport);
          if (!inc.supporters.includes(S.user.id)) UI.toggleSupport(inc);
          S.view.wiz = null;
          UI.go("supported-" + inc.id);
        });
        $("wDuplicateNo").onclick = () => { W.duplicateSkip = duplicateKey(); renderDuplicate(); };
        if (scrollTo) box.scrollIntoView({ behavior: "smooth", block: "center" }); // on a phone the category grid is long: bring the hint into view
      };
      document.querySelectorAll("[data-cat]").forEach(b => b.onclick = () => { W.categoryId = Number(b.dataset.cat); $("wCatErr").classList.add("d-none"); drawCats(); renderDuplicate(true); });
      drawCats();

      // Details
      $("wDesc").value = W.description;
      const cnt = () => { $("wCount").textContent = `${$("wDesc").value.length} / 500`; };
      $("wDesc").oninput = e => { W.description = e.target.value; cnt(); e.target.classList.remove("is-invalid"); };
      cnt();
      const drawVis = () => document.querySelectorAll("[data-vis]").forEach(el => { const on = (el.dataset.vis === "1") === W.isPublic; el.classList.toggle("selected", on); el.setAttribute("aria-checked", on); });
      document.querySelectorAll("[data-vis]").forEach(el => { const f = () => { W.isPublic = el.dataset.vis === "1"; drawVis(); }; el.onclick = f; el.onkeydown = e => { if (e.key === "Enter" || e.key === " ") { e.preventDefault(); f(); } }; });
      drawVis();

      const summary = () => {
        const c = UI.cat(W.categoryId), d = UI.district(W.districtId);
        const route = UI.resolveRoute(W.categoryId, 45, W.districtId, W.roadClass);
        const instId = route.institutionId;
        const routeText = route.via === "rule" ? t("Wizard_RuleText") : route.via === "default" ? t("Wizard_DefaultText") : t("Wizard_NoRuleText");
        $("wSummary").innerHTML = `
          <div class="d-flex gap-2 mb-3 overflow-auto">${W.photos.map(p => `<div style="width:96px;height:96px;border-radius:16px;overflow:hidden;flex-shrink:0">${UI.photo(p)}</div>`).join("")}</div>
          <div class="ui-card px-4 py-2">
            <div class="summary-row"><div class="k">${t("Field_Category")}</div><div class="v">${UI.catLine(c)}</div></div>
            <div class="summary-row"><div class="k">${t("Field_Location")}</div><div class="v">${esc(W.address)}<div class="small text-muted">${esc(d.name)} / Manisa · ${W.lat.toFixed(5)}, ${W.lng.toFixed(5)}</div></div></div>
            <div class="summary-row"><div class="k">${t("Field_Description")}</div><div class="v fw-normal">${esc(W.description)}</div></div>
            <div class="summary-row"><div class="k">${t("Wizard_Visibility")}</div><div class="v">${W.isPublic ? `<span class="badge-pill tone-mint"><i class="bi bi-globe2"></i>${t("Visibility_Public")}</span>` : `<span class="badge-pill tone-violet"><i class="bi bi-lock-fill"></i>${t("Visibility_Private")}</span>`}</div></div>
          </div>
          <div class="route-box mt-3 ${instId ? "tone-blue" : "tone-sun"}">${instId ? UI.instLogo(UI.inst(instId), 44) : `<span class="icon-circle vivid-sun"><i class="bi bi-hourglass-split"></i></span>`}
            <div><div class="small fw-semibold" style="opacity:.8">${t("Wizard_ResponsibleInst")}</div><div class="fw-bold">${instId ? esc(UI.instName(instId)) : t("Wizard_NoRule")}</div><div class="small" style="opacity:.85">${routeText}</div></div></div>`;
      };

      const show = () => {
        document.querySelectorAll(".wiz-step").forEach(s => s.classList.toggle("active", Number(s.dataset.step) === W.step));
        $("wN").textContent = W.step;
        $("wTitle").textContent = t("Wizard_Step_" + STEP_KEYS[W.step - 1]);
        $("wBar").style.width = (W.step / 5 * 100) + "%";
        document.querySelectorAll("[data-sl]").forEach(s => { const n = Number(s.dataset.sl); s.className = n < W.step ? "done" : n === W.step ? "current" : ""; s.querySelector("i").className = n < W.step ? "bi bi-check-circle-fill" : "bi bi-circle-fill"; s.querySelector("i").style.fontSize = n < W.step ? "12px" : "6px"; });
        $("wNext").innerHTML = W.step === 5 ? `<i class="bi bi-send-fill"></i>${t("Wizard_Submit")}` : `${t("Common_Next")}<i class="bi bi-arrow-right"></i>`;
        $("wPrev").style.visibility = W.step > 1 ? "visible" : "hidden";
        if (W.step === 3) setTimeout(initMap, 30);
        if (W.step === 4) renderDuplicate();
        if (W.step === 5) summary();
        window.scrollTo({ top: 0, behavior: "smooth" });
      };
      const valid = () => {
        if (W.step === 1 && !W.photos.length) { photoErr(t("Wizard_PhotoRequired")); return false; }
        if (W.step === 3) {
          if (W.outside) { $("wOutside").classList.remove("d-none"); return false; }
          let ok = UI.setInvalid($("wDist"), !W.districtId);
          ok = UI.setInvalid($("wAddr"), !$("wAddr").value.trim()) && ok;
          return ok;
        }
        if (W.step === 4 && !W.categoryId) { $("wCatErr").classList.remove("d-none"); return false; }
        if (W.step === 2 && !W.description.trim()) { $("wDesc").classList.add("is-invalid"); return false; }
        return true;
      };
      const back = () => { if (W.step > 1) { W.step--; show(); } else UI.go("issues"); };
      $("wBack").onclick = back; $("wPrev").onclick = back;
      $("wForm").onsubmit = e => {
        e.preventDefault();
        if (!valid()) return;
        if (W.step < 5) { W.step++; show(); return; }
        const inc = UI.createIncident({ categoryId: W.categoryId, districtId: W.districtId, lat: W.lat, lng: W.lng, roadClass: W.roadClass, address: W.address.trim(), description: W.description.trim(), isPublic: W.isPublic, photos: W.photos });
        S.view.wiz = null;
        UI.go("created-" + inc.id);
      };
      show();
    }
  });

  // ================= Submitted =================
  UI.route("created-:id", {
    roles: ["Citizen"], title: () => t("Created_Title"),
    render(id) {
      const inc = UI.inc(id);
      if (!inc || inc.citizenId !== S.user.id) return null;
      return `<div class="container container-narrow" style="--narrow-width:560px"><div class="text-center py-5">
        <div class="mb-3 d-inline-block">${UI.celebrateSVG(128)}</div>
        <h1 class="display-6 fw-bold">${t("Created_Title")}</h1>
        <p class="text-muted fs-5">${t("Created_Lead")}</p>
        <div class="ui-card ui-card-pad text-start mt-4">
          <div class="d-flex justify-content-between align-items-center"><span class="text-muted fw-semibold">${t("Created_TrackNo")}</span><span class="fw-display h3 mb-0">${UI.track(inc.id)}</span></div>
          <hr style="border-color:var(--ui-border)">
          <div class="route-box p-0 bg-transparent">${inc.institutionId ? UI.instLogo(UI.inst(inc.institutionId), 44) : `<span class="icon-circle tone-sun"><i class="bi bi-hourglass-split"></i></span>`}
            <div><div class="small text-muted fw-semibold">${inc.institutionId ? t("Created_SentTo") : t("Wizard_ResponsibleInst")}</div><div class="fw-bold">${inc.institutionId ? esc(UI.instName(inc.institutionId)) : t("Wizard_NoRule")}</div></div></div>
        </div>
        <div class="d-grid gap-2 mt-4"><a href="#issue-${inc.id}" class="btn btn-primary btn-lg"><i class="bi bi-eye"></i>${t("Created_Track")}</a><a href="#report" class="btn btn-outline-dark btn-lg">${t("Created_Another")}</a></div>
        <div class="small text-muted mt-4"><i class="bi bi-bell me-1"></i>${t("Created_NotifyHint")}</div>
      </div></div>`;
    }
  });

  // ================= Support saved from the duplicate hint (no new report is created) =================
  UI.route("supported-:id", {
    roles: ["Citizen"], title: () => t("Duplicate_SavedTitle"),
    render(id) {
      const inc = UI.inc(id);
      if (!inc || !inc.isPublic || !inc.supporters.includes(S.user.id)) return null;
      return `<div class="container container-narrow" style="--narrow-width:560px"><div class="text-center py-5">
        <div class="mb-3 d-inline-block">${UI.celebrateSVG(128)}</div>
        <h1 class="display-6 fw-bold">${t("Duplicate_SavedTitle")}</h1>
        <p class="text-muted fs-5">${t("Duplicate_SavedLead", { n: UI.supportCount(inc) })}</p>
        <div class="ui-card ui-card-pad text-start mt-4">
          <div class="d-flex justify-content-between align-items-center"><span class="text-muted fw-semibold">${t("Created_TrackNo")}</span><span class="fw-display h3 mb-0">${UI.track(inc.id)}</span></div>
          <hr style="border-color:var(--ui-border)">
          <div class="d-flex align-items-center gap-3">${UI.catChip(UI.cat(inc.categoryId))}<div style="min-width:0"><div class="fw-semibold">${esc(UI.catName(UI.cat(inc.categoryId)))}</div><div class="small text-muted text-truncate">${esc(inc.address)}</div></div><span class="ms-auto">${UI.statusBadge(inc.status)}</span></div>
        </div>
        <div class="d-grid gap-2 mt-4"><a href="#explore-${inc.id}" class="btn btn-primary btn-lg"><i class="bi bi-compass"></i>${t("Duplicate_SavedView")}</a><a href="#report" class="btn btn-outline-dark btn-lg">${t("Duplicate_SavedDifferent")}</a></div>
      </div></div>`;
    }
  });

  // ================= Incident details (citizen) =================
  UI.route("issue-:id", {
    roles: ["Citizen"], title: id => UI.track(id),
    render(id) {
      const inc = UI.inc(id);
      if (!inc || inc.citizenId !== S.user.id) return null; // another citizen's incident → 404
      let celebrate = "";
      if (inc.status === "Solved") {
        celebrate = `<div class="celebrate mt-4">${UI.celebrateSVG(96)}
          <div class="flex-grow-1" style="min-width:240px"><h2 class="h3 mb-1">${t("Detail_SolvedTitle")}</h2>
          ${inc.rating ? `<div class="text-muted mb-2">${t("Feedback_Thanks")}</div>${UI.starsHTML(inc.rating, true)}${inc.feedback ? `<div class="small mt-2 fst-italic">“${esc(inc.feedback)}”</div>` : ""}`
          : `<div class="text-muted mb-2">${t("Feedback_Ask")}</div>
            <form id="fbForm">${UI.starsHTML(0, false)}<div class="mt-2 d-flex gap-2 flex-wrap"><label class="visually-hidden" for="fbText">${t("Feedback_Comment")}</label><input class="form-control" id="fbText" maxlength="500" placeholder="${t("Feedback_CommentPh")}" style="max-width:360px;background:rgba(255,255,255,.8)"><button class="btn btn-success">${t("Feedback_Submit")}</button></div><div class="small mt-1 d-none" id="fbErr" style="color:var(--ui-coral-ink)">${t("Feedback_RatingRequired")}</div></form>`}
          </div>${inc.isPublic ? `<button class="btn btn-success" data-share><i class="bi bi-share-fill"></i>${t("Detail_ShareSolution")}</button>` : ""}</div>`;
      }
      return `<div class="container">
        ${UI.detailTop(inc, "issues")}
        ${celebrate}
        ${UI.detailBody(inc, true)}
        ${UI.detailStack(UI.messageBtn(inc) + UI.publicBtn(inc))}
      </div>`;
    },
    mount(id) {
      const inc = UI.inc(id);
      UI.mountDetail(inc);
      const fb = document.getElementById("fbForm");
      if (fb) {
        let val = 0;
        const stars = fb.querySelectorAll("[data-star]");
        stars.forEach(b => { b.onclick = () => { val = Number(b.dataset.star); stars.forEach(s => s.classList.toggle("on", Number(s.dataset.star) <= val)); document.getElementById("fbErr").classList.add("d-none"); }; });
        fb.onsubmit = e => {
          e.preventDefault();
          if (!val) { document.getElementById("fbErr").classList.remove("d-none"); return; }
          inc.rating = val; inc.feedback = document.getElementById("fbText").value.trim() || null; inc.feedbackAt = new Date().toISOString();
          UI.toast(t("Feedback_Saved")); UI.rerender();
        };
      }
    }
  });

  // ================= Messages (citizen): pick an active issue, write to its institution =================
  // active issues, and the closed ones that have a conversation (read-only archive)
  const msgThreads = closed => {
    const lastAt = inc => (inc.messages.length ? inc.messages[inc.messages.length - 1].at : inc.updatedAt);
    return S.db.incidents.filter(i => i.citizenId === S.user.id && i.institutionId && (closed ? !UI.isOpen(i.status) && i.messages.length : UI.isOpen(i.status))).sort((a, b) => lastAt(b).localeCompare(lastAt(a)));
  };
  const msgUnread = inc => UI.myNotifs().some(n => n.incidentId === inc.id && n.type === "NewMessage" && !n.isRead);
  const msgLayout = sel => {
    const row = inc => {
      const c = UI.cat(inc.categoryId), last = inc.messages[inc.messages.length - 1], unread = msgUnread(inc);
      return `<a href="#messages-${inc.id}" class="thread ${sel && sel.id === inc.id ? "active" : ""}">
        <span class="icon-circle tone-${c.tone}"><i class="bi ${c.icon}"></i></span>
        <div class="min-w-0 flex-grow-1">
          <div class="d-flex justify-content-between gap-2"><span class="fw-bold text-truncate">${esc(UI.catName(c))} <span class="track-no small">${UI.track(inc.id)}</span></span><span class="small text-muted flex-shrink-0">${UI.relTime(last ? last.at : inc.updatedAt)}</span></div>
          <div class="small text-muted text-truncate">${esc(UI.instName(inc.institutionId))}</div>
          <div class="small text-truncate ${unread ? "fw-bold" : "text-muted"}">${last ? esc(last.body) : t("Chat_Empty")}</div></div>
        ${unread ? `<span class="unread-dot" aria-label="${t("Notification_Unread")}"></span>` : ""}</a>`;
    };
    const active = msgThreads(false), closed = msgThreads(true);
    const heading = k => `<div class="thread-group">${t(k)}</div>`;
    const list = (active.length ? active.map(row).join("") : UI.empty("bi-chat-dots", t("Messages_EmptyTitle"), t("Messages_EmptyText")))
      + (closed.length ? heading("Messages_ClosedHeading") + closed.map(row).join("") : "");
    const thread = sel ? `<div class="thread-head d-flex align-items-center gap-3 mb-3">
        <a href="#messages" class="btn btn-icon btn-outline-dark d-md-none" aria-label="${t("Common_Back")}"><i class="bi bi-arrow-left"></i></a>
        ${UI.instLogo(UI.inst(sel.institutionId), 40)}
        <div class="min-w-0 flex-grow-1"><div class="fw-bold text-truncate">${esc(UI.instName(sel.institutionId))}</div><div class="small text-muted text-truncate">${esc(UI.catName(UI.cat(sel.categoryId)))} ${UI.track(sel.id)}</div></div>
        <a href="#issue-${sel.id}" class="btn btn-sm btn-soft flex-shrink-0" aria-label="${t("Messages_OpenIssue")}"><i class="bi bi-box-arrow-up-right"></i><span class="d-none d-sm-inline">${t("Messages_OpenIssue")}</span></a></div>
      <div class="chat" id="chat">${UI.chat(sel, "citizen")}</div>
      ${UI.isOpen(sel.status) ? `<form id="msgForm" class="d-flex gap-2 mt-3"><label class="visually-hidden" for="msgBody">${t("Detail_WriteMessage")}</label><input class="form-control" id="msgBody" maxlength="1000" placeholder="${t("Chat_Placeholder")}" autocomplete="off"><button class="btn btn-primary btn-icon" aria-label="${t("Common_Send")}"><i class="bi bi-send-fill"></i></button></form>
      <div class="small text-muted mt-2"><i class="bi bi-lock me-1"></i>${t("Chat_PrivateNote")}</div>` : `<div class="small p-3 rounded-4 tone-sun mt-3"><i class="bi bi-lock-fill me-1"></i>${t("Messages_ClosedNote")}</div>`}`
      : `<div class="empty"><span class="icon-circle tone-blue"><i class="bi bi-chat-dots"></i></span><h3 class="h5">${t("Messages_PickTitle")}</h3><p class="text-muted mx-auto" style="max-width:340px">${t("Messages_PickText")}</p></div>`;
    return `<div class="container">
      <div class="page-head ${sel ? "d-none d-md-block" : ""}"><h1>${t("Nav_Messages")}</h1><p class="text-muted mb-0 mt-1">${t("Messages_Lead")}</p></div>
      <div class="msg-layout ${sel ? "has-thread" : ""}"><div class="msg-list ui-card overflow-hidden">${list}</div><div class="msg-thread ui-card ui-card-pad">${thread}</div></div></div>`;
  };
  UI.route("messages", { roles: ["Citizen"], title: () => t("Nav_Messages"), render() { return msgLayout(null); } });
  UI.route("messages-:id", {
    roles: ["Citizen"], title: () => t("Nav_Messages"),
    render(id) {
      const inc = UI.inc(id);
      if (!inc || inc.citizenId !== S.user.id || !inc.institutionId || (!UI.isOpen(inc.status) && !inc.messages.length)) return null; // not yours, no institution yet, or closed without a conversation → 404
      UI.myNotifs().filter(n => n.incidentId === inc.id && n.type === "NewMessage").forEach(n => { n.isRead = true; }); // opening the conversation reads it
      UI.refreshBell();
      return msgLayout(inc);
    },
    mount(id) {
      const inc = UI.inc(id);
      const chat = document.getElementById("chat"); chat.scrollTop = chat.scrollHeight;
      const mf = document.getElementById("msgForm");
      if (mf) mf.onsubmit = e => { e.preventDefault(); const v = document.getElementById("msgBody").value.trim(); if (!v) return; UI.sendMessage(inc, v); UI.toast(t("Chat_Sent")); UI.rerender(); };
    }
  });

  // ================= Notifications =================
  UI.route("notifications", {
    roles: ALL, layout: "auto", title: () => t("Nav_Notifications"),
    render() {
      const list = UI.myNotifs();
      const unread = list.filter(n => !n.isRead).length;
      const panel = S.user.role !== "Citizen";
      const head = panel ? `<div class="panel-head"><div><div class="crumb">${t("Panel_Account")}</div><h1>${t("Nav_Notifications")}</h1></div>${unread ? `<button class="btn btn-soft" id="markAll"><i class="bi bi-check2-all"></i>${t("Notification_MarkAll")}</button>` : ""}</div>`
        : `<div class="page-head d-flex justify-content-between align-items-end flex-wrap gap-2"><div><h1>${t("Nav_Notifications")}</h1><p class="text-muted mb-0 mt-1">${t("Notification_Lead", { n: unread })}</p></div>${unread ? `<button class="btn btn-soft" id="markAll"><i class="bi bi-check2-all"></i>${t("Notification_MarkAll")}</button>` : ""}</div>`;
      const body = list.length ? `<div class="ui-card overflow-hidden">${list.map(n => {
        const [ic, tone] = UI.NOTIF_ICON[n.type];
        return `<a href="#" class="notif ${n.isRead ? "" : "unread"}" data-open="${n.id}"><span class="icon-circle tone-${tone}"><i class="bi ${ic}"></i></span><div class="flex-grow-1"><div class="t">${esc(UI.notifText(n))}</div><div class="small text-muted mt-1">${UI.relTime(n.at)}</div></div>${n.isRead ? "" : `<span class="unread-dot" aria-label="${t("Notification_Unread")}"></span>`}</a>`;
      }).join("")}</div>` : `<div class="ui-card">${UI.empty("bi-bell-slash", t("Notification_EmptyTitle"), t("Notification_EmptyText"))}</div>`;
      return panel ? head + `<div style="max-width:820px">${body}</div>` : `<div class="container container-narrow" style="--narrow-width:820px">${head}${body}</div>`;
    },
    mount() {
      const ma = document.getElementById("markAll");
      if (ma) ma.onclick = () => { UI.myNotifs().forEach(n => n.isRead = true); UI.toast(t("Notification_AllRead"), "info"); UI.rerender(); };
      document.querySelectorAll("[data-open]").forEach(a => a.onclick = e => {
        e.preventDefault();
        const n = S.db.notifications.find(x => x.id === Number(a.dataset.open));
        n.isRead = true;
        const inc = UI.inc(n.incidentId);
        if (!inc || (S.user.role === "InstitutionUser" && inc.institutionId !== S.user.institutionId)) { UI.toast(t("Notification_NoAccess"), "warn"); UI.rerender(); return; }
        // a supporter is not the owner: the public Explore page, not "my issue"
        UI.go(n.type === "SupportedIncidentSolved" ? "explore-" + n.incidentId : n.type === "NewMessage" && S.user.role === "Citizen" ? "messages-" + n.incidentId : UI.detailRouteFor(n.incidentId));
      });
    }
  });

  // ================= Profile =================
  const profileWrap = (inner) => S.user.role !== "Citizen"
    ? `<div class="panel-head"><div><div class="crumb">${t("Panel_Account")}</div><h1>${t("Profile_Title")}</h1></div></div><div style="max-width:880px">${inner}</div>`
    : `<div class="container container-narrow" style="--narrow-width:880px"><div class="page-head"><h1>${t("Profile_Title")}</h1></div>${inner}</div>`;
  const profTabs = active => `<div class="seg mb-3"><button data-go="profile" class="${active === "profile" ? "active" : ""}"><i class="bi bi-person"></i>${t("Profile_Info")}</button><button data-go="password" class="${active === "password" ? "active" : ""}"><i class="bi bi-shield-lock"></i>${t("Nav_ChangePassword")}</button></div>`;
  UI.route("profile", {
    roles: ALL, layout: "auto", title: () => t("Profile_Title"),
    render() {
      const u = S.user;
      const mine = S.db.incidents.filter(i => i.citizenId === u.id);
      return profileWrap(`${profTabs("profile")}<div class="row g-4">
        <div class="col-lg-4"><div class="ui-card ui-card-pad text-center">
          ${UI.avatar(u.name, "mx-auto").replace("avatar", "avatar d-flex").replace('aria-hidden="true">', 'aria-hidden="true" style="width:84px;height:84px;font-size:1.6rem">')}
          <div class="fw-bold fs-5 mt-3">${esc(u.name)}</div><div class="text-muted small">${esc(u.email)}</div>
          <span class="badge-pill tone-blue mt-2">${t("Role_" + u.role)}</span>
          ${u.institutionId ? `<div class="small mt-2 fw-semibold">${esc(UI.instName(u.institutionId))}</div>` : ""}
          ${u.role === "Citizen" ? `<div class="row mt-4 g-2 text-center"><div class="col-6"><div class="p-2 rounded-4 tone-blue"><div class="fw-bold fs-5">${mine.length}</div><div style="font-size:11px">${t("Profile_Reports")}</div></div></div><div class="col-6"><div class="p-2 rounded-4 tone-mint"><div class="fw-bold fs-5">${mine.filter(i => i.status === "Solved").length}</div><div style="font-size:11px">${t("Profile_Solved")}</div></div></div></div>` : ""}
          <div class="small text-muted mt-3">${t("Profile_MemberSince", { date: UI.fmtDate(u.createdAt) })}</div>
        </div></div>
        <div class="col-lg-8"><div class="ui-card ui-card-pad"><form id="pForm" novalidate>
          <div class="row g-3">
            <div class="col-12"><label class="form-label" for="pName">${t("Field_FullName")}</label><input class="form-control" id="pName" value="${esc(u.name)}" maxlength="100"><div class="invalid-msg">${t("Validation_Required")}</div></div>
            <div class="col-sm-6"><label class="form-label" for="pEmail">${t("Field_Email")}</label><input class="form-control" id="pEmail" value="${esc(u.email)}" disabled><div class="small text-muted mt-1">${t("Profile_EmailFixed")}</div></div>
            <div class="col-sm-6"><label class="form-label" for="pPhone">${t("Field_Phone")}</label><input class="form-control" id="pPhone" value="${esc(u.phone || "")}" placeholder="05xx xxx xx xx"></div>
            <div class="col-sm-6"><label class="form-label" for="pLang">${t("Field_Language")}</label><select class="form-select" id="pLang"><option value="tr" ${S.lang === "tr" ? "selected" : ""}>Türkçe</option><option value="en" ${S.lang === "en" ? "selected" : ""}>English</option></select></div>
          </div>
          <div class="d-flex justify-content-end mt-4"><button class="btn btn-primary"><i class="bi bi-check2"></i>${t("Common_Save")}</button></div>
        </form></div></div></div>`);
    },
    mount() {
      document.querySelectorAll("[data-go]").forEach(b => b.onclick = () => UI.go(b.dataset.go));
      document.getElementById("pForm").onsubmit = e => {
        e.preventDefault();
        const n = document.getElementById("pName");
        if (!UI.setInvalid(n, !n.value.trim())) return;
        S.user.name = n.value.trim(); S.user.phone = document.getElementById("pPhone").value.trim();
        const l = document.getElementById("pLang").value;
        UI.toast(t("Profile_Saved"));
        if (l !== S.lang) UI.setLang(l); else UI.render(true);
      };
    }
  });
  UI.route("password", {
    roles: ALL, layout: "auto", title: () => t("Nav_ChangePassword"),
    render() {
      return profileWrap(`${profTabs("password")}<div class="ui-card ui-card-pad" style="max-width:560px"><form id="pwForm" novalidate>
        <div class="mb-3"><label class="form-label" for="pw0">${t("Field_CurrentPassword")}</label><input class="form-control" id="pw0" type="password" autocomplete="current-password"><div class="invalid-msg">${t("Validation_Required")}</div></div>
        <div class="mb-3"><label class="form-label" for="pw1">${t("Field_NewPassword")}</label><input class="form-control" id="pw1" type="password" autocomplete="new-password">${UI.passRules("pwRules")}</div>
        <div class="mb-4"><label class="form-label" for="pw2">${t("Field_PasswordConfirm")}</label><input class="form-control" id="pw2" type="password" autocomplete="new-password"><div class="invalid-msg">${t("Validation_PasswordMatch")}</div></div>
        <button class="btn btn-primary"><i class="bi bi-shield-check"></i>${t("Nav_ChangePassword")}</button>
        <div class="small text-muted mt-3"><i class="bi bi-info-circle me-1"></i>${t("Faq_A7")}</div>
      </form></div>`);
    },
    mount() {
      document.querySelectorAll("[data-go]").forEach(b => b.onclick = () => UI.go(b.dataset.go));
      UI.bindPassRules("pw1", "pwRules");
      document.getElementById("pwForm").onsubmit = e => {
        e.preventDefault();
        const g = id => document.getElementById(id);
        let ok = UI.setInvalid(g("pw0"), !g("pw0").value);
        const p = UI.passwordOk(g("pw1").value); g("pw1").classList.toggle("is-invalid", !p); ok = ok && p;
        ok = UI.setInvalid(g("pw2"), g("pw2").value !== g("pw1").value || !g("pw2").value) && ok;
        if (!ok) return;
        UI.toast(t("Password_Changed")); e.target.reset(); UI.bindPassRules("pw1", "pwRules");
      };
    }
  });
})();
