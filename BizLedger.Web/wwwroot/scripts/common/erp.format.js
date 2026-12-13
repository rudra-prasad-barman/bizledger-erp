(function () {
    "use strict";

    window.erp = window.erp || {};

    function toNumber(value) {
        if (typeof value === "number") {
            return Number.isFinite(value) ? value : null;
        }

        const parsed = Number(String(value == null ? "" : value).replace(/,/g, "").trim());
        return Number.isFinite(parsed) ? parsed : null;
    }

    function formatNumber(value, minimumFractionDigits, maximumFractionDigits) {
        const number = toNumber(value);
        if (number === null) {
            return "";
        }

        return new Intl.NumberFormat("en-IN", {
            minimumFractionDigits: minimumFractionDigits,
            maximumFractionDigits: maximumFractionDigits
        }).format(number);
    }

    function formatDate(value) {
        if (!value) {
            return "";
        }

        let date;
        const dateOnly = /^(\d{4})-(\d{2})-(\d{2})$/.exec(String(value));
        if (dateOnly) {
            date = new Date(Number(dateOnly[1]), Number(dateOnly[2]) - 1, Number(dateOnly[3]));
        } else {
            date = new Date(value);
        }

        if (Number.isNaN(date.getTime())) {
            return "";
        }

        return new Intl.DateTimeFormat("en-IN", {
            day: "2-digit",
            month: "2-digit",
            year: "numeric"
        }).format(date);
    }

    window.erp.format = {
        money: function (value, currency) {
            const number = toNumber(value);
            if (number === null) {
                return "";
            }

            return new Intl.NumberFormat("en-IN", {
                style: "currency",
                currency: currency || "INR",
                minimumFractionDigits: 2,
                maximumFractionDigits: 2
            }).format(number);
        },
        quantity: function (value, maximumFractionDigits) {
            return formatNumber(value, 0, maximumFractionDigits == null ? 3 : maximumFractionDigits);
        },
        number: function (value, fractionDigits) {
            const digits = fractionDigits == null ? 2 : fractionDigits;
            return formatNumber(value, digits, digits);
        },
        date: formatDate
    };
})();
