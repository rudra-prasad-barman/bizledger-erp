(function () {
    "use strict";

    window.erp = window.erp || {};

    function actionUrl(root, button, action, id) {
        const buttonUrl = button.dataset.url;
        const rootUrl = root.dataset["url" + action.charAt(0).toUpperCase() + action.slice(1)];
        const url = buttonUrl || rootUrl;
        if (!url) {
            throw new Error("Set a data-url on the action button or CRUD container.");
        }

        if (id == null) {
            return url;
        }
        return url.indexOf("{id}") >= 0
            ? url.replace("{id}", encodeURIComponent(id))
            : url.replace(/\/$/, "") + "/" + encodeURIComponent(id);
    }

    function init(root) {
        if (!root || !root.matches("[data-erp-crud]")) {
            throw new TypeError("erp.crud.init requires an element with data-erp-crud.");
        }
        if (!window.erp.form) {
            throw new Error("Load erp.form.js before initializing generic CRUD actions.");
        }

        const table = root.querySelector("[data-erp-grid]");
        if (table && window.erp.grid) {
            const listUrl = root.dataset.urlList || table.dataset.url;
            if (!listUrl) {
                throw new Error("Set data-url-list on the CRUD container or data-url on its grid.");
            }
            root.erpGrid = window.erp.grid.init(table, { url: listUrl });
        }

        root.addEventListener("click", async function (event) {
            const button = event.target.closest("[data-erp-action]");
            if (!button || !root.contains(button)) {
                return;
            }

            const action = button.dataset.erpAction.toLowerCase();
            const id = button.dataset.id || button.closest("[data-id]")?.dataset.id;
            try {
                if (action === "new" || action === "edit") {
                    event.preventDefault();
                    window.location.assign(actionUrl(root, button, action, action === "edit" ? id : null));
                    return;
                }

                if (action !== "delete") {
                    return;
                }
                event.preventDefault();
                if (!id) {
                    throw new Error("The record ID is missing.");
                }
                if (!window.confirm(button.dataset.confirm || "Delete this record?")) {
                    return;
                }

                const url = actionUrl(root, button, action, id);
                const form = root.querySelector("form");
                await window.erp.form.request(url, {
                    method: "POST",
                    body: new URLSearchParams({ id: id }),
                    form: form
                });
                window.erp.form.showToast("Deleted successfully.", true);
                if (root.erpGrid) {
                    root.erpGrid.ajax.reload(null, false);
                }
                root.dispatchEvent(new CustomEvent("erp:crud-changed", { detail: { action: action, id: id } }));
            } catch (error) {
                window.erp.form.showToast(error.message, false);
            }
        });

        const saveForm = root.querySelector("form[data-erp-save]");
        if (saveForm) {
            saveForm.addEventListener("submit", async function (event) {
                event.preventDefault();
                const response = await window.erp.form.submit(saveForm);
                if (!response) {
                    return;
                }

                const data = response.data || response.Data;
                const redirectUrl = data && (data.redirectUrl || data.RedirectUrl);
                if (redirectUrl) {
                    window.location.assign(redirectUrl);
                } else {
                    root.dispatchEvent(new CustomEvent("erp:crud-changed", {
                        detail: { action: "save", data: data }
                    }));
                }
            });
        }

        return root;
    }

    window.erp.crud = { init: init };
})();
