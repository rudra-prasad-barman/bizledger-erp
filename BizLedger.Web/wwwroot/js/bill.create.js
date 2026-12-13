(function () {
    "use strict";

    const form = document.getElementById("billCreateForm");
    if (!form) {
        return;
    }

    const lines = document.getElementById("billLines");
    const template = document.getElementById("billLineTemplate");
    const addLineButton = document.getElementById("addBillLine");
    const saveButton = document.getElementById("saveBill");
    const printButton = document.getElementById("printBill");
    const printPdfLink = document.getElementById("printBillPdf");
    const editDispatchLink = document.getElementById("editDispatchDetails");
    const canExport = form.dataset.canExport === "true";
    const canUpdate = form.dataset.canUpdate === "true";
    const saveAlert = document.getElementById("billSaveAlert");
    const billType = form.elements.BillType.value;
    const isSale = billType === "SALE" || billType === "SALE_RETURN";
    const isReturn = billType === "SALE_RETURN" || billType === "PURCHASE_RETURN";
    const partySelect = document.getElementById("PartyId");
    const returnSourceSelect = document.getElementById("billReturnSource");
    const originalVoucherInput = document.getElementById("OriginalVoucherId");
    const branchSelect = document.getElementById("branchFilter");
    const shipToAddress = form.querySelector('[name="Dispatch.ShipToAddress"]');
    let returnIsInterstate = false;
    let returnSourceRequest = 0;
    let returnLinesRequest = 0;
    let returnLinesLoading = false;

    function numberFrom(value) {
        const number = Number(String(value || "").replace(/,/g, "").trim());
        return Number.isFinite(number) ? number : 0;
    }

    function roundMoney(value) {
        return Math.round((value + Number.EPSILON) * 100) / 100;
    }

    function roundQuantity(value) {
        return Math.round((value + Number.EPSILON) * 1000) / 1000;
    }

    function formatNumber(value) {
        return new Intl.NumberFormat("en-IN", {
            minimumFractionDigits: 2,
            maximumFractionDigits: 2
        }).format(value);
    }

    function formatCurrency(value) {
        return new Intl.NumberFormat("en-IN", {
            style: "currency",
            currency: "INR",
            minimumFractionDigits: 2,
            maximumFractionDigits: 2
        }).format(value);
    }

    function underHundred(value) {
        const ones = ["Zero", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine"];
        const teens = ["Ten", "Eleven", "Twelve", "Thirteen", "Fourteen", "Fifteen", "Sixteen", "Seventeen", "Eighteen", "Nineteen"];
        const tens = ["", "", "Twenty", "Thirty", "Forty", "Fifty", "Sixty", "Seventy", "Eighty", "Ninety"];
        if (value < 10) {
            return ones[value];
        }
        if (value < 20) {
            return teens[value - 10];
        }
        return tens[Math.floor(value / 10)] + (value % 10 ? " " + ones[value % 10] : "");
    }

    function integerInWords(value) {
        if (value < 100) {
            return underHundred(value);
        }

        const parts = [];
        if (value >= 10000000) {
            parts.push(integerInWords(Math.floor(value / 10000000)) + " Crore");
            value %= 10000000;
        }
        if (value >= 100000) {
            parts.push(underHundred(Math.floor(value / 100000)) + " Lakh");
            value %= 100000;
        }
        if (value >= 1000) {
            parts.push(underHundred(Math.floor(value / 1000)) + " Thousand");
            value %= 1000;
        }
        if (value >= 100) {
            parts.push(underHundred(Math.floor(value / 100)) + " Hundred");
            value %= 100;
        }
        if (value > 0) {
            parts.push(underHundred(value));
        }
        return parts.join(" ");
    }

    function amountInWords(value) {
        const amount = Math.max(0, roundMoney(value));
        const rupees = Math.floor(amount);
        const paise = Math.round((amount - rupees) * 100);
        const rupeeText = rupees === 0 ? "Zero" : integerInWords(rupees);
        const paiseText = paise ? " and " + underHundred(paise) + " Paise" : "";
        return "Rupees " + rupeeText + paiseText + " Only";
    }

    function showSaveMessage(message, success) {
        saveAlert.className = "alert " + (success ? "alert-success" : "alert-danger");
        saveAlert.textContent = message;
        saveAlert.classList.remove("d-none");
    }

    function fieldByName(name) {
        return form.elements.namedItem(name) ||
            Array.from(form.elements).find(field => field.name === name);
    }

    function showFieldErrors(fieldErrors) {
        Object.entries(fieldErrors || {}).forEach(function (entry) {
            const field = fieldByName(entry[0]);
            if (!field) {
                return;
            }
            field.classList.add("is-invalid");
            field.setCustomValidity(entry[1]);
            const container = field.closest("td, .col-md-6, .col-md-4, .col-12") || field.parentElement;
            const feedback = container.querySelector(".invalid-feedback");
            if (feedback) {
                feedback.textContent = entry[1];
            }
        });
        form.querySelector(".is-invalid")?.focus();
    }

    function clearFieldError(event) {
        const field = event.target;
        if (field.matches("input, select, textarea") && !field.classList.contains("js-date-display")) {
            field.setCustomValidity("");
            field.classList.remove("is-invalid");
        }
    }

    function reindexLines() {
        lines.querySelectorAll("tr").forEach(function (row, index) {
            row.querySelectorAll("[name]").forEach(function (field) {
                field.name = field.name.replace(/Lines\[(\d+|__index__)\]/, `Lines[${index}]`);
            });
        });
    }

    function formatQuantity(value) {
        return String(Math.round((value + Number.EPSILON) * 1000) / 1000);
    }

    function formatDisplayQuantity(value) {
        return String(Number(value.toFixed(6)));
    }

    function syncSecondaryQuantity(row, changedField) {
        const item = row.querySelector(".bill-item").selectedOptions[0];
        const secondaryInput = row.querySelector(".bill-secondary-quantity");
        const primaryInput = row.querySelector(".bill-quantity");
        const unit = item?.dataset.secondaryUnit || "";
        const primaryBaseQuantity = numberFrom(item?.dataset.primaryBaseQty);
        const secondaryBaseQuantity = numberFrom(item?.dataset.secondaryBaseQty);
        const hasConversion = primaryBaseQuantity > 0 && secondaryBaseQuantity > 0;
        const conversion = hasConversion ? primaryBaseQuantity / secondaryBaseQuantity : 0;
        const unitQuantities = row.querySelector(".bill-unit-quantities");
        const browserBase = row.querySelector(".bill-browser-base");
        const rateUnitId = row.querySelector(".bill-rate-unit-id");
        const serverQuantity = row.querySelector(".bill-server-quantity");
        const unitLabel = row.querySelector(".bill-secondary-unit");
        unitLabel.textContent = unit;
        const perUnit = row.querySelector(".bill-per-unit");
        if (perUnit) {
            perUnit.value = item?.dataset.unit || "";
        }
        if (rateUnitId) {
            rateUnitId.value = item?.dataset.primaryUnitId || "";
        }
        secondaryInput.disabled = !unit || !hasConversion;
        if (!unit || !hasConversion) {
            row.dataset.quantityEntryUnit = "primary";
            secondaryInput.value = "";
            primaryInput.readOnly = false;
            primaryInput.required = true;
            primaryInput.min = "0.001";
            secondaryInput.readOnly = false;
            secondaryInput.required = false;
            secondaryInput.min = "0";
            secondaryInput.step = "any";
            const primaryQuantity = numberFrom(primaryInput.value);
            const primaryId = Number(item?.dataset.primaryUnitId);
            if (unitQuantities) {
                unitQuantities.value = primaryId && primaryQuantity > 0
                    ? JSON.stringify([{ unit_id: primaryId, quantity: primaryQuantity }])
                    : "";
            }
            if (serverQuantity) {
                serverQuantity.value = primaryInput.value;
            }
            if (browserBase) {
                browserBase.value = formatQuantity(primaryQuantity * primaryBaseQuantity);
            }
            return;
        }
        if (changedField === secondaryInput) {
            row.dataset.quantityEntryUnit = "secondary";
        } else if (changedField === primaryInput) {
            row.dataset.quantityEntryUnit = "primary";
        }
        const entryUnit = row.dataset.quantityEntryUnit || "primary";
        primaryInput.readOnly = false;
        primaryInput.required = entryUnit === "primary";
        primaryInput.min = entryUnit === "primary" ? "0.001" : "0";
        primaryInput.step = entryUnit === "primary" ? "0.001" : "any";
        secondaryInput.readOnly = false;
        secondaryInput.required = entryUnit === "secondary";
        secondaryInput.min = entryUnit === "secondary" ? "0.001" : "0";
        secondaryInput.step = entryUnit === "secondary" ? "0.001" : "any";
        if (entryUnit === "secondary") {
            if (secondaryInput.value !== "") {
                secondaryInput.value = formatQuantity(numberFrom(secondaryInput.value));
            }
            primaryInput.value = secondaryInput.value === ""
                ? ""
                : formatDisplayQuantity(numberFrom(secondaryInput.value) / conversion);
        } else {
            if (primaryInput.value !== "") {
                primaryInput.value = formatQuantity(numberFrom(primaryInput.value));
            }
            secondaryInput.value = primaryInput.value === ""
                ? ""
                : formatDisplayQuantity(numberFrom(primaryInput.value) * conversion);
        }

        const unitId = Number(entryUnit === "secondary"
            ? item?.dataset.secondaryUnitId
            : item?.dataset.primaryUnitId);
        const enteredQuantity = numberFrom(entryUnit === "secondary"
            ? secondaryInput.value
            : primaryInput.value);
        const enteredBaseQuantity = numberFrom(entryUnit === "secondary"
            ? item?.dataset.secondaryBaseQty
            : item?.dataset.primaryBaseQty);
        if (unitQuantities) {
            unitQuantities.value = unitId && enteredQuantity > 0
                ? JSON.stringify([{ unit_id: unitId, quantity: enteredQuantity }])
                : "";
        }
        if (serverQuantity) {
            serverQuantity.value = entryUnit === "secondary"
                ? secondaryInput.value
                : primaryInput.value;
        }
        if (browserBase) {
            browserBase.value = formatQuantity(enteredQuantity * enteredBaseQuantity);
        }
    }

    function lineValue(row) {
        const item = row.querySelector(".bill-item").selectedOptions[0];
        const baseQuantity = numberFrom(row.querySelector(".bill-browser-base")?.value);
        const primaryBaseQuantity = numberFrom(item?.dataset.primaryBaseQty);
        const rate = numberFrom(row.querySelector(".bill-rate")?.value);
        const baseRate = primaryBaseQuantity > 0
            ? roundQuantity(rate / primaryBaseQuantity)
            : rate;
        return roundMoney(baseQuantity * baseRate);
    }

    function addLine() {
        lines.appendChild(template.content.cloneNode(true));
        reindexLines();
        const row = lines.lastElementChild;
        row.querySelector(".bill-item").focus();
        updateTotals();
        return row;
    }

    function updateTotals() {
        const party = partySelect?.selectedOptions?.[0];
        const partyState = party?.dataset.partyState || "";
        const companyState = form.dataset.companyState || "";
        const isInterstate = isReturn
            ? returnIsInterstate
            : Boolean(partyState && companyState && partyState !== companyState);
        const totals = { taxable: 0, cgst: 0, sgst: 0, igst: 0 };

        lines.querySelectorAll("tr").forEach(function (row) {
            syncSecondaryQuantity(row);
            const item = row.querySelector(".bill-item").selectedOptions[0];
            const discount = numberFrom(row.querySelector(".bill-discount").value);
            const value = lineValue(row);
            const taxable = Math.max(0, roundMoney(value - discount));
            const cgstRate = numberFrom(item?.dataset.cgstRate);
            const sgstRate = numberFrom(item?.dataset.sgstRate);
            const igstRate = numberFrom(item?.dataset.igstRate);
            const lineCgst = isInterstate ? 0 : roundMoney(taxable * cgstRate / 100);
            const lineSgst = isInterstate ? 0 : roundMoney(taxable * sgstRate / 100);
            const lineIgst = isInterstate ? roundMoney(taxable * igstRate / 100) : 0;
            const taxRate = isInterstate ? igstRate : cgstRate + sgstRate;

            totals.taxable += taxable;
            totals.cgst += lineCgst;
            totals.sgst += lineSgst;
            totals.igst += lineIgst;

            row.querySelector(".bill-line-tax-rate").textContent = formatNumber(taxRate) + "%";
            row.querySelector(".bill-line-amount").textContent = formatNumber(taxable + lineCgst + lineSgst + lineIgst);

            const discountInput = row.querySelector(".bill-discount");
            discountInput.setCustomValidity(discount > value
                ? "Discount cannot exceed the line value."
                : "");
        });

        const taxable = roundMoney(totals.taxable);
        const cgst = roundMoney(totals.cgst);
        const sgst = roundMoney(totals.sgst);
        const igst = roundMoney(totals.igst);
        const gross = roundMoney(taxable + cgst + sgst + igst);
        const grandTotal = Math.round(gross);
        const roundOff = roundMoney(grandTotal - gross);

        form.querySelector(".bill-total-taxable").textContent = formatCurrency(taxable);
        form.querySelector(".bill-total-cgst").textContent = formatCurrency(cgst);
        form.querySelector(".bill-total-sgst").textContent = formatCurrency(sgst);
        form.querySelector(".bill-total-igst").textContent = formatCurrency(igst);
        form.querySelector(".bill-total-roundoff").textContent = formatCurrency(roundOff);
        form.querySelector(".bill-total-grand").textContent = formatCurrency(grandTotal);
        form.querySelector(".bill-amount-words").textContent = amountInWords(grandTotal);
        const browserGrand = form.querySelector(".bill-browser-grand");
        if (browserGrand) {
            browserGrand.value = grandTotal.toFixed(2);
        }
        updatePaymentSplits(grandTotal);
    }

    function updatePaymentSplits(grandTotal) {
        const cashInput = form.querySelector(".bill-cash-amount");
        const cash = numberFrom(cashInput?.value);
        const bankRows = Array.from(form.querySelectorAll(".bill-bank-split"));
        let paid = cash;
        const hiddenContainer = form.querySelector("#billPaymentHidden");
        if (!hiddenContainer) {
            return;
        }
        hiddenContainer.innerHTML = "";

        const modeOptions = form.querySelector("#billPaymentModeOptions");
        const allModes = Array.from(modeOptions?.options || []);
        const cashOption = allModes.find(option => option.dataset.kind === "CASH") ||
            allModes.find(option => option.text.toLowerCase() === "cash");
        const creditOption = allModes.find(option => option.dataset.kind === "CREDIT");

        if (cash > 0 && cashOption) {
            hiddenContainer.insertAdjacentHTML("beforeend",
                `<input type="hidden" name="PaymentSplits[0].PaymentModeId" value="${cashOption.value}" />` +
                `<input type="hidden" name="PaymentSplits[0].Amount" value="${cash.toFixed(2)}" />`);
        }

        let splitIndex = cash > 0 && cashOption ? 1 : 0;
        bankRows.forEach(function (row) {
            const modeId = row.querySelector(".bill-bank-mode")?.value;
            const bankId = row.querySelector(".bill-bank-account")?.value;
            const amount = numberFrom(row.querySelector(".bill-bank-amount")?.value);
            const reference = row.querySelector(".bill-bank-reference")?.value || "";
            if (amount <= 0) {
                return;
            }
            paid += amount;
            hiddenContainer.insertAdjacentHTML("beforeend",
                `<input type="hidden" name="PaymentSplits[${splitIndex}].PaymentModeId" value="${modeId}" />` +
                (bankId ? `<input type="hidden" name="PaymentSplits[${splitIndex}].BankAccountId" value="${bankId}" />` : "") +
                `<input type="hidden" name="PaymentSplits[${splitIndex}].Amount" value="${amount.toFixed(2)}" />` +
                `<input type="hidden" name="PaymentSplits[${splitIndex}].ReferenceNo" value="${reference.replace(/"/g, "&quot;")}" />`);
            splitIndex++;
        });

        paid = roundMoney(paid);
        const udhar = roundMoney(Math.max(0, grandTotal - paid));
        // Send the unpaid remainder as an explicit Credit / Udhar split. Without any split the
        // server falls back to the header payment mode and would post "All udhar" as fully paid.
        if (udhar > 0 && creditOption) {
            hiddenContainer.insertAdjacentHTML("beforeend",
                `<input type="hidden" name="PaymentSplits[${splitIndex}].PaymentModeId" value="${creditOption.value}" />` +
                `<input type="hidden" name="PaymentSplits[${splitIndex}].Amount" value="${udhar.toFixed(2)}" />`);
            splitIndex++;
        }
        form.querySelector(".bill-payment-paid").textContent = formatCurrency(paid);
        form.querySelector(".bill-payment-udhar").textContent = formatCurrency(udhar);
        const warning = form.querySelector("#billPaymentWarning");
        if (paid > grandTotal) {
            warning.textContent = "Payment splits exceed the bill total.";
            warning.classList.remove("d-none");
        } else if (udhar > 0) {
            warning.textContent = "Udhar is the automatic unpaid remainder.";
            warning.classList.remove("d-none");
        } else {
            warning.classList.add("d-none");
        }
    }

    function currentBranchCode() {
        return branchSelect?.value || form.querySelector('input[name="BCode"]')?.value || "";
    }

    function updateReturnLineDiscount(row) {
        const originalQuantity = numberFrom(row.dataset.returnOriginalQuantity);
        const originalDiscount = numberFrom(row.dataset.returnOriginalDiscount);
        const currentBaseQuantity = numberFrom(row.querySelector(".bill-browser-base")?.value);
        const discount = originalQuantity > 0
            ? roundMoney(originalDiscount * currentBaseQuantity / originalQuantity)
            : 0;
        const amount = row.querySelector(".bill-discount");
        const percent = row.querySelector(".bill-discount-percent");
        amount.value = discount.toFixed(2);
        percent.value = "";
    }

    function clearReturnLines(resetInterstate = true, invalidateRequest = true) {
        if (invalidateRequest) {
            returnLinesRequest++;
            returnLinesLoading = false;
        }
        lines.innerHTML = "";
        if (originalVoucherInput) {
            originalVoucherInput.value = "";
        }
        if (resetInterstate) {
            returnIsInterstate = false;
        }
        updateTotals();
    }

    async function loadReturnSources() {
        if (!isReturn || !returnSourceSelect) return;
        const requestId = ++returnSourceRequest;
        clearReturnLines();
        returnSourceSelect.disabled = true;
        returnSourceSelect.replaceChildren();

        const branchCode = currentBranchCode();
        const partyId = partySelect?.value || "";
        if (!branchCode || !partyId) {
            returnSourceSelect.add(new Option(
                !branchCode ? "Select one branch first" : "Select a party first", ""));
            return;
        }

        returnSourceSelect.add(new Option("Loading original bills...", ""));
        try {
            const url = new URL(form.dataset.returnSourcesUrl, window.location.origin);
            url.searchParams.set("billType", billType);
            url.searchParams.set("partyId", partyId);
            url.searchParams.set("bCode", branchCode);
            const response = await fetch(url.toString(), { headers: { Accept: "application/json" } });
            const sources = await response.json();
            if (requestId !== returnSourceRequest) return;
            if (!response.ok) {
                throw new Error(sources.message || "Could not load original bills.");
            }
            if (!Array.isArray(sources)) {
                throw new Error("The original-bill response was not valid.");
            }

            returnSourceSelect.replaceChildren();
            returnSourceSelect.add(new Option("Select original bill", ""));
            sources.forEach(function (source) {
                const date = String(source.voucherDate || "").slice(0, 10);
                const option = new Option(
                    `${source.voucherNumber} · ${date} · ${formatCurrency(numberFrom(source.total))}`,
                    String(source.voucherId));
                option.dataset.isInterstate = String(source.isInterstate === true);
                returnSourceSelect.add(option);
            });
            if (sources.length === 0) {
                returnSourceSelect.add(new Option("No eligible posted bills found", ""));
                returnSourceSelect.disabled = true;
            } else {
                returnSourceSelect.disabled = false;
            }
        } catch (error) {
            if (requestId !== returnSourceRequest) return;
            returnSourceSelect.replaceChildren(new Option("Could not load original bills", ""));
            showSaveMessage(error.message || "Could not load original bills.", false);
        }
    }

    async function loadReturnLines(originalVoucherId) {
        if (!isReturn || !originalVoucherInput) return;
        clearReturnLines(false);
        const branchCode = currentBranchCode();
        if (!branchCode) {
            showSaveMessage("Select one branch before choosing an original bill.", false);
            return;
        }

        const requestId = ++returnLinesRequest;
        returnLinesLoading = true;
        try {
            const url = new URL(form.dataset.returnLinesUrl, window.location.origin);
            url.searchParams.set("billType", billType);
            url.searchParams.set("partyId", partySelect?.value || "");
            url.searchParams.set("originalVoucherId", originalVoucherId);
            url.searchParams.set("bCode", branchCode);
            const response = await fetch(url.toString(), { headers: { Accept: "application/json" } });
            const returnLines = await response.json();
            if (requestId !== returnLinesRequest
                || returnSourceSelect?.value !== String(originalVoucherId)
                || currentBranchCode() !== branchCode) {
                return;
            }
            if (!response.ok) {
                throw new Error(returnLines.message || "Could not load returnable items.");
            }
            if (!Array.isArray(returnLines) || returnLines.length === 0) {
                throw new Error("The selected bill has no remaining returnable items.");
            }

            originalVoucherInput.value = originalVoucherId;
            returnLines.forEach(function (line) {
                const row = addLine();
                const itemSelect = row.querySelector(".bill-item");
                const itemOption = Array.from(itemSelect.options)
                    .find(option => option.value === String(line.itemId));
                const originalQuantity = numberFrom(line.originalQuantity);
                const remainingQuantity = numberFrom(line.remainingQuantity);
                const primaryBaseQuantity = numberFrom(line.primaryBaseQuantity);
                if (!itemOption || originalQuantity <= 0 || remainingQuantity <= 0 || primaryBaseQuantity <= 0) {
                    throw new Error(`Return details for ${line.itemName || "an item"} are incomplete.`);
                }

                itemSelect.value = String(line.itemId);
                itemSelect.dispatchEvent(new Event("change", { bubbles: true }));
                itemOption.dataset.cgstRate = String(line.cgstRate);
                itemOption.dataset.sgstRate = String(line.sgstRate);
                itemOption.dataset.igstRate = String(line.igstRate);

                const itemId = row.querySelector(".bill-return-item-id");
                itemId.name = itemSelect.name;
                itemId.value = String(line.itemId);
                itemSelect.disabled = true;

                const quantity = row.querySelector(".bill-quantity");
                const primaryQuantity = formatQuantity(remainingQuantity / primaryBaseQuantity);
                const primaryQuantityMatches = Math.abs(
                    roundQuantity(numberFrom(primaryQuantity) * primaryBaseQuantity) - remainingQuantity) < 0.000001;
                if (primaryQuantityMatches) {
                    row.dataset.quantityEntryUnit = "primary";
                    quantity.value = primaryQuantity;
                    syncSecondaryQuantity(row, quantity);
                } else {
                    const secondaryInput = row.querySelector(".bill-secondary-quantity");
                    const secondaryBaseQuantity = numberFrom(itemOption.dataset.secondaryBaseQty);
                    const secondaryQuantity = secondaryBaseQuantity > 0
                        ? formatQuantity(remainingQuantity / secondaryBaseQuantity)
                        : "";
                    const secondaryQuantityMatches = secondaryQuantity !== "" && Math.abs(
                        roundQuantity(numberFrom(secondaryQuantity) * secondaryBaseQuantity) - remainingQuantity) < 0.000001;
                    if (!secondaryQuantityMatches) {
                        throw new Error(`The remaining quantity for ${line.itemName} cannot be represented in its configured units.`);
                    }
                    row.dataset.quantityEntryUnit = "secondary";
                    secondaryInput.value = secondaryQuantity;
                    syncSecondaryQuantity(row, secondaryInput);
                }
                row.querySelector(".bill-rate").value = formatNumber(numberFrom(line.rate) * primaryBaseQuantity);
                row.dataset.returnOriginalQuantity = String(originalQuantity);
                row.dataset.returnOriginalDiscount = String(line.discountAmount);
                row.querySelector(".bill-rate").readOnly = true;
                row.querySelector(".bill-discount").readOnly = true;
                row.querySelector(".bill-discount-percent").readOnly = true;
                updateReturnLineDiscount(row);
            });
            updateTotals();
        } catch (error) {
            if (requestId !== returnLinesRequest) return;
            clearReturnLines(false, false);
            showSaveMessage(error.message || "Could not load returnable items.", false);
        } finally {
            if (requestId === returnLinesRequest) {
                returnLinesLoading = false;
            }
        }
    }

    function normalizeMoneyFields() {
        let valid = true;
        form.querySelectorAll(".bill-money").forEach(function (field) {
            field.value = field.value.replace(/,/g, "").trim();
            field.setCustomValidity(/^\d+(\.\d{1,2})?$/.test(field.value)
                ? ""
                : "Enter a non-negative amount with up to 2 decimals.");
            if (!field.checkValidity()) {
                valid = false;
            }
        });
        return valid;
    }

    function lockAfterSave(voucherNumber, voucherId) {
        form.dataset.saved = "true";
        document.getElementById("voucherNumber").value = voucherNumber;
        form.querySelectorAll('input:not([type="hidden"]), select, textarea').forEach(function (field) {
            field.disabled = true;
        });
        form.querySelectorAll("button").forEach(function (button) {
            if (button !== printButton && button !== document.getElementById("cancelBill")) {
                button.disabled = true;
            }
        });
        saveButton.classList.add("d-none");
        printButton.classList.remove("d-none");
        if (canExport) {
            const pdfUrl = new URL(form.dataset.printUrl, window.location.origin);
            pdfUrl.searchParams.set("id", voucherId);
            printPdfLink.href = pdfUrl.toString();
            printPdfLink.dataset.erpDownload = "";
            printPdfLink.classList.remove("d-none");
        }
        if (canUpdate && !isReturn) {
            const dispatchUrl = new URL(form.dataset.dispatchUrl, window.location.origin);
            dispatchUrl.searchParams.set("id", voucherId);
            editDispatchLink.href = dispatchUrl.toString();
            editDispatchLink.classList.remove("d-none");
        }
        document.getElementById("cancelBill").textContent = "Back to bills";
    }

    let shipToAddressEdited = false;
    shipToAddress?.addEventListener("input", function () {
        shipToAddressEdited = true;
    });
    partySelect?.addEventListener("change", function () {
        if (shipToAddress && !shipToAddressEdited) {
            shipToAddress.value = partySelect.selectedOptions[0]?.dataset.shippingAddress || "";
        }
        if (isReturn) {
            loadReturnSources();
        }
    });
    branchSelect?.addEventListener("change", function () {
        if (isReturn) {
            loadReturnSources();
        }
    });
    returnSourceSelect?.addEventListener("change", function () {
        const selectedSource = returnSourceSelect.selectedOptions[0];
        returnIsInterstate = selectedSource?.dataset.isInterstate === "true";
        const originalVoucherId = returnSourceSelect.value;
        if (originalVoucherId) {
            loadReturnLines(originalVoucherId);
        } else {
            clearReturnLines();
        }
    });
    if (isReturn && partySelect?.value) {
        loadReturnSources();
    }

    lines.querySelectorAll("tr").forEach(syncSecondaryQuantity);
    updateTotals();

    document.querySelectorAll(".js-date-display").forEach(function (field) {
        field.addEventListener("input", function () {
            field.classList.remove("is-invalid");
        });
    });

    form.addEventListener("input", clearFieldError);
    form.addEventListener("change", clearFieldError);
    form.addEventListener("input", function (event) {
        const quantity = event.target.closest(".bill-quantity, .bill-secondary-quantity");
        if (quantity) {
            const row = quantity.closest("tr");
            syncSecondaryQuantity(row, quantity);
            if (isReturn) {
                updateReturnLineDiscount(row);
            }
        }
        updateTotals();
    });
    form.addEventListener("change", function (event) {
        if (event.target.matches(".bill-item")) {
            const row = event.target.closest("tr");
            const item = event.target.selectedOptions[0];
            const rate = isSale ? numberFrom(item.dataset.saleRate) : numberFrom(item.dataset.purchaseRate);
            const primaryBaseQuantity = numberFrom(item.dataset.primaryBaseQty);
            const rateUnitBaseQuantity = numberFrom(isSale
                ? item.dataset.saleRateUnitBaseQty
                : item.dataset.purchaseRateUnitBaseQty);
            const displayedRate = rateUnitBaseQuantity > 0
                ? rate * primaryBaseQuantity / rateUnitBaseQuantity
                : rate;
            row.querySelector(".bill-rate").value = formatNumber(displayedRate);
            syncSecondaryQuantity(row, row.querySelector(".bill-quantity"));
        }
        updateTotals();
    });

    form.querySelectorAll(".bill-money").forEach(function (field) {
        field.addEventListener("focus", function () {
            field.value = field.value.replace(/,/g, "");
            field.setCustomValidity("");
        });
        field.addEventListener("blur", function () {
            const amount = Number(field.value.replace(/,/g, ""));
            if (Number.isFinite(amount) && field.value.trim() !== "") {
                field.value = formatNumber(amount);
            }
        });
    });

    function grandTotalValue() {
        const hidden = form.querySelector(".bill-browser-grand");
        return numberFrom(hidden?.value);
    }

    function setAllPayment(cashAmount, bankAmount) {
        const cash = form.querySelector(".bill-cash-amount");
        if (cash) cash.value = roundMoney(cashAmount).toFixed(2);
        form.querySelectorAll(".bill-bank-split").forEach(function (row, index) {
            const amount = row.querySelector(".bill-bank-amount");
            if (amount) amount.value = (index === 0 ? roundMoney(bankAmount).toFixed(2) : "0.00");
        });
        updatePaymentSplits(grandTotalValue());
    }

    document.getElementById("billFullCash")?.addEventListener("click", function () {
        setAllPayment(grandTotalValue(), 0);
    });
    document.getElementById("billFullBank")?.addEventListener("click", function () {
        const firstMode = form.querySelector(".bill-bank-mode");
        if (firstMode && !firstMode.value) {
            firstMode.value = firstMode.querySelector("option:not([value=''])")?.value || "";
        }
        setAllPayment(0, grandTotalValue());
    });
    document.getElementById("billAllUdhar")?.addEventListener("click", function () {
        setAllPayment(0, 0);
        updatePaymentSplits(grandTotalValue());
    });
    document.querySelectorAll(".bill-cash-amount,.bill-bank-amount,.bill-bank-mode,.bill-bank-account,.bill-bank-reference")
        .forEach(function (field) {
            field.addEventListener("input", function () { updatePaymentSplits(grandTotalValue()); });
            field.addEventListener("change", function () { updatePaymentSplits(grandTotalValue()); });
        });
    document.getElementById("billAddBankSplit")?.addEventListener("click", function () {
        const container = document.getElementById("billBankSplits");
        const first = container?.querySelector(".bill-bank-split");
        if (!container || !first) return;
        const clone = first.cloneNode(true);
        clone.querySelectorAll("input").forEach(function (input) { input.value = input.classList.contains("bill-bank-amount") ? "0.00" : ""; });
        clone.querySelectorAll("select").forEach(function (select) { select.selectedIndex = 0; });
        container.appendChild(clone);
        clone.querySelectorAll("input,select").forEach(function (field) {
            field.addEventListener("input", function () { updatePaymentSplits(grandTotalValue()); });
            field.addEventListener("change", function () { updatePaymentSplits(grandTotalValue()); });
        });
    });

    form.addEventListener("input", function (event) {
        if (isReturn) {
            return;
        }
        const percent = event.target.closest(".bill-discount-percent");
        if (percent) {
            const row = percent.closest("tr");
            const amount = row.querySelector(".bill-discount");
            amount.value = roundMoney(lineValue(row) * numberFrom(percent.value) / 100).toFixed(2);
            updateTotals();
        }
        const amount = event.target.closest(".bill-discount");
        if (amount) {
            const row = amount.closest("tr");
            const percent = row.querySelector(".bill-discount-percent");
            const value = lineValue(row);
            percent.value = value > 0
                ? (numberFrom(amount.value) * 100 / value).toFixed(2)
                : "0.00";
        }
    });

    function antiForgeryToken() {
        return form.querySelector('input[name="__RequestVerificationToken"]')?.value || "";
    }

    function postQuickCreate(url, formId) {
        const quickForm = document.getElementById(formId);
        if (!quickForm) return Promise.reject(new Error("Quick-add form not found."));
        const data = new FormData(quickForm);
        data.set("__RequestVerificationToken", antiForgeryToken());
        return fetch(url, {
            method: "POST",
            body: data,
            headers: { "X-Requested-With": "XMLHttpRequest" }
        }).then(async response => {
            const payload = await response.json();
            if (!response.ok || !payload.success) {
                if (payload.data?.id) {
                    throw new Error(payload.message || "This item already exists.");
                }
                throw new Error(payload.message || "Could not create this item.");
            }
            return payload.data;
        });
    }

    function addPartyQuickButton() {
        if (!partySelect || isReturn) return;
        if (!partySelect.parentElement.querySelector(".bill-party-search")) {
            const search = document.createElement("input");
            search.type = "search";
            search.className = "form-control form-control-sm mb-1 bill-party-search";
            search.placeholder = "Search party...";
            search.addEventListener("input", function () {
                const term = search.value.toLowerCase();
                Array.from(partySelect.options).forEach(function (option) {
                    option.hidden = Boolean(term) && !option.text.toLowerCase().includes(term);
                });
            });
            partySelect.parentElement.insertBefore(search, partySelect);
        }
        let wrapper = partySelect.parentElement.querySelector(".bill-party-new");
        if (!wrapper) {
            wrapper = document.createElement("button");
            wrapper.type = "button";
            wrapper.className = "btn btn-sm btn-outline-primary mt-2 bill-party-new";
            wrapper.textContent = "+ New";
            partySelect.parentElement.appendChild(wrapper);
        }
        wrapper.onclick = () => window.jQuery("#quickPartyModal").modal("show");
    }

    function addProductQuickButtons() {
        if (isReturn) return;
        lines.querySelectorAll(".bill-item").forEach(function (select) {
            const cell = select.closest("td");
            if (!cell || cell.querySelector(".bill-product-new")) return;
            const search = document.createElement("input");
            search.type = "search";
            search.className = "form-control form-control-sm mb-1 bill-product-search";
            search.placeholder = "Search product...";
            search.addEventListener("input", function () {
                const term = search.value.toLowerCase();
                Array.from(select.options).forEach(function (option) {
                    option.hidden = Boolean(term) && !option.text.toLowerCase().includes(term);
                });
            });
            cell.insertBefore(search, select);
            const button = document.createElement("button");
            button.type = "button";
            button.className = "btn btn-sm btn-outline-primary mt-2 bill-product-new";
            button.textContent = "+ New";
            button.onclick = () => {
                window.billQuickProductRow = select.closest("tr");
                window.jQuery("#quickProductModal").modal("show");
            };
            cell.appendChild(button);
        });
    }

    addPartyQuickButton();
    addProductQuickButtons();

    document.getElementById("quickPartyForm")?.addEventListener("submit", function (event) {
        event.preventDefault();
        const url = isSale
            ? "/Customer/Party/QuickCreate"
            : "/Vendor/Party/QuickCreate";
        postQuickCreate(url, "quickPartyForm").then(function (party) {
            const option = document.createElement("option");
            option.value = party.id;
            option.textContent = party.name;
            option.dataset.partyState = party.stateCode || "";
            partySelect.appendChild(option);
            partySelect.value = party.id;
            partySelect.dispatchEvent(new Event("change", { bubbles: true }));
            window.jQuery("#quickPartyModal").modal("hide");
            updateTotals();
        }).catch(function (error) {
            showSaveMessage(error.message, false);
        });
    });

    document.getElementById("quickProductForm")?.addEventListener("submit", function (event) {
        event.preventDefault();
        postQuickCreate("/Inventory/Item/QuickCreate", "quickProductForm").then(function (item) {
            const target = window.billQuickProductRow?.querySelector(".bill-item");
            document.querySelectorAll(".bill-item").forEach(function (select) {
                const option = Array.from(select.options).find(candidate => candidate.value === String(item.id));
                if (!option) {
                    const created = document.createElement("option");
                    created.value = item.id;
                    created.textContent = item.name + " (" + item.unit + ")";
                    created.dataset.unit = item.unit || "";
                    created.dataset.secondaryUnit = item.secondaryUnit || "";
                    created.dataset.conversionFactor = item.conversionFactor || "";
                    created.dataset.primaryUnitId = item.primaryUnitId || "";
                    created.dataset.secondaryUnitId = item.secondaryUnitId || "";
                    created.dataset.primaryBaseQty = item.primaryBaseQuantity || "";
                    created.dataset.secondaryBaseQty = item.secondaryBaseQuantity || "";
                    created.dataset.saleRate = item.saleRate || "0";
                    created.dataset.purchaseRate = item.purchaseRate || "0";
                    created.dataset.saleRateUnit = item.saleRateUnit || item.unit || "";
                    created.dataset.purchaseRateUnit = item.purchaseRateUnit || item.unit || "";
                    created.dataset.saleRateUnitBaseQty = item.saleRateUnitBaseQuantity || "1";
                    created.dataset.purchaseRateUnitBaseQty = item.purchaseRateUnitBaseQuantity || "1";
                    created.dataset.cgstRate = item.cgstRate || "0";
                    created.dataset.sgstRate = item.sgstRate || "0";
                    created.dataset.igstRate = item.igstRate || "0";
                    select.appendChild(created);
                }
            });
            if (target) {
                target.value = item.id;
                target.dispatchEvent(new Event("change", { bubbles: true }));
            }
            window.jQuery("#quickProductModal").modal("hide");
            updateTotals();
        }).catch(function (error) {
            showSaveMessage(error.message, false);
        });
    });

    document.getElementById("quickUnitForm")?.addEventListener("submit", function (event) {
        event.preventDefault();
        postQuickCreate("/Inventory/Unit/QuickCreate", "quickUnitForm").then(function (unit) {
            const baseSelect = document.querySelector('#quickProductForm [name="baseUnitId"]');
            if (baseSelect) {
                const option = Array.from(baseSelect.options).find(candidate => candidate.value === String(unit.id));
                if (!option) {
                    baseSelect.appendChild(new Option(unit.name + " (" + unit.symbol + ")", unit.id));
                }
                baseSelect.value = unit.id;
            }
            window.jQuery("#quickUnitModal").modal("hide");
        }).catch(function (error) {
            showSaveMessage(error.message, false);
        });
    });

    document.getElementById("quickAddUnitButton")?.addEventListener("click", function () {
        window.jQuery("#quickUnitModal").modal("show");
    });

    document.addEventListener("keydown", function (event) {
        if (!(event.ctrlKey && event.shiftKey && event.key.toLowerCase() === "n")) {
            return;
        }
        const active = document.activeElement;
        if (!isReturn && active?.matches("#PartyId, [name$='.PartyId']")) {
            window.jQuery("#quickPartyModal").modal("show");
        } else if (!isReturn && active?.matches(".bill-item")) {
            window.billQuickProductRow = active.closest("tr");
            window.jQuery("#quickProductModal").modal("show");
        } else if (active?.matches('[name="baseUnitId"]')) {
            window.jQuery("#quickUnitModal").modal("show");
        }
    });

    addLineButton?.addEventListener("click", function () {
        addLine();
        addProductQuickButtons();
    });
    lines.addEventListener("click", function (event) {
        const removeButton = event.target.closest(".remove-bill-line");
        if (removeButton) {
            removeButton.closest("tr").remove();
            reindexLines();
            updateTotals();
        }
    });

    form.addEventListener("keydown", function (event) {
        if (event.key !== "Enter" || event.target.matches("textarea, button")) {
            return;
        }
        if (event.target.closest('input[readonly]')) {
            event.preventDefault();
            return;
        }
        const current = event.target.closest('input:not([type="hidden"]):not([readonly]), select');
        if (!current) {
            return;
        }

        event.preventDefault();
        const fields = Array.from(form.querySelectorAll(
            'input:not([type="hidden"]):not([readonly]):not(:disabled):not(.js-date-picker), select:not(:disabled), textarea:not(:disabled)'))
            .filter(field => field.offsetParent !== null);
        const index = fields.indexOf(current);
        const row = current.closest("#billLines tr");
        if (row) {
            const rowFields = Array.from(row.querySelectorAll(
                'input:not([type="hidden"]):not(:disabled), select:not(:disabled)'))
                .filter(field => field.offsetParent !== null);
            if (!isReturn && rowFields[rowFields.length - 1] === current && lines.lastElementChild === row) {
                addLine();
                return;
            }
        }
        fields[index + 1]?.focus();
    });

    document.addEventListener("keydown", function (event) {
        if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === "s" && !form.dataset.saved) {
            event.preventDefault();
            form.requestSubmit(saveButton);
        } else if (event.key === "Escape" && !form.dataset.saved) {
            event.preventDefault();
            document.getElementById("cancelBill").click();
        }
    });

    form.addEventListener("submit", async function (event) {
        event.preventDefault();
        event.stopPropagation();
        if (form.dataset.saved) {
            return;
        }
        if (isReturn && (returnLinesLoading || !originalVoucherInput?.value)) {
            showSaveMessage(returnLinesLoading
                ? "Wait for the return items to finish loading."
                : "Select an original bill and load its returnable items.", false);
            return;
        }

        normalizeMoneyFields();
        form.classList.add("was-validated");
        if (!form.checkValidity()) {
            form.querySelector(":invalid")?.focus();
            return;
        }

        saveButton.disabled = true;
        saveAlert.classList.add("d-none");
        try {
            const response = await window.erpAjax.postForm($(form));
            if (!response.success) {
                showSaveMessage(response.message || "The bill could not be saved.", false);
                showFieldErrors(response.fieldErrors);
                window.erpAjax.showMessage(response);
                return;
            }

            const voucherNumber = response.data?.number || `#${response.data?.voucherId || ""}`;
            showSaveMessage(`${form.dataset.billLabel} bill ${voucherNumber} posted successfully.`, true);
            lockAfterSave(voucherNumber, response.data?.voucherId);
            window.erpAjax.showMessage(response);
        } catch (error) {
            const response = error.responseJSON || {};
            showSaveMessage(response.message || "The bill could not be saved. Check the details and try again.", false);
            showFieldErrors(response.fieldErrors);
            window.erpAjax.showMessage({ success: false, message: response.message || "The bill could not be saved." });
        } finally {
            if (!form.dataset.saved) {
                saveButton.disabled = false;
            }
        }
    }, true);

    printButton.addEventListener("click", function () {
        if (form.dataset.saved) {
            window.print();
        }
    });
})();
