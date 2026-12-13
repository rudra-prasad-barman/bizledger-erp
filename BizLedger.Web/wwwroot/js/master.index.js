(function () {
    "use strict";

    const newButton = document.getElementById("masterNewButton");
    const pageTitle = document.getElementById("masterPageTitle");

    document.querySelectorAll(".needs-validation").forEach(function (form) {
        form.addEventListener("submit", function (event) {
            form.querySelectorAll(".js-money").forEach(function (input) {
                input.value = input.value.replace(/,/g, "").trim();
                input.setCustomValidity(/^\d+(\.\d{1,2})?$/.test(input.value)
                    ? ""
                    : "Enter an amount with up to 2 decimal places.");
            });

            form.classList.add("was-validated");
            if (!form.checkValidity()) {
                event.preventDefault();
                event.stopPropagation();
            }
        }, true);

        form.querySelectorAll(".js-money").forEach(function (input) {
            input.addEventListener("focus", function () {
                input.value = input.value.replace(/,/g, "");
                input.setCustomValidity("");
            });
            input.addEventListener("blur", function () {
                if (input.value.trim() === "") {
                    return;
                }
                const amount = Number(input.value.replace(/,/g, ""));
                if (Number.isFinite(amount)) {
                    input.value = new Intl.NumberFormat("en-IN", {
                        minimumFractionDigits: 2,
                        maximumFractionDigits: 2
                    }).format(amount);
                }
            });
        });

        form.querySelector("[data-cancel-form]")?.addEventListener("click", function () {
            form.reset();
            form.classList.remove("was-validated");
            $(form.closest(".master-entry-form")).collapse("hide");
        });
    });

    newButton?.addEventListener("click", function () {
        const activePane = document.querySelector(".tab-pane.active");
        const formPanel = activePane?.querySelector(".master-entry-form");
        if (!formPanel) {
            return;
        }

        $(formPanel).collapse({ toggle: false }).collapse("show");
        window.setTimeout(function () {
            formPanel.querySelector("input:not([type=hidden]), select")?.focus();
        }, 200);
    });

    document.querySelectorAll('[data-toggle="tab"][data-page-title]').forEach(function (tab) {
        tab.addEventListener("shown.bs.tab", function () {
            pageTitle.textContent = tab.dataset.pageTitle;
        });
    });

    if (window.erpDataTable && document.getElementById("ledgerTable")) {
        window.erpDataTable("#ledgerTable", {
            serverSide: false,
            processing: false,
            autoWidth: false,
            order: [[0, "asc"]]
        });
    }

    if (window.erpDataTable && document.getElementById("taxTable")) {
        window.erpDataTable("#taxTable", {
            serverSide: false,
            processing: false,
            autoWidth: false,
            order: [[0, "asc"]]
        });
    }

    if (window.erpDataTable && document.getElementById("bankTable")) {
        window.erpDataTable("#bankTable", {
            serverSide: false,
            processing: false,
            autoWidth: false,
            order: [[0, "asc"]]
        });
    }
})();
