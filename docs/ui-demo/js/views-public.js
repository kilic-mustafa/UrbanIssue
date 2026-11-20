/* UrbanIssue demo — public screens */
(function () {
  const UI = window.UI, S = UI.S, t = UI.t, esc = UI.esc;
  const pub = () => S.db.incidents.filter(i => i.isPublic);

  // ---------- Support (upvote) button ----------
  UI.voteBtn = (inc, big) => {
    const me = S.user, on = !!(me && inc.supporters.includes(me.id)), own = !!(me && me.id === inc.citizenId);
    const closed = inc.status === "Solved" || inc.status === "Rejected";
    const tip = closed ? t("Detail_SupportClosed") : own ? t("Detail_CannotSupportOwn") : t("Detail_Support");
    return `<span class="vote ${big ? "vote-lg" : ""} ${on ? "on" : ""} ${own ? "own" : ""} ${closed ? "closed" : ""}" role="button" tabindex="0" data-vote="${inc.id}" aria-pressed="${on}" aria-disabled="${closed || own}" aria-label="${t("Detail_Support")}: ${UI.supportCount(inc)}" title="${esc(tip)}"><i class="bi ${closed ? "bi-lock-fill" : on ? "bi-arrow-up-circle-fill" : "bi-arrow-up-circle"}"></i><span class="n">${UI.supportCount(inc)}</span></span>`;
  };
  const doVote = id => {
    const inc = UI.inc(id);
    if (inc.status === "Solved" || inc.status === "Rejected") return UI.toast(t("Detail_SupportClosed"), "info");
    if (!S.user) { S.returnTo = location.hash.slice(1); UI.toast(t("Auth_LoginRequired"), "info"); return UI.go("login"); }
    if (S.user.role !== "Citizen") return UI.toast(t("Detail_CitizensOnly"), "warn");
    if (S.user.id === inc.citizenId) return UI.toast(t("Detail_CannotSupportOwn"), "warn");
    const on = UI.toggleSupport(inc);
    UI.toast(on ? t("Detail_Supported") : t("Detail_Unsupported"), on ? "ok" : "info");
    UI.rerender();
  };
  document.addEventListener("click", e => { const v = e.target.closest("[data-vote]"); if (!v) return; e.preventDefault(); e.stopPropagation(); doVote(Number(v.dataset.vote)); });
  document.addEventListener("keydown", e => { const v = e.target.closest && e.target.closest("[data-vote]"); if (v && (e.key === "Enter" || e.key === " ")) { e.preventDefault(); doVote(Number(v.dataset.vote)); } });

  // ---------- Incident card (Explore / landing) ----------
  UI.issueCard = (inc, href) => {
    const c = UI.cat(inc.categoryId);
    const n = inc.photos.filter(p => p.type === "Before").length;
    return `<a href="#${href || "explore-" + inc.id}" class="ui-card ui-card-hover issue-card">
      <div class="cover">${UI.cover(inc)}${UI.statusBadge(inc.status)}${n > 1 ? `<span class="count-tag"><i class="bi bi-images me-1"></i>${n}</span>` : ""}</div>
      <div class="body">
        ${UI.catLine(c)}
        <div class="desc">${esc(inc.description)}</div>
        <div class="small text-muted"><i class="bi bi-geo-alt me-1"></i>${esc(UI.district(inc.districtId)?.name)}, Manisa</div>
        <div class="meta"><span><i class="bi bi-clock me-1"></i>${UI.relTime(inc.createdAt)}</span>${UI.voteBtn(inc)}</div>
      </div></a>`;
  };

  // ---------- Landing ----------
  UI.route("home", {
    title: () => t("Home_Title"),
    render() {
      const all = S.db.incidents;
      const solved = all.filter(i => i.status === "Solved").length;
      const recent = pub().filter(i => i.status === "Solved").sort((a, b) => b.solvedAt.localeCompare(a.solvedAt)).slice(0, 3);
      const demoInc = UI.inc(1031);
      const c = UI.cat(demoInc.categoryId);
      const hl = t("Home_HeroHighlight");
      const h1 = t("Home_Hero").replace("{hl}", `<span class="hl-pill">${hl}</span>`);
      return `
      <section class="hero"><div class="container"><div class="row align-items-center g-5">
        <div class="col-lg-6">
          <h1 class="mt-3 mb-3">${h1}</h1>
          <p class="lead mb-4">${t("Home_Lead")}</p>
          <div class="d-flex flex-wrap gap-2">
            <a href="#report" class="btn btn-primary btn-lg"><i class="bi bi-camera-fill"></i>${t("Home_CtaReport")}</a>
            <a href="#explore" class="btn btn-outline-dark btn-lg"><i class="bi bi-compass"></i>${t("Home_CtaExplore")}</a>
          </div>
          <div class="row stat-strip mt-5 g-3" style="max-width:480px">
            <div class="col-4"><div class="val">${all.length}</div><div class="small text-muted fw-semibold">${t("Home_StatReports")}</div></div>
            <div class="col-4"><div class="val" style="color:var(--ui-mint-ink)">${solved}</div><div class="small text-muted fw-semibold">${t("Home_StatSolved")}</div></div>
            <div class="col-4"><div class="val">${S.db.institutions.filter(i => i.active).length}</div><div class="small text-muted fw-semibold">${t("Home_StatInstitutions")}</div></div>
          </div>
        </div>
        <div class="col-lg-6"><div class="hero-visual">
          <div class="blob" style="width:340px;height:340px;background:var(--ui-blue-soft);left:12%;top:40px"></div>
          <div class="blob" style="width:160px;height:160px;background:var(--ui-sun-soft);right:6%;top:10px"></div>
          <div class="blob" style="width:120px;height:120px;background:var(--ui-mint-soft);left:4%;bottom:10px"></div>
          <div class="phone" style="left:22%;top:0">
            <div class="phone-screen">
              <div style="display:grid;grid-template-columns:1fr 1fr;gap:3px;height:190px">
                <div style="position:relative">${UI.photo(demoInc.photos[0])}<span class="ba-label" style="position:absolute;top:8px;left:50%;transform:translateX(-50%);background:#fff;font-size:9px;font-weight:800;padding:2px 8px;border-radius:99px;z-index:3">${t("Detail_Before")}</span></div>
                <div style="position:relative">${UI.photo(demoInc.photos.find(p => p.type === "After"))}<span style="position:absolute;top:8px;left:50%;transform:translateX(-50%);background:#fff;font-size:9px;font-weight:800;padding:2px 8px;border-radius:99px;z-index:3">${t("Detail_After")}</span></div>
              </div>
              <div class="p-3">
                <div class="d-flex align-items-center gap-2 mb-2"><span class="icon-circle sm vivid-mint"><i class="bi ${c.icon}"></i></span>${UI.statusBadge("Solved")}</div>
                <div class="fw-bold" style="font-size:13px">${esc(UI.catName(c))}</div>
                <div class="text-muted" style="font-size:11px">${UI.track(demoInc.id)} · Şehzadeler</div>
                <div class="mt-3" style="font-size:11px">
                  ${[["Created", "blue", "bi-send"], ["InProgress", "sun", "bi-hourglass-split"], ["Solved", "mint", "bi-check2"]].map(([k, tone, ic]) => `<div class="d-flex gap-2 align-items-center mb-2"><span class="icon-circle tone-${tone}" style="width:22px;height:22px;font-size:10px"><i class="bi ${ic}"></i></span><span class="fw-semibold">${k === "Created" ? t("History_Created") : t("Status_" + k)}</span></div>`).join("")}
                </div>
                <div class="d-flex gap-2 mt-3"><span class="btn btn-outline-dark btn-sm flex-fill" style="font-size:11px;padding:.35rem">${t("Detail_WriteMessage")}</span><span class="btn btn-primary btn-sm flex-fill" style="font-size:11px;padding:.35rem">${t("Detail_Share")}</span></div>
              </div>
            </div>
          </div>
          <div class="float-chip chip-routed" style="left:0;bottom:40px"><span class="icon-circle sm tone-blue"><i class="bi bi-send-fill"></i></span><div><div style="font-size:11px" class="text-muted">${t("Home_ChipRouted")}</div><div>${esc(UI.instName(1).replace("Büyükşehir Belediyesi", "BB"))}</div></div></div>
          <div class="float-chip chip-status" style="right:0;top:300px;animation-delay:-2s"><span class="icon-circle sm tone-mint"><i class="bi bi-check2-circle"></i></span><div><div style="font-size:11px" class="text-muted">${t("Home_ChipStatus")}</div><div>${t("Status_Solved")}</div></div></div>
          <div class="float-chip chip-rating" style="right:2%;top:40px;animation-delay:-4s"><span class="icon-circle sm tone-sun"><i class="bi bi-star-fill"></i></span><div>${t("Home_ChipRating")}</div></div>
        </div></div>
      </div></div></section>

      <section class="section pt-3"><div class="container">
        <div class="text-center mb-5"><span class="small-caps">${t("Home_HowEyebrow")}</span><h2 class="section-title mt-2">${t("Home_HowTitle")}</h2></div>
        <div class="row g-4">
          ${[["blue", "bi-camera-fill", "Snap"], ["sun", "bi-send-fill", "Send"], ["mint", "bi-check2-circle", "Solve"]].map(([tone, ic, k], i) => `
          <div class="col-md-4"><div class="step-card tone-${tone}">
            <span class="num">${i + 1}</span>
            <span class="icon-circle lg vivid-${tone} mb-4"><i class="bi ${ic}"></i></span>
            <h3>${t("Home_Step" + k)}</h3>
            <p class="mb-0" style="color:var(--ui-text);opacity:.75">${t("Home_Step" + k + "Text")}</p>
          </div></div>`).join("")}
        </div>
      </div></section>

      <section class="section"><div class="container"><div class="row g-4 align-items-center">
        <div class="col-lg-5"><span class="small-caps">${t("Home_WhyEyebrow")}</span><h2 class="section-title mt-2 mb-3">${t("Home_WhyTitle")}</h2><p class="text-muted">${t("Home_WhyText")}</p></div>
        <div class="col-lg-7"><div class="row g-3">
          ${[["violet", "bi-signpost-split", "Routing"], ["blue", "bi-clock-history", "Track"], ["mint", "bi-chat-dots", "Message"], ["coral", "bi-arrow-up-circle", "Community"]].map(([tone, ic, k]) => `
          <div class="col-sm-6"><div class="ui-card ui-card-pad h-100"><span class="icon-circle tone-${tone} mb-3"><i class="bi ${ic}"></i></span><h3 class="h6 fw-bold">${t("Home_Feat" + k)}</h3><p class="text-muted small mb-0">${t("Home_Feat" + k + "Text")}</p></div></div>`).join("")}
        </div></div>
      </div></div></section>

      <section class="section"><div class="container">
        <div class="d-flex justify-content-between align-items-end mb-4 flex-wrap gap-2"><div><span class="small-caps">${t("Home_RecentEyebrow")}</span><h2 class="section-title mt-2 mb-0">${t("Home_RecentTitle")}</h2></div><a href="#explore" class="btn btn-outline-dark">${t("Home_SeeAll")}<i class="bi bi-arrow-right"></i></a></div>
        <div class="row g-4">${recent.map(i => `<div class="col-md-6 col-lg-4">${UI.issueCard(i)}</div>`).join("")}</div>
      </div></section>

      <section class="section"><div class="container"><div class="cta-band">
        <div class="blob" style="width:260px;height:260px;background:rgba(47,107,255,.35);right:-60px;top:-80px"></div>
        <div class="blob" style="width:140px;height:140px;background:rgba(255,197,49,.25);right:180px;bottom:-60px"></div>
        <div class="row align-items-center g-4 position-relative">
          <div class="col-lg-8"><span class="badge-pill tone-sun mb-3"><i class="bi bi-megaphone-fill"></i>${t("Home_JoinEyebrow")}</span><h2 class="mb-2">${t("Home_JoinTitle")}</h2><p class="mb-0" style="color:#aab3d1">${t("Home_JoinText")}</p></div>
          <div class="col-lg-4 text-lg-end d-flex gap-2 justify-content-lg-end flex-wrap"><a href="#report" class="btn btn-primary btn-lg"><i class="bi bi-camera-fill"></i>${t("Home_CtaReport")}</a><a href="#explore" class="btn btn-lg" style="background:rgba(255,255,255,.1);color:#fff"><i class="bi bi-compass"></i>${t("Home_CtaExplore")}</a></div>
        </div>
      </div></div></section>`;
    }
  });

  // ---------- FAQ ----------
  UI.route("faq", {
    title: () => t("Nav_Faq"),
    render() {
      const qs = [1, 2, 3, 4, 5, 6, 7, 8];
      return `<div class="container container-narrow" style="--narrow-width:860px">
        <div class="page-head text-center"><span class="small-caps">${t("Faq_Eyebrow")}</span><h1 class="mt-2">${t("Faq_Title")}</h1><p class="text-muted mt-2">${t("Faq_Lead")}</p></div>
        <div class="accordion faq" id="faqAcc">${qs.map(i => `
          <div class="accordion-item"><h2 class="accordion-header"><button class="accordion-button ${i === 1 ? "" : "collapsed"}" type="button" data-bs-toggle="collapse" data-bs-target="#fq${i}" aria-expanded="${i === 1}">${t("Faq_Q" + i)}</button></h2>
          <div id="fq${i}" class="accordion-collapse collapse ${i === 1 ? "show" : ""}" data-bs-parent="#faqAcc"><div class="accordion-body">${t("Faq_A" + i)}</div></div></div>`).join("")}
        </div>
        <div class="ui-card ui-card-pad mt-4 d-flex flex-wrap gap-3 align-items-center justify-content-between"><div><div class="fw-bold">${t("Faq_More")}</div><div class="text-muted small">${t("Faq_MoreText")}</div></div><a href="#contact" class="btn btn-primary">${t("Nav_Contact")}</a></div>
      </div>`;
    }
  });

  // ---------- Contact ----------
  UI.route("contact", {
    title: () => t("Nav_Contact"),
    render() {
      const u = S.user;
      return `<div class="container container-narrow" style="--narrow-width:1040px">
        <div class="page-head"><span class="small-caps">${t("Contact_Eyebrow")}</span><h1 class="mt-2">${t("Contact_Title")}</h1><p class="text-muted mt-2 mb-0">${t("Contact_Lead")}</p></div>
        <div class="row g-4">
          <div class="col-lg-7 d-flex"><div class="ui-card ui-card-pad contact-box" id="contactBox">
            <form id="contactForm" novalidate class="contact-form">
              <div class="row g-3 contact-fields">
                <div class="col-sm-6"><label class="form-label" for="cName">${t("Field_FullName")}</label><input class="form-control" id="cName" value="${esc(u?.name || "")}" maxlength="100"><div class="invalid-msg">${t("Validation_Required")}</div></div>
                <div class="col-sm-6"><label class="form-label" for="cEmail">${t("Field_Email")}</label><input class="form-control" id="cEmail" type="email" value="${esc(u?.email || "")}"><div class="invalid-msg">${t("Validation_Email")}</div></div>
                <div class="col-12"><label class="form-label" for="cSubj">${t("Field_Subject")}</label><input class="form-control" id="cSubj" maxlength="150"><div class="invalid-msg">${t("Validation_Required")}</div></div>
              </div>
              <div class="contact-msg mt-3"><label class="form-label" for="cBody">${t("Field_Message")}</label><textarea class="form-control" id="cBody" rows="5" maxlength="2000"></textarea><div class="invalid-msg">${t("Validation_Required")}</div></div>
              <button class="btn btn-primary btn-lg mt-4 w-100" type="submit"><i class="bi bi-send-fill"></i>${t("Common_Send")}</button>
            </form></div></div>
          <div class="col-lg-5 d-flex flex-column gap-3 contact-side">
            <div class="ui-card ui-card-pad d-flex gap-3"><span class="icon-circle vivid-blue"><i class="bi bi-envelope-fill"></i></span><div style="min-width:0"><div class="fw-bold">${t("Contact_EmailTitle")}</div><div class="text-muted small">${t("Contact_EmailText")}</div><a href="mailto:urbanissue.io@gmail.com" class="small fw-bold d-inline-block mt-1 text-break">urbanissue.io@gmail.com</a></div></div>
            ${[["blue", "bi-question-circle", "Contact_FaqTitle", "Contact_FaqText", "#faq", "Nav_Faq"], ["mint", "bi-buildings", "Contact_InstTitle", "Contact_InstText"], ["sun", "bi-geo-alt", "Contact_AreaTitle", "Contact_AreaText"]].map(([tone, ic, h, p, href, l]) => `
            <div class="ui-card ui-card-pad d-flex gap-3"><span class="icon-circle tone-${tone}"><i class="bi ${ic}"></i></span><div><div class="fw-bold">${t(h)}</div><div class="text-muted small">${t(p)}</div>${href ? `<a href="${href}" class="small fw-bold d-inline-block mt-1">${t(l)} →</a>` : ""}</div></div>`).join("")}
          </div>
        </div></div>`;
    },
    mount() {
      document.getElementById("contactForm").onsubmit = e => {
        e.preventDefault();
        const g = id => document.getElementById(id);
        let ok = UI.setInvalid(g("cName"), !g("cName").value.trim());
        ok = UI.setInvalid(g("cEmail"), !UI.emailOk(g("cEmail").value.trim())) && ok;
        ok = UI.setInvalid(g("cSubj"), !g("cSubj").value.trim()) && ok;
        ok = UI.setInvalid(g("cBody"), !g("cBody").value.trim()) && ok;
        if (!ok) return;
        S.db.contactMessages.unshift({ id: S.db.nextIds.contact++, name: g("cName").value.trim(), email: g("cEmail").value.trim(), subject: g("cSubj").value.trim(), body: g("cBody").value.trim(), isRead: false, at: new Date().toISOString() });
        g("contactBox").innerHTML = `<div class="empty"><span class="icon-circle tone-mint"><i class="bi bi-check2-circle"></i></span><h3 class="h5">${t("Contact_SentTitle")}</h3><p class="text-muted">${t("Contact_SentText")}</p><button class="btn btn-outline-dark" onclick="UI.render()">${t("Contact_SendAnother")}</button></div>`;
      };
    }
  });

  // ---------- Login ----------
  const authSide = () => `<div class="auth-side">
      <div class="blob" style="width:320px;height:320px;background:rgba(47,107,255,.35);right:-80px;top:-80px"></div>
      <div class="blob" style="width:180px;height:180px;background:rgba(18,184,134,.25);left:-50px;bottom:120px"></div>
      <a href="#home" class="brand text-white position-relative"><span class="brand-mark"><i class="bi bi-geo-alt-fill"></i></span>UrbanIssue</a>
      <div class="position-relative">
        <h2 class="display-6 fw-bold mb-3">${t("Home_Hero").replace("{hl}", `<span class="hl-pill" style="color:var(--ui-text)">${t("Home_HeroHighlight")}</span>`)}</h2>
        <p style="color:#aab3d1;max-width:420px">${t("Auth_SideText")}</p>
      </div>
      <div></div>
    </div>`;
  UI.route("login", {
    layout: "auth", guestOnly: true, title: () => t("Nav_Login"),
    render() {
      const demo = [["c1", "Role_Citizen", "bi-person", "blue"], ["u1", "Role_InstitutionUser", "bi-buildings", "mint"], ["a1", "Role_SuperAdmin", "bi-shield-lock", "violet"]];
      return `<div class="auth-wrap">${authSide()}
        <div class="auth-main"><div class="auth-card">
          <h1 class="h2 mb-1">${t("Auth_LoginTitle")}</h1><p class="text-muted mb-4">${t("Auth_LoginLead")}</p>
          <div id="loginErr" class="alert alert-danger rounded-4 py-2 small d-none" role="alert"></div>
          <form id="loginForm" novalidate>
            <div class="mb-3"><label class="form-label" for="lEmail">${t("Field_Email")}</label><input class="form-control" id="lEmail" type="email" autocomplete="username" placeholder="ornek@eposta.com"><div class="invalid-msg">${t("Validation_Email")}</div></div>
            <div class="mb-2"><label class="form-label" for="lPass">${t("Field_Password")}</label>
              <div class="position-relative"><input class="form-control pe-5" id="lPass" type="password" autocomplete="current-password"><button type="button" class="btn p-0 position-absolute top-50 end-0 translate-middle-y me-3 text-muted" data-toggle-pass="lPass" aria-label="${t("Auth_ShowPassword")}"><i class="bi bi-eye"></i></button></div>
              <div class="invalid-msg">${t("Validation_Required")}</div></div>
            <div class="d-flex justify-content-between align-items-center mb-4"><div class="form-check"><input class="form-check-input" type="checkbox" id="lRem" checked><label class="form-check-label small" for="lRem">${t("Auth_Remember")}</label></div><span class="small text-muted" title="${esc(t("Faq_A7"))}">${t("Auth_Forgot")}</span></div>
            <button class="btn btn-primary btn-lg w-100" type="submit">${t("Nav_Login")}</button>
          </form>
          <p class="text-center text-muted mt-3 small">${t("Auth_NoAccount")} <a href="#register" class="fw-bold">${t("Nav_Register")}</a></p>
          <div class="mt-4 pt-4 border-top"><div class="small-caps mb-2">${t("Auth_DemoAccounts")}</div>
            <div class="d-flex flex-column gap-2">${demo.map(([id, role, ic, tone]) => { const u = UI.user(id); return `
              <button class="demo-acc" data-demo-login="${id}"><span class="icon-circle sm tone-${tone}"><i class="bi ${ic}"></i></span><span class="flex-grow-1"><span class="d-block fw-bold small">${t(role)}</span><span class="d-block text-muted" style="font-size:12px">${esc(u.email)}${u.institutionId ? " · " + esc(UI.instName(u.institutionId)) : ""}</span></span><i class="bi bi-arrow-right text-muted"></i></button>`; }).join("")}
            </div></div>
        </div></div></div>`;
    },
    mount() {
      const finish = u => { UI.login(u); const r = S.returnTo; S.returnTo = null; UI.go(r && r !== "login" ? r : UI.homeFor(u)); };
      document.querySelectorAll("[data-demo-login]").forEach(b => b.onclick = () => finish(UI.user(b.dataset.demoLogin)));
      bindPassToggles();
      document.getElementById("loginForm").onsubmit = e => {
        e.preventDefault();
        const em = document.getElementById("lEmail"), pw = document.getElementById("lPass"), err = document.getElementById("loginErr");
        let ok = UI.setInvalid(em, !UI.emailOk(em.value.trim()));
        ok = UI.setInvalid(pw, !pw.value) && ok;
        if (!ok) return;
        const u = S.db.users.find(x => x.email.toLowerCase() === em.value.trim().toLowerCase());
        if (!u) { err.textContent = t("Auth_Invalid"); err.classList.remove("d-none"); return; }
        if (!u.active) { err.textContent = t("Auth_Inactive"); err.classList.remove("d-none"); return; }
        finish(u);
      };
    }
  });
  function bindPassToggles() {
    document.querySelectorAll("[data-toggle-pass]").forEach(b => b.onclick = () => {
      const i = document.getElementById(b.dataset.togglePass);
      i.type = i.type === "password" ? "text" : "password";
      b.innerHTML = `<i class="bi ${i.type === "password" ? "bi-eye" : "bi-eye-slash"}"></i>`;
    });
  }
  UI.bindPassToggles = bindPassToggles;
  UI.passRules = id => `<div class="small mt-2 d-flex flex-wrap gap-3" id="${id}">
      <span data-r="len"><i class="bi bi-circle me-1"></i>${t("Pass_RuleLength")}</span><span data-r="let"><i class="bi bi-circle me-1"></i>${t("Pass_RuleLetter")}</span><span data-r="dig"><i class="bi bi-circle me-1"></i>${t("Pass_RuleDigit")}</span></div>`;
  UI.bindPassRules = (inputId, rulesId) => {
    const i = document.getElementById(inputId), box = document.getElementById(rulesId);
    const upd = () => {
      const v = i.value;
      const st = { len: v.length >= 8, let: /[a-zA-ZçğıöşüÇĞİÖŞÜ]/.test(v), dig: /\d/.test(v) };
      Object.keys(st).forEach(k => { const el = box.querySelector(`[data-r="${k}"]`); el.style.color = st[k] ? "var(--ui-mint-ink)" : "var(--ui-muted)"; el.querySelector("i").className = "bi me-1 " + (st[k] ? "bi-check-circle-fill" : "bi-circle"); });
    };
    i.addEventListener("input", upd); upd();
  };

  // ---------- Register ----------
  UI.route("register", {
    layout: "auth", guestOnly: true, title: () => t("Nav_Register"),
    render() {
      return `<div class="auth-wrap">${authSide()}
        <div class="auth-main"><div class="auth-card">
          <span class="badge-pill tone-blue mb-3"><i class="bi bi-person"></i>${t("Auth_CitizenOnly")}</span>
          <h1 class="h2 mb-1">${t("Auth_RegisterTitle")}</h1><p class="text-muted mb-4">${t("Auth_RegisterLead")}</p>
          <form id="regForm" novalidate>
            <div class="mb-3"><label class="form-label" for="rName">${t("Field_FullName")}</label><input class="form-control" id="rName" maxlength="100" autocomplete="name"><div class="invalid-msg">${t("Validation_Required")}</div></div>
            <div class="mb-3"><label class="form-label" for="rEmail">${t("Field_Email")}</label><input class="form-control" id="rEmail" type="email" autocomplete="email"><div class="invalid-msg" id="rEmailMsg">${t("Validation_Email")}</div></div>
            <div class="mb-3"><label class="form-label" for="rPass">${t("Field_Password")}</label>
              <div class="position-relative"><input class="form-control pe-5" id="rPass" type="password" autocomplete="new-password"><button type="button" class="btn p-0 position-absolute top-50 end-0 translate-middle-y me-3 text-muted" data-toggle-pass="rPass" aria-label="${t("Auth_ShowPassword")}"><i class="bi bi-eye"></i></button></div>
              ${UI.passRules("rRules")}</div>
            <div class="mb-3"><label class="form-label" for="rPass2">${t("Field_PasswordConfirm")}</label><input class="form-control" id="rPass2" type="password" autocomplete="new-password"><div class="invalid-msg">${t("Validation_PasswordMatch")}</div></div>
            <div class="form-check mb-4 p-3 rounded-4" style="background:#fff;border:1px solid var(--ui-border);padding-left:2.5rem!important"><input class="form-check-input" type="checkbox" id="rKvkk"><label class="form-check-label small" for="rKvkk">${t("Auth_Kvkk")}</label><div class="invalid-msg">${t("Validation_Kvkk")}</div></div>
            <button class="btn btn-primary btn-lg w-100" type="submit">${t("Auth_CreateAccount")}</button>
          </form>
          <p class="text-center text-muted mt-3 small">${t("Auth_HaveAccount")} <a href="#login" class="fw-bold">${t("Nav_Login")}</a></p>
        </div></div></div>`;
    },
    mount() {
      bindPassToggles();
      UI.bindPassRules("rPass", "rRules");
      document.getElementById("regForm").onsubmit = e => {
        e.preventDefault();
        const g = id => document.getElementById(id);
        let ok = UI.setInvalid(g("rName"), !g("rName").value.trim());
        const email = g("rEmail").value.trim();
        const exists = S.db.users.some(u => u.email.toLowerCase() === email.toLowerCase());
        g("rEmailMsg").textContent = exists ? t("Validation_EmailTaken") : t("Validation_Email");
        ok = UI.setInvalid(g("rEmail"), !UI.emailOk(email) || exists) && ok;
        const pOk = UI.passwordOk(g("rPass").value);
        g("rPass").classList.toggle("is-invalid", !pOk);
        if (!pOk) { g("rRules").style.fontWeight = "700"; ok = false; }
        ok = UI.setInvalid(g("rPass2"), !g("rPass2").value || g("rPass2").value !== g("rPass").value) && ok;
        const kv = g("rKvkk").checked;
        g("rKvkk").closest(".form-check").classList.toggle("show-invalid", !kv);
        if (!kv) ok = false;
        if (!ok) return;
        const u = { id: "n" + S.db.nextIds.user++, role: "Citizen", name: g("rName").value.trim(), email, phone: "", lang: S.lang, active: true, createdAt: new Date().toISOString() };
        S.db.users.push(u);
        UI.login(u, true);
        UI.toast(t("Auth_Registered"));
        UI.go("report");
      };
    }
  });

  // ---------- Explore ----------
  // tab: "open" = Aktif (open issues), "solved" = Çözülenler (most recently solved first, no selector). Rejected issues are in neither tab.
  // sort (Aktif tab only): "new" = newest (default), "top" = most supported.
  const EX = S.view.explore = { district: "", cat: "", tab: "open", sort: "new", shown: 12 };
  const filterBar = (mode) => `
    <div class="d-flex flex-wrap gap-2 align-items-center mb-4 ex-filters">
      <div class="seg" id="exView" role="tablist">
        <button class="${mode === "feed" ? "active" : ""}" data-go="explore"><i class="bi bi-grid"></i>${t("Explore_Feed")}</button>
        <button class="${mode === "map" ? "active" : ""}" data-go="explore-map"><i class="bi bi-map"></i>${t("Explore_Map")}</button>
      </div>
      <select class="form-select" id="exCity" style="width:auto;min-width:130px" aria-label="${t("Field_City")}" disabled><option>Manisa</option></select>
      <select class="form-select" id="exDist" style="width:auto;min-width:150px" aria-label="${t("Field_District")}"><option value="">${t("Explore_AllDistricts")}</option>${S.db.districts.map(d => `<option value="${d.id}" ${String(EX.district) === String(d.id) ? "selected" : ""}>${esc(d.name)}</option>`).join("")}</select>
      <select class="form-select" id="exCat" style="width:auto" aria-label="${t("Field_Category")}"><option value="">${t("Explore_AllCategories")}</option>${S.db.categories.filter(c => c.active).map(c => `<option value="${c.id}" ${String(EX.cat) === String(c.id) ? "selected" : ""}>${esc(UI.catName(c))}</option>`).join("")}</select>
      <div class="seg" id="exTab" role="tablist">${[["open", "bi-arrow-up-circle"], ["solved", "bi-check2-circle"]].map(([k, ic]) => `<button data-tab="${k}" role="tab" aria-selected="${EX.tab === k}" class="${EX.tab === k ? "active" : ""}"><i class="bi ${ic}"></i>${t("Explore_Tab_" + k)}</button>`).join("")}</div>
      ${mode === "feed" && EX.tab === "open" ? `<select class="form-select ms-lg-auto" id="exSort" style="width:auto;min-width:220px" aria-label="${t("Explore_Sort")}"><option value="new" ${EX.sort === "new" ? "selected" : ""}>${t("Explore_SortNew")}</option><option value="top" ${EX.sort === "top" ? "selected" : ""}>${t("Explore_SortTop")}</option></select>` : ""}
    </div>`;
  const filtered = () => {
    let l = pub();
    if (EX.district) l = l.filter(i => i.districtId === Number(EX.district));
    if (EX.cat) l = l.filter(i => i.categoryId === Number(EX.cat));
    if (EX.tab === "solved") return l.filter(i => i.status === "Solved").sort((a, b) => b.solvedAt.localeCompare(a.solvedAt));
    l = l.filter(i => UI.isOpen(i.status));
    return l.sort(EX.sort === "top" ? (a, b) => UI.supportCount(b) - UI.supportCount(a) || b.createdAt.localeCompare(a.createdAt) : (a, b) => b.createdAt.localeCompare(a.createdAt));
  };
  const bindFilters = () => {
    document.querySelectorAll("[data-go]").forEach(b => b.onclick = () => UI.go(b.dataset.go));
    const ch = () => { EX.shown = 12; UI.rerender(); };
    document.getElementById("exDist").onchange = e => { EX.district = e.target.value; ch(); };
    document.getElementById("exCat").onchange = e => { EX.cat = e.target.value; ch(); };
    document.querySelectorAll("#exTab [data-tab]").forEach(b => b.onclick = () => { EX.tab = b.dataset.tab; ch(); });
    const so = document.getElementById("exSort"); if (so) so.onchange = e => { EX.sort = e.target.value; ch(); };
  };
  const exploreHead = () => `<div class="page-head d-flex flex-wrap justify-content-between align-items-end gap-3"><div><span class="small-caps">${t("Explore_Eyebrow")}</span><h1 class="mt-2">${t("Explore_Title")}</h1><p class="text-muted mb-0 mt-1">${t("Explore_Lead")}</p></div></div>`;
  UI.route("explore", {
    title: () => t("Explore_Title"),
    render() {
      const l = filtered();
      return `<div class="container">${exploreHead()}${filterBar("feed")}
        <div class="small text-muted fw-semibold mb-3">${t("Explore_Count", { n: l.length })} · ${t(EX.tab === "solved" ? "Explore_SolvedHint" : "Explore_OpenHint")}</div>
        ${l.length ? `<div class="row g-4">${l.slice(0, EX.shown).map(i => `<div class="col-sm-6 col-lg-4 col-xl-3">${UI.issueCard(i)}</div>`).join("")}</div>
          ${l.length > EX.shown ? `<div class="text-center mt-4"><button class="btn btn-outline-dark btn-lg" id="exMore"><i class="bi bi-arrow-down-circle"></i>${t("Explore_LoadMore")}</button></div>` : ""}`
          : `<div class="ui-card">${UI.empty("bi-search", t("Explore_EmptyTitle"), t("Explore_EmptyText"))}</div>`}
      </div>`;
    },
    mount() {
      bindFilters();
      const m = document.getElementById("exMore");
      if (m) m.onclick = () => { EX.shown += 12; UI.rerender(); };
    }
  });
  UI.route("explore-map", {
    title: () => t("Explore_Map"),
    render() {
      return `<div class="container">${exploreHead()}${filterBar("map")}
        <div class="position-relative"><div class="map tall" id="exMap"></div></div>
        <div class="legend-row mt-3">${UI.STATUS.map(s => `<span><span class="d dot-${s}"></span>${t("Status_" + s)}</span>`).join("")}</div></div>`;
    },
    mount() {
      bindFilters();
      const map = UI.makeMap(document.getElementById("exMap"), { scroll: true });
      UI.addIncidentMarkers(map, filtered().slice(0, 500), i => "explore-" + i.id);
    }
  });

  // ---------- Public details ----------
  UI.route("explore-:id", {
    title: id => UI.track(id),
    render(id) {
      const inc = UI.inc(id);
      if (!inc || !inc.isPublic) return null;
      const c = UI.cat(inc.categoryId);
      const owner = UI.user(inc.citizenId);
      const me = S.user;
      const isOwner = me && me.id === inc.citizenId;
      const supported = me && inc.supporters.includes(me.id);
      const isClosed = inc.status === "Solved" || inc.status === "Rejected";
      const canInteract = me && me.role === "Citizen";
      const tab = S.view.dtab && S.view.dtab.id === inc.id ? S.view.dtab.tab : "overview";
      const tabs = UI.detailTabs([["overview", "bi-info-circle", t("Detail_TabOverview")], ["comments", "bi-chat-quote", t("Detail_Comments"), inc.comments.length], ["history", "bi-clock-history", t("Detail_TabHistory")]], tab);
      return `<div class="container container-narrow" style="--narrow-width:760px">
        <div class="pt-3">${UI.baHeader(inc, "explore")}</div>
        ${inc.status === "Solved" ? `<div class="celebrate mt-4">${UI.celebrateSVG(84)}<div class="flex-grow-1"><h2 class="h4 mb-1">${t("Detail_SolvedTitle")}</h2><div class="text-muted">${t("Detail_SolvedPublic", { inst: esc(UI.instName(inc.institutionId)) })}</div></div><button class="btn btn-success" data-share><i class="bi bi-share-fill"></i>${t("Detail_ShareSolution")}</button></div>` : ""}
        <div class="ui-card ui-card-pad mt-3">
          ${UI.summaryLine(inc, true)}
          <hr class="my-3" style="border-color:var(--ui-border)">
          <div class="d-flex align-items-center justify-content-between gap-3 flex-wrap">
            <div class="d-flex align-items-center gap-2 small text-muted min-w-0">${UI.avatar(owner.name, "")}<span>${t("Detail_ReportedBy")} <b class="text-body">${esc(UI.shortName(owner.name))}</b> · ${UI.relTime(inc.createdAt)}</span></div>
            <div class="d-flex align-items-center gap-2">${UI.voteBtn(inc, true)}<span class="small text-muted fw-semibold">${t("Detail_SupportCount")}</span></div>
          </div>
          ${isClosed ? `<div class="small text-muted mt-2"><i class="bi bi-lock me-1"></i>${t("Detail_SupportClosed")}</div>` : isOwner ? `<div class="small text-muted mt-2">${t("Detail_CannotSupportOwn")}</div>` : ""}
        </div>
        <div class="mt-3">${tabs}</div>
        <div class="mt-3" data-dpanel="overview">
          <div class="ui-card ui-card-pad"><div class="small-caps mb-2">${t("Detail_Description")}</div><p class="mb-0" style="font-size:1.05rem;line-height:1.6">${esc(inc.description)}</p></div>
          <div class="ui-card overflow-hidden mt-3"><div class="map mini border-0 rounded-0" id="dMap"></div><div class="p-3 small"><i class="bi bi-geo-alt-fill me-1" style="color:var(--ui-coral)"></i>${esc(inc.address)}</div></div>
        </div>
        <div class="mt-3" data-dpanel="comments" hidden>
          <div class="ui-card ui-card-pad">
            <h2 class="h5 mb-3">${t("Detail_Comments")} <span class="text-muted fw-semibold">(${inc.comments.length})</span></h2>
            ${inc.comments.length ? inc.comments.map(cm => { const cu = UI.user(cm.userId); const mine = me && me.id === cm.userId; return `<div class="comment">${UI.avatar(cu.name)}<div class="flex-grow-1"><div class="d-flex justify-content-between gap-2"><span class="fw-bold small">${esc(UI.shortName(cu.name))}${cm.userId === inc.citizenId ? ` <span class="badge-pill tone-blue ms-1" style="font-size:10px;padding:.1rem .45rem">${t("Detail_Owner")}</span>` : ""}</span><span class="small text-muted">${UI.relTime(cm.at)}</span></div><div class="mt-1">${esc(cm.body)}</div>${mine ? `<button class="btn btn-link p-0 small text-danger mt-1" data-del-comment="${cm.id}"><i class="bi bi-trash3 me-1"></i>${t("Common_Delete")}</button>` : ""}</div></div>`; }).join("") : `<div class="chat-empty">${t("Detail_NoComments")}</div>`}
            ${canInteract ? `<form id="cmForm" class="mt-3 d-flex gap-2"><label class="visually-hidden" for="cmBody">${t("Detail_WriteComment")}</label><input class="form-control" id="cmBody" maxlength="500" placeholder="${t("Detail_WriteComment")}"><button class="btn btn-primary"><i class="bi bi-send-fill"></i></button></form>`
              : `<div class="mt-3 p-3 rounded-4 tone-blue small d-flex justify-content-between align-items-center gap-2 flex-wrap"><span><i class="bi bi-lock me-1"></i>${me ? t("Detail_CitizensOnly") : t("Detail_LoginToComment")}</span>${!me ? `<a href="#login" class="fw-bold">${t("Nav_Login")} →</a>` : ""}</div>`}
          </div>
        </div>
        <div class="mt-3" data-dpanel="history" hidden>
          <div class="ui-card ui-card-pad"><h2 class="h6 fw-bold mb-3">${t("Detail_Timeline")}</h2>${UI.timeline(inc, false)}</div>
        </div>
        <div class="action-bar"><div class="d-flex gap-2" style="max-width:520px;margin-left:auto">
          ${isOwner ? `<a href="#issue-${inc.id}" class="btn btn-outline-dark"><i class="bi bi-chat-dots"></i>${t("Detail_OpenMine")}</a>` : `<button class="btn btn-outline-dark support-btn ${supported ? "on" : ""}" id="supBtn" ${isOwner || isClosed ? "disabled" : ""}${isClosed ? ` title="${esc(t("Detail_SupportClosed"))}"` : ""}><i class="bi ${isClosed ? "bi-lock-fill" : supported ? "bi-arrow-up-circle-fill" : "bi-arrow-up-circle"}"></i>${isClosed ? t("Detail_SupportClosedBtn") : supported ? t("Detail_Supported_Btn") : t("Detail_Support")}</button>`}
          <button class="btn btn-primary" data-share><i class="bi bi-share-fill"></i>${t("Detail_Share")}</button></div></div>
      </div>`;
    },
    mount(id) {
      const inc = UI.inc(id);
      UI.mountBA(inc);
      const map = UI.makeMap(document.getElementById("dMap"), { static: true, lat: inc.lat, lng: inc.lng, zoom: 15 });
      L.marker([inc.lat, inc.lng], { icon: UI.pinIcon(UI.STATUS_TONE[inc.status], UI.cat(inc.categoryId).icon, true), interactive: false }).addTo(map);
      UI.mountDetailTabs(inc.id, "overview", k => { if (k === "overview") map.invalidateSize(); });
      document.querySelectorAll("[data-share]").forEach(b => b.onclick = () => UI.share(inc));
      const sup = () => {
        if (inc.status === "Solved" || inc.status === "Rejected") return UI.toast(t("Detail_SupportClosed"), "info");
        if (!S.user) { S.returnTo = "explore-" + id; UI.toast(t("Auth_LoginRequired"), "info"); return UI.go("login"); }
        if (S.user.role !== "Citizen") return UI.toast(t("Detail_CitizensOnly"), "warn");
        const on = UI.toggleSupport(inc);
        UI.toast(on ? t("Detail_Supported") : t("Detail_Unsupported"), on ? "ok" : "info");
        UI.rerender();
      };
      ["supBtn"].forEach(b => { const el = document.getElementById(b); if (el) el.onclick = sup; });
      const f = document.getElementById("cmForm");
      if (f) f.onsubmit = e => { e.preventDefault(); const v = document.getElementById("cmBody").value.trim(); if (!v) return; UI.addComment(inc, v); UI.toast(t("Detail_CommentAdded")); UI.rerender(); };
      document.querySelectorAll("[data-del-comment]").forEach(b => b.onclick = async () => {
        if (!(await UI.confirm(t("Detail_DeleteCommentQ"), t("Common_Delete"), true))) return;
        inc.comments = inc.comments.filter(c => String(c.id) !== b.dataset.delComment); UI.toast(t("Detail_CommentDeleted"), "info"); UI.rerender();
      });
    }
  });

  UI.route("404", { render: () => null });

  // ---------- Role guide / role switcher (demo only) ----------
  UI.demoPanel = () => {
    const opts = [
      [null, "bi-person-x", "coral", t("Role_Guest"), t("Demo_GuestDesc")],
      ["c1", "bi-person", "blue", t("Role_Citizen") + " — Elif Yılmaz", t("Demo_CitizenDesc")],
      ["u1", "bi-buildings", "mint", t("Role_InstitutionUser") + " — " + UI.instName(1), "Ahmet Demir"],
      ["u2", "bi-buildings", "mint", t("Role_InstitutionUser") + " — " + UI.instName(2), "Selin Aydın"],
      ["u6", "bi-sign-turn-right", "coral", t("Role_InstitutionUser") + " — " + UI.instName(6), "Murat Yıldız"],
      ["a1", "bi-shield-lock", "violet", t("Role_SuperAdmin"), t("Demo_AdminDesc")]
    ];
    const steps = [1, 2, 3, 4, 5, 6];
    const m = UI.modal(`<i class="bi bi-magic me-2" style="color:var(--ui-blue)"></i>${t("Demo_Title")}`, `
      <div class="small-caps mb-2">${t("Demo_SwitchRole")}</div>
      <div class="d-flex flex-column gap-2 mb-4">${opts.map(([id, ic, tone, title, desc]) => `
        <button class="role-opt ${(S.user?.id || null) === id ? "active" : ""}" data-role="${id || ""}"><span class="icon-circle sm tone-${tone}"><i class="bi ${ic}"></i></span><span class="flex-grow-1"><span class="d-block fw-bold small">${esc(title)}</span><span class="d-block text-muted" style="font-size:12px">${esc(desc)}</span></span>${(S.user?.id || null) === id ? `<i class="bi bi-check-circle-fill" style="color:var(--ui-blue)"></i>` : ""}</button>`).join("")}</div>
      <div class="small-caps mb-2">${t("Demo_Scenario")}</div>
      <ol class="small ps-3 mb-0" style="line-height:1.7">${steps.map(i => `<li>${t("Demo_Step" + i)}</li>`).join("")}</ol>`, null, "");
    m.querySelectorAll("[data-role]").forEach(b => b.onclick = () => {
      const id = b.dataset.role;
      UI.closeModal();
      if (!id) { S.user = null; UI.toast(t("Auth_LoggedOut"), "info"); UI.go("home"); return; }
      const u = UI.user(id); UI.login(u); UI.go(UI.homeFor(u));
    });
  };
})();
