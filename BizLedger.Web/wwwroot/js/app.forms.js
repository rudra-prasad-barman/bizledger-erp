(function () {
    "use strict";

    const requiredMessage = "Required";
    const moneyFieldNames = new Set([
        "amount", "price", "rate", "cost", "balance", "total", "mrp", "valuation",
        "salary", "hra", "allowance", "deduction"
    ]);
    const smallNumbers = ["Zero", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine"];
    const teens = ["Ten", "Eleven", "Twelve", "Thirteen", "Fourteen", "Fifteen", "Sixteen", "Seventeen", "Eighteen", "Nineteen"];
    const tens = ["", "", "Twenty", "Thirty", "Forty", "Fifty", "Sixty", "Seventy", "Eighty", "Ninety"];

    function underHundred(value) {
        if (value < 10) return smallNumbers[value];
        if (value < 20) return teens[value - 10];
        return tens[Math.floor(value / 10)] + (value % 10 ? " " + smallNumbers[value % 10] : "");
    }

    function integerWords(value) {
        if (value < 100) return underHundred(value);
        const groups = [[10000000, "Crore"], [100000, "Lakh"], [1000, "Thousand"], [100, "Hundred"]];
        const words = [];
        groups.forEach(function (group) {
            if (value >= group[0]) {
                const count = Math.floor(value / group[0]);
                words.push(group[0] === 100 ? underHundred(count) + " Hundred" : integerWords(count) + " " + group[1]);
                value %= group[0];
            }
        });
        if (value > 0) words.push(underHundred(value));
        return words.join(" ");
    }

    function amountWords(value) {
        const amount = Number(String(value || "").replace(/,/g, ""));
        if (!Number.isFinite(amount) || amount < 0) return "Enter a valid amount.";
        const rounded = Math.round(amount * 100);
        const rupees = Math.floor(rounded / 100);
        const paise = rounded % 100;
        return "Rupees " + (rupees ? integerWords(rupees) : "Zero")
            + (paise ? " and " + underHundred(paise) + " Paise" : "") + " Only";
    }

    function isMoneyField(input) {
        const fieldName = ((input.name || "") + " " + (input.id || ""))
            .replace(/([a-z])([A-Z])/g, "$1 $2")
            .split(/[^a-z0-9]+/i)
            .map(part => part.toLowerCase());
        return fieldName.some(part => moneyFieldNames.has(part));
    }

    function getFeedback(control) {
        const name = control.name;
        if (name) {
            const validationMessage = Array.from(control.form.querySelectorAll("[data-valmsg-for]"))
                .find(function (node) { return node.getAttribute("data-valmsg-for") === name; });
            if (validationMessage) {
                validationMessage.classList.add("invalid-feedback");
                return validationMessage;
            }
        }

        const next = control.nextElementSibling;
        if (next && next.classList.contains("invalid-feedback")) return next;

        const group = control.closest(".input-group");
        const reference = group || control;
        const feedback = document.createElement("div");
        feedback.className = "invalid-feedback";
        feedback.setAttribute("data-erp-generated-feedback", "");
        reference.insertAdjacentElement("afterend", feedback);
        return feedback;
    }

    function showError(control, message) {
        control.classList.add("is-invalid");
        const feedback = getFeedback(control);
        feedback.textContent = message || requiredMessage;
        feedback.classList.add("d-block");
    }

    function clearError(control) {
        control.classList.remove("is-invalid");
        const feedback = getFeedback(control);
        if (feedback.hasAttribute("data-erp-generated-feedback")) feedback.textContent = "";
        feedback.classList.remove("d-block");
    }

    function installMoneyGroups(root) {
        if (root.id === "billCreateForm") return;
        root.querySelectorAll("input[name], input[id]").forEach(function (input) {
            if (input.type === "hidden" || input.type === "checkbox" || input.type === "radio"
                || input.type === "file" || input.closest("table") || input.closest(".input-group")
                || input.dataset.moneyGroup === "ready" || input.dataset.moneyGroup === "skip") return;
            if (!isMoneyField(input)) return;

            const group = document.createElement("div");
            group.className = "input-group mb-1";
            group.dataset.erpMoneyGroup = "";
            const prefix = document.createElement("div");
            prefix.className = "input-group-prepend";
            prefix.innerHTML = '<span class="input-group-text">₹</span>';
            const suffix = document.createElement("div");
            suffix.className = "input-group-append";
            suffix.innerHTML = '<span class="input-group-text">.00</span>';
            const words = document.createElement("small");
            words.className = "erp-money-words";
            words.setAttribute("aria-live", "polite");

            input.parentNode.insertBefore(group, input);
            group.appendChild(prefix);
            group.appendChild(input);
            group.appendChild(suffix);
            group.insertAdjacentElement("afterend", words);

            const updateWords = function () {
                words.textContent = input.value.trim() ? amountWords(input.value) : "";
            };
            input.addEventListener("input", updateWords);
            updateWords();
        });
    }

    function setSaving(form, saving) {
        form.querySelectorAll('button[type="submit"], input[type="submit"]').forEach(function (button) {
            if (saving) {
                if (!button.dataset.erpOriginalContent) {
                    button.dataset.erpOriginalContent = button instanceof HTMLInputElement
                        ? button.value
                        : button.innerHTML;
                }
                button.disabled = true;
                if (button instanceof HTMLInputElement) {
                    button.value = "Loading...";
                } else {
                    button.innerHTML = '<span class="spinner-border spinner-border-sm" role="status" aria-hidden="true"></span> Loading...';
                }
            } else if (button.dataset.erpOriginalContent) {
                button.disabled = false;
                if (button instanceof HTMLInputElement) {
                    button.value = button.dataset.erpOriginalContent;
                } else {
                    button.innerHTML = button.dataset.erpOriginalContent;
                }
                delete button.dataset.erpOriginalContent;
            }
        });
    }

    function showPopover(button) {
        if (!button || !window.jQuery || !$.fn.popover) return;
        $(button).popover("dispose");
        button.setAttribute("tabindex", "0");
        button.setAttribute("data-toggle", "popover");
        button.setAttribute("data-trigger", "focus");
        button.setAttribute("title", "Required fields");
        button.setAttribute("data-content", "Complete all required fields before saving.");
        $(button).popover({ trigger: "focus", placement: "top", container: "body" }).popover("show");
        button.focus();
    }

    document.addEventListener("DOMContentLoaded", function () {
        document.querySelectorAll("form").forEach(installMoneyGroups);
        const errorData = document.getElementById("erpModelStateErrors");
        const summary = document.getElementById("erpModelStateSummary");
        if (errorData) {
            const serverErrors = JSON.parse(errorData.textContent || "{}");
            Object.keys(serverErrors).forEach(function (name) {
                const messages = serverErrors[name];
                if (!name) {
                    if (summary) {
                        summary.hidden = false;
                        summary.textContent = messages.join(" ");
                    }
                    return;
                }
                document.querySelectorAll("form").forEach(function (form) {
                    Array.from(form.elements).filter(function (control) {
                        const fieldName = control.name.toLowerCase();
                        const errorName = name.toLowerCase();
                        return fieldName === errorName || fieldName.endsWith("." + errorName);
                    }).forEach(function (control, index) {
                        showError(control, messages[Math.min(index, messages.length - 1)]);
                    });
                });
            });
        }
        document.querySelectorAll("[data-valmsg-for]").forEach(function (message) {
            if (!message.textContent.trim()) return;
            message.classList.add("invalid-feedback", "d-block");
            const form = message.closest("form");
            const control = form && Array.from(form.elements).find(function (field) {
                return field.name === message.getAttribute("data-valmsg-for");
            });
            control?.classList.add("is-invalid");
        });
        document.querySelectorAll(".erp-content-body table").forEach(function (table) {
            table.classList.add("table", "table-bordered", "table-striped", "w-100");
            normalizeDeleteButtons(table);
            if (!table.parentElement.classList.contains("table-responsive")) {
                const wrapper = document.createElement("div");
                wrapper.className = "table-responsive";
                table.parentNode.insertBefore(wrapper, table);
                wrapper.appendChild(table);
            }
        });
    });

    function normalizeDeleteButtons(root) {
        root.querySelectorAll("button.btn-outline-danger").forEach(function (button) {
            if (button.matches("[data-delete-vehicle], [data-delete-item], [data-delete-bill], [data-delete-voucher], [data-delete-party], [data-delete-loan], [data-delete-user]")
                || button.textContent.trim().toLowerCase() === "delete") {
                button.classList.remove("btn-outline-danger");
                button.classList.add("btn-danger", "btn-sm");
            }
        });
    }

    new MutationObserver(function (mutations) {
        mutations.forEach(function (mutation) {
            mutation.addedNodes.forEach(function (node) {
                if (!(node instanceof Element)) return;
                if (node.matches("button.btn-outline-danger")) normalizeDeleteButtons(node.parentElement || node);
                else normalizeDeleteButtons(node);
            });
        });
    }).observe(document.body, { childList: true, subtree: true });

    document.addEventListener("invalid", function (event) {
        const control = event.target;
        if (!(control instanceof HTMLInputElement || control instanceof HTMLSelectElement
            || control instanceof HTMLTextAreaElement)) return;
        event.preventDefault();
        showError(control, control.required && !control.value.trim() ? requiredMessage : control.validationMessage);
        const form = control.form;
        const submitButton = form && form.querySelector('button[type="submit"], input[type="submit"]');
        setTimeout(function () { showPopover(submitButton); }, 0);
    }, true);

    document.addEventListener("submit", function (event) {
        const form = event.target;
        if (!(form instanceof HTMLFormElement)) return;

        const invalid = Array.from(form.elements).filter(function (control) {
            return control instanceof HTMLInputElement || control instanceof HTMLSelectElement
                || control instanceof HTMLTextAreaElement;
        }).filter(function (control) {
            if (!control.willValidate || control.disabled) return false;
            const required = control.required || (control.hasAttribute("data-val-required")
                && !control.hasAttribute("data-erp-optional-checkbox"));
            const empty = control.type === "checkbox" || control.type === "radio"
                ? !control.checked
                : !control.value.trim();
            if (required && empty) {
                showError(control, requiredMessage);
                return true;
            }
            if (!control.validity.valid) {
                showError(control, control.validationMessage);
                return true;
            }
            clearError(control);
            return false;
        });

        if (invalid.length) {
            event.preventDefault();
            event.stopImmediatePropagation();
            invalid[0].focus();
            const submitButton = form.querySelector('button[type="submit"]:not([disabled]), input[type="submit"]:not([disabled])');
            setTimeout(function () { showPopover(submitButton); }, 0);
            return;
        }

        const submitButton = form.querySelector('button[type="submit"]:focus, input[type="submit"]:focus')
            || form.querySelector('button[type="submit"], input[type="submit"]');
        if (submitButton && !form.hasAttribute("data-erp-no-spinner")) setSaving(form, true);
    }, true);

    document.addEventListener("input", function (event) {
        if (event.target.matches("input, select, textarea") && event.target.classList.contains("is-invalid")) {
            if (event.target.validity.valid && event.target.value.trim()) clearError(event.target);
        }
    });

    $(document).on("ajaxComplete.erpForms", function (event, xhr, settings) {
        const form = settings && settings.context instanceof HTMLFormElement ? settings.context : null;
        if (form) setSaving(form, false);
    });

    let pendingConfirmation = null;
    const confirmationModal = document.getElementById("erpConfirmModal");
    const confirmationActions = [
        {
            selector: "[data-delete-vehicle]",
            form: "deleteVehicleForm",
            fields: { deleteVehicleId: "data-delete-vehicle" },
            message: "Mark this vehicle inactive? Its trip and expense history will be preserved."
        },
        {
            selector: "[data-delete-item]",
            form: "deleteItemForm",
            fields: { deleteItemId: "data-delete-item", deleteItemType: "data-item-type" },
            message: "Mark this item inactive? Its stock and transaction history will be preserved."
        },
        {
            selector: "[data-delete-bill]",
            form: "deleteBillForm",
            fields: { deleteBillId: "data-delete-bill" },
            message: "Cancel this posted bill? The voucher number and audit history will be preserved."
        },
        {
            selector: "[data-delete-voucher]",
            form: "deleteVoucherForm",
            fields: { deleteVoucherId: "data-delete-voucher" },
            message: "Cancel this posted voucher? Its number and audit history will be preserved."
        },
        {
            selector: "[data-delete-party]",
            form: "deletePartyForm",
            fields: { deletePartyId: "data-delete-party" },
            message: "Mark this party inactive?"
        },
        {
            selector: "[data-delete-loan]",
            form: "deleteLoanForm",
            fields: { deleteLoanId: "data-delete-loan" },
            message: "Delete this loan? Loans with voucher activity cannot be deleted."
        },
        {
            selector: "[data-delete-user]",
            form: "deleteUserForm",
            fields: { deleteUserId: "data-delete-user" },
            message: "Deactivate this user?"
        }
    ];

    function showConfirmation(message, callback) {
        if (!confirmationModal || !window.jQuery || !$.fn.modal) {
            throw new Error("Bootstrap confirmation modal is required for this action.");
        }
        pendingConfirmation = callback;
        document.getElementById("erpConfirmMessage").textContent = message;
        $("#erpConfirmModal").modal("show");
    }

    document.getElementById("erpConfirmAccept")?.addEventListener("click", function () {
        const callback = pendingConfirmation;
        pendingConfirmation = null;
        $("#erpConfirmModal").modal("hide");
        callback?.();
    });

    document.addEventListener("click", function (event) {
        if (!(event.target instanceof Element)) return;
        const button = event.target.closest("button, input[type=submit]");
        if (!button) return;

        const deleteAction = confirmationActions.find(action => button.matches(action.selector));
        if (deleteAction) {
            event.preventDefault();
            event.stopImmediatePropagation();
            showConfirmation(deleteAction.message, function () {
                const form = document.getElementById(deleteAction.form);
                if (!form) throw new Error("Delete confirmation form was not found.");
                Object.keys(deleteAction.fields).forEach(function (id) {
                    const input = document.getElementById(id);
                    if (!input) throw new Error("A delete confirmation field was not found: " + id);
                    input.value = button.getAttribute(deleteAction.fields[id]) || "";
                });
                $(form).trigger("submit");
            });
            return;
        }

        if (button.hasAttribute("data-confirm")) {
            event.preventDefault();
            event.stopImmediatePropagation();
            const form = button.form;
            showConfirmation(button.getAttribute("data-confirm"), function () {
                if (form && typeof form.requestSubmit === "function") form.requestSubmit(button);
                else if (form) form.submit();
            });
        }
    }, true);

    window.erpFormValidation = {
        showServerErrors: function (form, payload) {
            const errors = payload && (payload.errors || payload.fieldErrors);
            if (!form || !errors || typeof errors !== "object") return;
            Object.keys(errors).forEach(function (name) {
                const controls = Array.from(form.elements).filter(function (control) {
                    return control.name.toLowerCase() === name.toLowerCase()
                        || control.name.toLowerCase().endsWith("." + name.toLowerCase());
                });
                const messages = Array.isArray(errors[name]) ? errors[name] : [errors[name]];
                controls.forEach(function (control, index) {
                    showError(control, String(messages[Math.min(index, messages.length - 1)] || "Invalid value."));
                });
            });
        }
    };
})();
