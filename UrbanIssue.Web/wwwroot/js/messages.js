/* UrbanIssue — Messages page: the newest message in view, and no empty or double sends (PROJECT_PLAN 6.6). */
(function () {
  "use strict";

  const chat = document.getElementById("chat");
  if (chat) chat.scrollTop = chat.scrollHeight;

  const form = document.getElementById("msgForm");
  const body = document.getElementById("msgBody");
  if (form && body) {
    form.addEventListener("submit", (e) => {
      if (!body.value.trim()) { e.preventDefault(); body.focus(); return; } // an empty message is not sent
      form.querySelector("button[type=submit]").disabled = true; // no double send
    });
  }
})();
