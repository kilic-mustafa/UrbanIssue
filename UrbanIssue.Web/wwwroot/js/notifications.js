/* UrbanIssue — notification bell (shared by the public layout and the panel layout).
   Reads the unread count from /Notifications/UnreadCount: once on load and then every 60 seconds. */
(function () {
  "use strict";

  const url = document.body.dataset.unreadUrl;
  if (!url) return; // not signed in

  function badge(selector, count) {
    document.querySelectorAll(selector).forEach((el) => {
      el.textContent = count > 9 ? "9+" : String(count);
      el.hidden = count <= 0;
    });
  }

  function render(count, messages) {
    badge("[data-bell-count]", count);
    badge("[data-msg-count]", messages); // the Messages button
  }

  async function refresh() {
    try {
      const response = await fetch(url, { credentials: "same-origin", headers: { "Accept": "application/json" } });
      if (!response.ok) return;
      const data = await response.json();
      render(Number(data.count) || 0, Number(data.messages) || 0);
    } catch (error) {
      /* offline or the page is closing: try again at the next tick */
    }
  }

  refresh();
  setInterval(refresh, 60000);
  document.addEventListener("visibilitychange", () => { if (!document.hidden) refresh(); });
})();
