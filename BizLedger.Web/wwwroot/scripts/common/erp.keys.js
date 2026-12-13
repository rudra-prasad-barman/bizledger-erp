(function () {
    "use strict";

    window.erp = window.erp || {};

    const ignoredEnterTypes = new Set([
        "button",
        "checkbox",
        "color",
        "file",
        "hidden",
        "image",
        "radio",
        "reset",
        "submit"
    ]);

    function visible(element) {
        return !!(element.offsetWidth || element.offsetHeight || element.getClientRects().length);
    }

    function focusNextField(form, current) {
        const fields = Array.from(form.elements).filter(function (field) {
            if (!field || field.disabled || field.readOnly || field.type === "hidden" ||
                ignoredEnterTypes.has((field.type || "").toLowerCase()) ||
                field.hasAttribute("data-erp-enter-ignore") || !visible(field)) {
                return false;
            }
            return field.matches("input, select, textarea, button");
        });
        const index = fields.indexOf(current);
        const next = index >= 0 ? fields[index + 1] : null;
        if (next) {
            next.focus();
            if (typeof next.select === "function" && next.tagName === "INPUT") {
                next.select();
            }
            return true;
        }

        if (form.dataset.erpEnterSubmit === "true") {
            form.requestSubmit();
        }
        return false;
    }

    function bind(root) {
        const target = root || document;

        function onKeyDown(event) {
            const form = event.target.closest && event.target.closest("form");

            if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === "a") {
                if (!form) {
                    return;
                }
                event.preventDefault();
                form.requestSubmit();
                return;
            }

            if (event.key === "Escape") {
                const modal = document.querySelector(".modal.show");
                const closeButton = modal && modal.querySelector('[data-bs-dismiss="modal"]');
                if (closeButton) {
                    event.preventDefault();
                    closeButton.click();
                    return;
                }

                const quitEvent = new CustomEvent("erp:quit", { bubbles: true, cancelable: true });
                (form || target).dispatchEvent(quitEvent);
                event.preventDefault();
                if (!quitEvent.defaultPrevented) {
                    const quitUrl = (form && form.dataset.erpQuitUrl) ||
                        document.documentElement.dataset.erpQuitUrl;
                    if (quitUrl) {
                        window.location.assign(quitUrl);
                    } else if (document.referrer &&
                        new URL(document.referrer, window.location.href).origin === window.location.origin &&
                        window.history.length > 1) {
                        window.history.back();
                    } else {
                        window.location.assign("/");
                    }
                }
                return;
            }

            if (event.key === "F2") {
                const scope = form || target;
                const dateField = scope.querySelector &&
                    scope.querySelector('[data-erp-date], input[type="date"], input[name$="Date"]');
                if (dateField) {
                    event.preventDefault();
                    dateField.focus();
                    if (typeof dateField.select === "function") {
                        dateField.select();
                    }
                }
                (form || target).dispatchEvent(new CustomEvent("erp:change-date", {
                    bubbles: true,
                    detail: { field: dateField || null }
                }));
                return;
            }

            if (event.key !== "Enter" || event.altKey || event.ctrlKey || event.metaKey ||
                event.shiftKey || !form) {
                return;
            }

            const field = event.target;
            if (field.tagName === "TEXTAREA" || field.isContentEditable ||
                field.hasAttribute("data-erp-enter-ignore")) {
                return;
            }

            if (field.matches("input, select")) {
                event.preventDefault();
                focusNextField(form, field);
            }
        }

        target.addEventListener("keydown", onKeyDown);
        return function unbind() {
            target.removeEventListener("keydown", onKeyDown);
        };
    }

    window.erp.keys = { bind: bind };
})();
