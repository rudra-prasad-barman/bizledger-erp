(function () {
    "use strict";

    const overlay = document.getElementById("erpLoadingOverlay");
    if (!overlay) {
        return;
    }

    let activeOperations = 0;
    let hideTimer = 0;
    let safetyTimer = 0;

    function render() {
        const loading = activeOperations > 0;
        overlay.hidden = !loading;
        overlay.setAttribute("aria-hidden", loading ? "false" : "true");
        document.body.classList.toggle("erp-is-loading", loading);
    }

    function start() {
        window.clearTimeout(hideTimer);
        window.clearTimeout(safetyTimer);
        activeOperations += 1;
        render();
        safetyTimer = window.setTimeout(reset, 120000);
        let finished = false;
        return function stop() {
            if (finished) {
                return;
            }
            finished = true;
            activeOperations = Math.max(0, activeOperations - 1);
            if (activeOperations === 0) {
                window.clearTimeout(safetyTimer);
                hideTimer = window.setTimeout(render, 120);
            }
        };
    }

    function reset() {
        activeOperations = 0;
        render();
    }

    window.erpLoading = { start: start };

    if (window.jQuery) {
        $(document).on("ajaxSend.erpLoading", start);
        $(document).on("ajaxComplete.erpLoading", function () {
            activeOperations = Math.max(0, activeOperations - 1);
            if (activeOperations === 0) {
                window.clearTimeout(safetyTimer);
                hideTimer = window.setTimeout(render, 120);
            }
        });
    }

    const nativeFetch = window.fetch.bind(window);
    window.fetch = function () {
        const stop = start();
        return nativeFetch.apply(window, arguments).finally(stop);
    };

    function isPlainNavigation(event, anchor) {
        if (event.defaultPrevented || event.button !== 0 || event.metaKey || event.ctrlKey ||
            event.shiftKey || event.altKey || anchor.hasAttribute("download") ||
            anchor.target && anchor.target.toLowerCase() !== "_self") {
            return false;
        }

        let target;
        try {
            target = new URL(anchor.href, window.location.href);
        } catch {
            return false;
        }
        return target.origin === window.location.origin &&
            !(target.pathname === window.location.pathname &&
                target.search === window.location.search &&
                target.hash && target.hash !== "#");
    }

    function exportFileName(response, anchor) {
        const disposition = response.headers.get("Content-Disposition") || "";
        const encoded = disposition.match(/filename\*=UTF-8''([^;]+)/i);
        if (encoded) {
            return decodeURIComponent(encoded[1].replace(/["']/g, ""));
        }
        const plain = disposition.match(/filename="?([^";]+)"?/i);
        if (plain) {
            return plain[1];
        }
        return anchor.href.split("/").pop().split("?")[0] || "export";
    }

    async function download(anchor) {
        const stop = start();
        anchor.setAttribute("aria-busy", "true");
        try {
            const response = await window.fetch(anchor.href, { credentials: "same-origin" });
            if (!response.ok) {
                throw new Error("The export request failed. Check your access and try again.");
            }
            const contentType = response.headers.get("Content-Type") || "";
            if (!contentType.includes("application/pdf") &&
                !contentType.includes("spreadsheetml") &&
                !contentType.includes("application/vnd.openxmlformats")) {
                throw new Error("The export could not be generated. Check your access and try again.");
            }

            const objectUrl = URL.createObjectURL(await response.blob());
            const downloadLink = document.createElement("a");
            downloadLink.href = objectUrl;
            downloadLink.download = exportFileName(response, anchor);
            downloadLink.hidden = true;
            document.body.appendChild(downloadLink);
            downloadLink.click();
            downloadLink.remove();
            window.setTimeout(function () { URL.revokeObjectURL(objectUrl); }, 60000);
        } catch (error) {
            window.erpAjax?.showMessage({
                success: false,
                message: error instanceof Error ? error.message : "The export could not be generated."
            });
        } finally {
            anchor.removeAttribute("aria-busy");
            stop();
        }
    }

    document.addEventListener("click", function (event) {
        if (!(event.target instanceof Element)) {
            return;
        }
        const anchor = event.target.closest("a[href]");
        if (!anchor) {
            return;
        }
        if (anchor.matches("[data-erp-download]")) {
            event.preventDefault();
            download(anchor);
            return;
        }
        if (isPlainNavigation(event, anchor)) {
            const stop = start();
            queueMicrotask(function () {
                if (event.defaultPrevented) {
                    stop();
                }
            });
        }
    });

    document.addEventListener("submit", function (event) {
        const form = event.target;
        if (!(form instanceof HTMLFormElement) || form.matches("[data-erp-ajax], #loginForm") ||
            form.hasAttribute("novalidate")) {
            return;
        }
        const stop = start();
        queueMicrotask(function () {
            if (event.defaultPrevented) {
                stop();
            }
        });
    }, true);

    window.addEventListener("pageshow", reset);
})();
