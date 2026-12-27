/* UrbanIssue — when the category step opens, the assistant proposes a category as a card; a tap chooses it. */
(() => {
    "use strict";
    const card = document.getElementById("urbanCard");
    const step = card?.closest(".wiz-step");
    if (!card || !step) return;
    const byId = (id) => document.getElementById(id);
    let asked = "";
    let suggested = null;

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

    function mark() {
        const chosen = option()?.getAttribute("aria-checked") === "true" || option()?.classList.contains("selected");
        card.classList.toggle("chosen", !!chosen);
        card.querySelector(".ai-suggest-action").textContent = chosen ? card.dataset.chosen : card.dataset.choose;
    }

    async function suggest() {
        const description = byId("wDesc").value.trim();
        const file = byId("photosInput").files[0];
        const key = [description, byId("wDist").value, file?.name, file?.size].join("|");
        if (!description || key === asked) { mark(); return; }
        asked = key;
        suggested = null;
        card.hidden = true;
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
            mark();
        } catch { /* no suggestion: the list below works as always */ }
    }

    card.addEventListener("click", () => { option()?.click(); mark(); });
    document.querySelectorAll("[data-cat]").forEach((button) => button.addEventListener("click", () => setTimeout(mark)));
    new MutationObserver(() => { if (step.classList.contains("active")) suggest(); })
        .observe(step, { attributes: true, attributeFilter: ["class"] });
})();
