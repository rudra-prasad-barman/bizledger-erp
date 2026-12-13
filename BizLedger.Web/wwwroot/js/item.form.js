(function () {
    "use strict";

    const taxability = document.getElementById("stockItem_8");
    const taxRate = document.getElementById("stockItem_9");
    const requiredIndicator = document.querySelector("[data-tax-required-indicator]");
    const taxRateField = taxRate?.closest(".tally-field-item");
    const primaryUnit = document.getElementById("stockItem_4");
    const secondaryUnit = document.getElementById("stockItem_5");
    const conversionFactor = document.getElementById("stockItem_6");
    const purchaseRateUnit = document.getElementById("stockItem_11");
    const saleRateUnit = document.getElementById("stockItem_15");
    const openingQuantity = document.getElementById("stockItem_10");
    const purchasePrice = document.getElementById("stockItem_12");
    const purchaseValue = document.getElementById("stockItem_13");
    const sellingQuantity = document.getElementById("stockItem_14");
    const sellingPrice = document.getElementById("stockItem_16");
    const sellingValue = document.getElementById("stockItem_17");

    function updateTaxRateRequirement() {
        if (!taxability || !taxRate) {
            return;
        }
        const hasGst = taxability.value === "TAXABLE";
        taxRate.required = hasGst;
        taxRate.disabled = !hasGst;
        if (taxRateField) {
            taxRateField.hidden = !hasGst;
        }
        if (!hasGst) {
            taxRate.value = "";
            taxRate.setCustomValidity("");
            taxRate.classList.remove("is-invalid");
        }
        if (requiredIndicator) {
            requiredIndicator.hidden = !hasGst;
        }
    }

    function updateUnitOptions() {
        if (conversionFactor) {
            conversionFactor.required = Boolean(secondaryUnit?.value);
            if (conversionFactor.required) {
                conversionFactor.min = "0.0001";
            } else {
                conversionFactor.removeAttribute("min");
                conversionFactor.value = "";
            }
        }
        const selected = saleRateUnit.value;
        const allowed = new Set([primaryUnit?.value].filter(Boolean));
        if (secondaryUnit?.value && Number(conversionFactor?.value) > 0) {
            allowed.add(secondaryUnit.value);
        }
        [purchaseRateUnit, saleRateUnit].forEach(select => {
            if (!select) {
                return;
            }
            const selected = select.value;
            Array.from(select.options).slice(1).forEach(option => {
                option.hidden = !allowed.has(option.value);
            });
            if (!allowed.has(selected)) {
                select.value = primaryUnit?.value || "";
            }
            select.required = true;
        });
    }

    function updateValues() {
        if (openingQuantity && purchasePrice && purchaseValue) {
            const quantity = Number(openingQuantity.value) || 0;
            const price = Number(purchasePrice.value) || 0;
            purchaseValue.value = (quantity * price).toFixed(2);
        }
        if (sellingQuantity && sellingPrice && sellingValue) {
            const quantity = Number(sellingQuantity.value) || 0;
            const price = Number(sellingPrice.value) || 0;
            sellingValue.value = (quantity * price).toFixed(2);
        }
    }

    taxability?.addEventListener("change", updateTaxRateRequirement);
    updateTaxRateRequirement();
    primaryUnit?.addEventListener("change", updateUnitOptions);
    secondaryUnit?.addEventListener("change", updateUnitOptions);
    conversionFactor?.addEventListener("input", updateUnitOptions);
    purchaseRateUnit?.addEventListener("change", updateValues);
    saleRateUnit?.addEventListener("change", updateValues);
    [openingQuantity, purchasePrice, sellingQuantity, sellingPrice].forEach(field => {
        field?.addEventListener("input", updateValues);
    });
    updateUnitOptions();
    updateValues();
})();
