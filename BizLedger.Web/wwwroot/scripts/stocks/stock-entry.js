(function () {
    "use strict";

    const body = document.getElementById("stockEntryLines");
    const template = document.getElementById("stockLineTemplate");
    const addButton = document.getElementById("addStockLine");
    if (!body || !template || !addButton) return;

    function reindex() {
        body.querySelectorAll(".stock-entry-line").forEach((row, index) => {
            row.querySelectorAll("[name]").forEach((input) => {
                input.name = input.name.replace(/Lines\[\d+\]/, "Lines[" + index + "]");
            });
        });
    }

    addButton.addEventListener("click", function () {
        const index = body.querySelectorAll(".stock-entry-line").length;
        body.insertAdjacentHTML("beforeend", template.innerHTML.replaceAll("__index__", String(index)));
    });

    body.addEventListener("click", function (event) {
        const button = event.target.closest(".remove-stock-line");
        if (!button) return;
        if (body.querySelectorAll(".stock-entry-line").length <= 1) {
            window.erpAjax.showMessage({ success: false, message: "At least one stock line is required." });
            return;
        }
        button.closest(".stock-entry-line").remove();
        reindex();
    });
})();
