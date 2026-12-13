(function () {
    "use strict";

    window.erp = window.erp || {};

    function getToken(form) {
        const tokenInput = form
            ? form.querySelector('input[name="__RequestVerificationToken"]')
            : null;
        const tokenMeta = document.querySelector('meta[name="request-verification-token"]');
        return tokenInput ? tokenInput.value : tokenMeta ? tokenMeta.content : "";
    }

    function getPayloadMessage(payload, fallback) {
        return payload && (payload.message || payload.Message) || fallback;
    }

    async function request(url, options) {
        const settings = Object.assign({
            method: "GET",
            credentials: "same-origin"
        }, options || {});
        const headers = new Headers(settings.headers || {});
        headers.set("Accept", "application/json");
        headers.set("X-Requested-With", "XMLHttpRequest");

        const token = getToken(settings.form);
        if (token) {
            headers.set("RequestVerificationToken", token);
            if (settings.body instanceof FormData &&
                !settings.body.has("__RequestVerificationToken")) {
                settings.body.append("__RequestVerificationToken", token);
            }
        }

        if (settings.body && !(settings.body instanceof FormData) &&
            !(settings.body instanceof URLSearchParams) &&
            typeof settings.body !== "string") {
            headers.set("Content-Type", "application/json");
            settings.body = JSON.stringify(settings.body);
        }
        delete settings.form;
        settings.headers = headers;

        const response = await fetch(url, settings);
        const contentType = response.headers.get("content-type") || "";
        const payload = contentType.indexOf("application/json") >= 0
            ? await response.json()
            : await response.text();
        const payloadSuccess = payload && (payload.success === false || payload.Success === false);

        if (!response.ok || payloadSuccess) {
            const error = new Error(getPayloadMessage(payload, response.statusText || "Request failed."));
            error.status = response.status;
            error.response = payload;
            throw error;
        }

        return payload;
    }

    function showToast(message, success) {
        const existing = document.querySelector(".erp-toast");
        if (existing) {
            existing.remove();
        }

        const toast = document.createElement("div");
        toast.className = "erp-toast" + (success === false ? " error" : "");
        toast.setAttribute("role", success === false ? "alert" : "status");
        toast.setAttribute("aria-live", success === false ? "assertive" : "polite");
        toast.textContent = message || (success === false ? "Request failed." : "Success");
        document.body.appendChild(toast);
        window.setTimeout(function () {
            toast.remove();
        }, 3500);
    }

    function clearFieldErrors(form) {
        form.querySelectorAll(".erp-field-error").forEach(function (element) {
            element.remove();
        });
        form.querySelectorAll('[data-erp-invalid="true"]').forEach(function (element) {
            element.removeAttribute("aria-invalid");
            element.removeAttribute("data-erp-invalid");
        });
    }

    function showFieldErrors(form, errors) {
        if (!form || !errors || typeof errors !== "object") {
            return;
        }

        clearFieldErrors(form);
        Object.keys(errors).forEach(function (name) {
            const field = Array.from(form.elements).find(function (element) {
                return element.name === name;
            });
            if (!field) {
                return;
            }

            field.setAttribute("aria-invalid", "true");
            field.setAttribute("data-erp-invalid", "true");
            const message = document.createElement("span");
            message.className = "erp-field-error";
            message.setAttribute("role", "alert");
            const fieldErrors = Array.isArray(errors[name]) ? errors[name] : [errors[name]];
            message.textContent = fieldErrors.filter(Boolean).join(" ");
            (field.parentElement || form).appendChild(message);
        });
    }

    async function submit(form) {
        clearFieldErrors(form);
        try {
            const method = (form.getAttribute("method") || "POST").toUpperCase();
            const formData = new FormData(form);
            let url = form.action;
            let body = formData;
            if (method === "GET") {
                const requestUrl = new URL(url, window.location.href);
                formData.forEach(function (value, name) {
                    if (typeof value === "string") {
                        requestUrl.searchParams.append(name, value);
                    }
                });
                url = requestUrl.toString();
                body = undefined;
            }

            const payload = await request(url, {
                method: method,
                body: body,
                form: form
            });
            showToast(getPayloadMessage(payload, "Saved successfully."), true);
            form.dispatchEvent(new CustomEvent("erp:form-success", { detail: payload }));
            return payload;
        } catch (error) {
            const payload = error.response;
            const data = payload && (payload.data || payload.Data);
            const fieldErrors = data && (data.fieldErrors || data.FieldErrors);
            showFieldErrors(form, fieldErrors);
            showToast(error.message, false);
            form.dispatchEvent(new CustomEvent("erp:form-error", { detail: error }));
            return null;
        }
    }

    window.erp.form = {
        request: request,
        submit: submit,
        showToast: showToast,
        showFieldErrors: showFieldErrors
    };
})();
