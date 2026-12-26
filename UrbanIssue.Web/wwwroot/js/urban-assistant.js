(() => {
    const byId = id => document.getElementById(id);
    const suggest = byId("urbanSuggest");
    if (!suggest) return;
    const fail = suggest.dataset.error;
    async function ask(data) {
        const response = await fetch(suggest.dataset.url, { method: "POST", body: data });
        if (!response.ok) throw new Error();
        return response.json();
    }
    // Re-encode the first image so the original file and its EXIF data stay local.
    async function thumbnail(file) {
        const bitmap = await createImageBitmap(file);
        const canvas = document.createElement("canvas");
        const scale = Math.min(1, 900 / Math.max(bitmap.width, bitmap.height));
        canvas.width = Math.max(1, Math.round(bitmap.width * scale));
        canvas.height = Math.max(1, Math.round(bitmap.height * scale));
        canvas.getContext("2d").drawImage(bitmap, 0, 0, canvas.width, canvas.height);
        bitmap.close();
        return new Promise(resolve => canvas.toBlob(resolve, "image/jpeg", 0.8));
    }
    suggest.onclick = async () => {
        const result = byId("urbanResult");
        result.replaceChildren();
        suggest.disabled = true;
        try {
            const data = new FormData();
            data.set("__RequestVerificationToken", window.UrbanIssue.csrfToken());
            data.set("question", byId("wDesc").value);
            data.set("district", byId("wDist").value);
            data.set("road", byId("fRoad").value);
            if (byId("urbanCloud")?.checked) {
                data.set("cloud", "true");
                const file = byId("photosInput").files[0];
                if (file && byId("urbanPhoto").checked) data.set("photo", await thumbnail(file), "report.jpg");
            }
            const reply = await ask(data);
            result.textContent = reply.text;
            const option = document.querySelector('[data-cat="' + reply.categoryId + '"]');
            if (option) {
                const apply = document.createElement("button");
                apply.type = "button";
                apply.className = "btn btn-sm btn-primary ms-2";
                apply.textContent = suggest.dataset.apply;
                apply.onclick = () => { option.click(); apply.remove(); };
                result.append(apply);
            }
        } catch { result.textContent = fail; }
        finally { suggest.disabled = false; }
    };
})();
