// Admin > Portfolio: add / remove / reorder cars and fish-feed cards, photo previews, logo zoom preview.
(function () {
    "use strict";

    const form = document.getElementById("portfolioForm");
    if (!form) return;

    // Field names are Fleet[0].Model, Feeds[2].Image ...; after any change the rows are numbered again
    // so the server receives an unbroken list.
    function renumber(group) {
        const container = form.querySelector(`[data-rows="${group}"]`);
        const rows = [...container.querySelectorAll(`:scope > [data-row="${group}"]`)];
        const pattern = new RegExp(`${group}\\[\\d+\\]`, "g");
        rows.forEach((row, index) => {
            row.querySelectorAll("[name], [data-valmsg-for]").forEach(element => {
                ["name", "data-valmsg-for"].forEach(attribute => {
                    const value = element.getAttribute(attribute);
                    if (value) element.setAttribute(attribute, value.replace(pattern, `${group}[${index}]`));
                });
            });
            const number = row.querySelector("[data-row-number]");
            if (number) number.textContent = String(index + 1);
            row.querySelector('[data-row-move="-1"]').disabled = index === 0;
            row.querySelector('[data-row-move="1"]').disabled = index === rows.length - 1;
        });
        const min = Number(container.dataset.min || 0);
        const max = Number(container.dataset.max || 99);
        rows.forEach(row => { row.querySelector("[data-row-remove]").disabled = rows.length <= min; });
        const addButton = form.querySelector(`[data-row-add="${group}"]`);
        if (addButton) addButton.disabled = rows.length >= max;
        const empty = container.querySelector("[data-rows-empty]");
        if (empty) empty.hidden = rows.length > 0;
        const tab = document.querySelector(`.pf-tabs a[href="#${group === "Fleet" ? "pfCars" : "pfFeeds"}"]`);
        if (tab) tab.textContent = tab.textContent.replace(/\(\d+\)/, `(${rows.length})`);
    }

    function addRow(group) {
        const template = form.querySelector(`template[data-template="${group}"]`);
        const container = form.querySelector(`[data-rows="${group}"]`);
        const row = template.content.firstElementChild.cloneNode(true);
        const empty = container.querySelector("[data-rows-empty]");
        container.insertBefore(row, empty || null);
        renumber(group);
        row.classList.add("pf-item-new");
        row.scrollIntoView({ behavior: "smooth", block: "center" });
        const first = row.querySelector("input:not([type=hidden]):not([type=file])");
        if (first) first.focus({ preventScroll: true });
    }

    function setPhoto(slot, url) {
        const preview = slot.querySelector("[data-photo-preview]");
        const empty = slot.querySelector("[data-photo-empty]");
        if (url) {
            preview.src = url;
            preview.hidden = false;
            empty.hidden = true;
        } else {
            preview.removeAttribute("src");
            preview.hidden = true;
            empty.hidden = false;
        }
    }

    form.addEventListener("click", event => {
        const add = event.target.closest("[data-row-add]");
        if (add) {
            addRow(add.dataset.rowAdd);
            return;
        }

        const remove = event.target.closest("[data-row-remove]");
        if (remove) {
            const row = remove.closest("[data-row]");
            const title = row.querySelector("[data-row-title]").textContent.trim();
            if (!window.confirm(`Remove "${title}" from the website? It is removed when you save.`)) return;
            const group = row.dataset.row;
            row.remove();
            renumber(group);
            return;
        }

        const move = event.target.closest("[data-row-move]");
        if (move) {
            const row = move.closest("[data-row]");
            const step = Number(move.dataset.rowMove);
            const sibling = step < 0 ? row.previousElementSibling : row.nextElementSibling;
            if (!sibling || !sibling.matches("[data-row]")) return;
            if (step < 0) sibling.before(row); else sibling.after(row);
            renumber(row.dataset.row);
            move.focus();
            return;
        }

        const clear = event.target.closest("[data-photo-clear]");
        if (clear) {
            const slot = clear.closest("[data-photo]");
            slot.querySelector("[data-photo-path]").value = "";
            slot.querySelector("[data-photo-file]").value = "";
            setPhoto(slot, "");
        }
    });

    form.addEventListener("change", event => {
        const file = event.target.closest("[data-photo-file]");
        if (file && file.files && file.files[0]) {
            setPhoto(file.closest("[data-photo]"), URL.createObjectURL(file.files[0]));
        }
    });

    form.addEventListener("input", event => {
        const source = event.target.closest("[data-title-source]");
        if (source) {
            const row = source.closest("[data-row]");
            row.querySelector("[data-row-title]").textContent =
                source.value.trim() || (row.dataset.row === "Fleet" ? "New vehicle" : "New feed card");
        }
        if (event.target.id === "Business_LogoZoom") {
            const zoom = Number(event.target.value) || 1;
            document.getElementById("pfLogoImage").style.transform = `scale(${zoom})`;
            document.getElementById("pfLogoZoomValue").textContent = `${zoom}×`;
        }
        if (event.target.id === "Business_Name") {
            document.getElementById("pfLogoName").textContent = event.target.value;
        }
    });

    renumber("Fleet");
    renumber("Feeds");
})();
