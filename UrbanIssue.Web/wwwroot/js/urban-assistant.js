/* UrbanIssue — the assistant is asked as soon as the description step is left, so its category is usually ready when the
   category step opens. It is shown as a card and preselected; the citizen can pick another one. */
(() => {
    "use strict";
    const card = document.getElementById("urbanCard");
    const step = card?.closest(".wiz-step");
    if (!card || !step) return;
    const byId = (id) => document.getElementById(id);
    let asked = "";
    let suggested = null;
    let preselected = null; // the category this script chose, so that a newer suggestion may replace it but never the citizen's choice

    // Re-encode the first photo, so the original file and its EXIF data stay on the device.
    async function thumbnail(file) {
        const bitmap = await createImageBitmap(file);
        const canvas = document.createElement("canvas");
        const scale = Math.min(1, 900 / Math.max(bitmap.width, bitmap.height));
        canvas.width = Math.max(1, Math.round(bitmap.width * scale));
        canvas.height = Math.max(1, Math.round(bitmap.height * scale));
        canvas.getContext("2d").drawImage(bitmap, 0, 0, canvas.width, canvas.height);
        bitmap.close();
        return new Promise((resolve) => canvas.toBlob(resolve, "image/jpeg", 0.8));
    }

    const option = () => suggested && document.querySelector('[data-cat="' + suggested + '"]');

    const isChosen = (button) => button?.getAttribute("aria-checked") === "true";

    // only while the category step is open, so the wizard's duplicate check runs for what is on screen
    function preselect() {
        const choice = option();
        if (!choice || !step.classList.contains("active")) return;
        document.querySelectorAll("[data-cat]").forEach((button) => button.classList.toggle("suggested", button === choice));
        const current = document.querySelector('[data-cat][aria-checked="true"]');
        if (!current || (current.dataset.cat === preselected && current !== choice)) {
            preselected = choice.dataset.cat;
            choice.click();
        }
    }

    function mark() {
        const chosen = isChosen(option());
        card.classList.toggle("chosen", chosen);
        card.querySelector(".ai-suggest-action").textContent = chosen ? card.dataset.chosen : card.dataset.choose;
    }

    async function suggest() {
        const description = byId("wDesc").value.trim();
        const file = byId("photosInput").files[0];
        const key = [description, file?.name, file?.size].join("|");
        if (!description || key === asked) { preselect(); mark(); return; }
        asked = key;
        suggested = null;
        card.hidden = true;
        document.querySelectorAll("[data-cat].suggested").forEach((button) => button.classList.remove("suggested"));
        try {
            const data = new FormData();
            data.set("__RequestVerificationToken", window.UrbanIssue.csrfToken());
            data.set("question", description);
            data.set("district", byId("wDist").value);
            data.set("road", byId("fRoad").value);
            if (file) data.set("photo", await thumbnail(file), "report.jpg");
            const response = await fetch(card.dataset.url, { method: "POST", body: data });
            if (!response.ok || key !== asked) return;
            const reply = await response.json();
            suggested = reply.categoryId;
            const choice = option();
            if (!choice) return;
            card.querySelector(".ai-suggest-icon").replaceChildren(choice.querySelector(".cat-chip").cloneNode(true));
            card.querySelector(".ai-suggest-name").textContent = reply.text;
            card.querySelector(".ai-suggest-hint").textContent = reply.hint || "";
            card.hidden = false;
            preselect();
            mark();
        } catch { /* no suggestion: the list below works as always */ }
    }

    card.addEventListener("click", () => { option()?.click(); mark(); });
    document.querySelectorAll("[data-cat]").forEach((button) => button.addEventListener("click", () => setTimeout(mark)));
    new MutationObserver(() => { if (step.classList.contains("active")) suggest(); })
        .observe(step, { attributes: true, attributeFilter: ["class"] });

    const describe = document.querySelector('.wiz-step[data-step="2"]');
    let describing = describe?.classList.contains("active");
    if (describe) {
        new MutationObserver(() => {
            const active = describe.classList.contains("active");
            if (describing && !active) suggest();
            describing = active;
        }).observe(describe, { attributes: true, attributeFilter: ["class"] });
    }
})();
