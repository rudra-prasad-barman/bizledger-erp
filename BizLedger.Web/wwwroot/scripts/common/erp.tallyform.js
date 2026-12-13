(function () {
    "use strict";
    function refreshConditions(root) {
        var mode = root.querySelector("[name*='PaymentModeId'], [name*='PaymentMode']");
        var modeName = mode && mode.selectedIndex >= 0 ? mode.options[mode.selectedIndex].text.trim().toUpperCase() : "";
        root.querySelectorAll("[data-tally-condition-values]").forEach(function (row) {
            var values = (row.getAttribute("data-tally-condition-values") || "").split(",");
            if (!values[0]) return;
            var show = values.some(function (value) { return value === modeName; });
            row.hidden = !show;
        });
    }
    function visibleFields(root) {
        return Array.prototype.filter.call(root.querySelectorAll("[data-tally-field]"), function (field) {
            return !field.hidden && !field.disabled && !field.hasAttribute("readonly");
        });
    }
    document.addEventListener("DOMContentLoaded", function () {
        document.querySelectorAll("[data-tally-form]").forEach(refreshConditions);
    });
    document.addEventListener("change", function (event) {
        var root = event.target.closest && event.target.closest("[data-tally-form]");
        if (root) refreshConditions(root);
    });
    document.addEventListener("keydown", function (event) {
        var root = event.target.closest && event.target.closest("[data-tally-form]");
        if (!root) return;
        if (event.key === "Enter" && !event.altKey && !event.ctrlKey) {
            event.preventDefault();
            var fields = visibleFields(root);
            var index = fields.indexOf(event.target);
            var next = index + (event.shiftKey ? -1 : 1);
            if (next >= 0 && next < fields.length) fields[next].focus();
        }
        if (event.altKey && event.key.toLowerCase() === "d") {
            var row = event.target.closest("[data-tally-item-row]");
            if (row) row.remove();
        }
    }, true);
})();
