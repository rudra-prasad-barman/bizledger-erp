(function () {
    "use strict";

    const root = document.getElementById("dashboardRoot");
    if (!root) return;

    const rangeSelect = document.getElementById("dashboardRange");
    const branchSelect = document.getElementById("dashboardBranch");
    const fromInput = document.getElementById("dashboardFrom");
    const toInput = document.getElementById("dashboardTo");
    const filterForm = document.getElementById("dashboardFilter");
    const rangeLabel = document.getElementById("dashboardRangeLabel");
    const errorPanel = document.getElementById("dashboardError");
    const status = document.getElementById("dashboardStatus");
    const filterSubmitButton = filterForm.querySelector('button[type="submit"]');
    const filterSubmitLabel = filterSubmitButton.innerHTML;
    const recentTable = document.getElementById("recentVouchersTable");
    const recentRows = document.getElementById("recentVoucherRows");
    const chartInstances = new Map();
    let latestRequest = 0;
    let lastData = null;
    let productSort = "profit";
    let stockFilter = "ALL";
    const supportedRanges = new Set([
        "TODAY",
        "YESTERDAY",
        "LAST_7_DAYS",
        "LAST_30_DAYS",
        "THIS_MONTH",
        "THIS_FINANCIAL_YEAR",
        "CUSTOM"
    ]);

    const currencyFormat = new Intl.NumberFormat("en-IN", {
        style: "currency",
        currency: "INR",
        minimumFractionDigits: 2,
        maximumFractionDigits: 2
    });
    const wholeCurrencyFormat = new Intl.NumberFormat("en-IN", {
        style: "currency",
        currency: "INR",
        maximumFractionDigits: 0
    });
    const compactCurrencyFormat = new Intl.NumberFormat("en-IN", {
        style: "currency",
        currency: "INR",
        notation: "compact",
        maximumFractionDigits: 1
    });
    const quantityFormat = new Intl.NumberFormat("en-IN", {
        minimumFractionDigits: 0,
        maximumFractionDigits: 3
    });
    const countFormat = new Intl.NumberFormat("en-IN");
    const dayDateFormat = new Intl.DateTimeFormat("en-GB", {
        day: "numeric",
        month: "short",
        year: "numeric"
    });
    const shortDayFormat = new Intl.DateTimeFormat("en-GB", {
        day: "numeric",
        month: "short"
    });
    const monthDateFormat = new Intl.DateTimeFormat("en-GB", {
        month: "short",
        year: "2-digit"
    });

    // Validated with the dataviz palette checker (light surface): blue / red / green pass all pairs;
    // blue / orange / aqua pass adjacent pairs. Orange and aqua sit below 3:1 on white, so every
    // chart that uses them also has a legend, a table or direct labels.
    const colors = {
        moneyIn: "#257de0",
        moneyOut: "#ec4647",
        profit: "#008a17",
        series: ["#257de0", "#f47230", "#00b894"],
        ink: "#191919",
        inkSoft: "#666666",
        grid: "#e7e7e7",
        axis: "#c2c2c2"
    };

    function chartDefaults() {
        if (typeof window.Chart !== "function") return;
        window.Chart.defaults.font.family = 'system-ui, -apple-system, "Segoe UI", sans-serif';
        window.Chart.defaults.font.size = 12;
        window.Chart.defaults.color = colors.inkSoft;
    }
    chartDefaults();

    function toNumber(value) {
        const number = Number(value);
        return Number.isFinite(number) ? number : 0;
    }

    function hasValue(value) {
        return value !== null && value !== undefined && Number.isFinite(Number(value));
    }

    function formatMoney(value) {
        return hasValue(value) ? currencyFormat.format(Number(value)) : "—";
    }

    function formatWholeMoney(value) {
        return hasValue(value) ? wholeCurrencyFormat.format(Number(value)) : "—";
    }

    function formatCompactMoney(value) {
        return hasValue(value) ? compactCurrencyFormat.format(Number(value)) : "—";
    }

    function formatQuantity(value) {
        return hasValue(value) ? quantityFormat.format(Number(value)) : "—";
    }

    function parseDate(value) {
        return new Date(`${value}T00:00:00`);
    }

    function formatDate(value) {
        const date = parseDate(value);
        return Number.isNaN(date.getTime())
            ? value
            : dayDateFormat.format(date);
    }

    function formatPeriod(value, interval) {
        const date = parseDate(value);
        if (Number.isNaN(date.getTime())) return value;
        return interval === "MONTH" ? monthDateFormat.format(date) : shortDayFormat.format(date);
    }

    function formatInterval(interval) {
        return interval === "MONTH" ? "By month" : interval === "WEEK" ? "By week" : "By day";
    }

    function setError(message) {
        errorPanel.textContent = message;
        errorPanel.hidden = false;
        status.textContent = message;
    }

    function clearError() {
        errorPanel.textContent = "";
        errorPanel.hidden = true;
    }

    function setFilterLoading(loading) {
        filterSubmitButton.disabled = loading;
        filterSubmitButton.innerHTML = loading
            ? '<span class="spinner-border spinner-border-sm" role="status" aria-hidden="true"></span> Loading...'
            : filterSubmitLabel;
    }

    function readPreference(key) {
        try {
            return window.localStorage.getItem(key);
        } catch (error) {
            console.warn("Dashboard filter preference could not be read.", error);
            return null;
        }
    }

    function savePreference(key, value) {
        try {
            window.localStorage.setItem(key, value);
        } catch (error) {
            console.warn("Dashboard filter preference could not be saved.", error);
        }
    }

    function makeReportUrl(reportType, from, to) {
        const url = new URL(root.dataset.reportUrl, window.location.origin);
        url.searchParams.set("ReportType", reportType);
        url.searchParams.set("From", from);
        url.searchParams.set("To", to);
        url.searchParams.set("Run", "true");
        return `${url.pathname}${url.search}`;
    }

    function element(tag, className, text) {
        const node = document.createElement(tag);
        if (className) node.className = className;
        if (text !== undefined && text !== null) node.textContent = text;
        return node;
    }

    function appendCell(row, value, className) {
        const cell = element("td", className, value);
        row.append(cell);
        return cell;
    }

    function emptyRow(body, columns, message) {
        const row = document.createElement("tr");
        const cell = appendCell(row, message, "text-center text-muted py-4");
        cell.colSpan = columns;
        body.append(row);
    }

    function show(id, visible) {
        const node = document.getElementById(id);
        if (node) node.hidden = !visible;
        return node;
    }

    // ---------- Charts ----------

    function destroyChart(canvasId) {
        const chart = chartInstances.get(canvasId);
        if (chart) {
            chart.destroy();
            chartInstances.delete(canvasId);
        }
    }

    function makeChart(canvasId, emptyId, hasData, config, message) {
        destroyChart(canvasId);
        const canvas = document.getElementById(canvasId);
        const empty = document.getElementById(emptyId);
        canvas.hidden = !hasData;
        empty.hidden = hasData;
        if (message) empty.textContent = message;
        if (!hasData || typeof window.Chart !== "function") return;
        chartInstances.set(canvasId, new window.Chart(canvas, config));
    }

    function baseTooltip() {
        return {
            backgroundColor: "#ffffff",
            titleColor: colors.ink,
            bodyColor: colors.ink,
            borderColor: "rgba(11,11,11,0.12)",
            borderWidth: 1,
            padding: 10,
            boxPadding: 4,
            usePointStyle: true,
            titleFont: { weight: "600" }
        };
    }

    function moneyAxis(axisTitle) {
        return {
            beginAtZero: true,
            grid: { color: colors.grid, drawTicks: false },
            border: { display: false },
            title: axisTitle ? { display: true, text: axisTitle, color: colors.inkSoft } : undefined,
            ticks: {
                color: colors.inkSoft,
                padding: 8,
                callback: value => formatCompactMoney(value)
            }
        };
    }

    function categoryAxis() {
        return {
            grid: { display: false },
            border: { color: colors.axis },
            ticks: { color: colors.inkSoft, maxRotation: 0, autoSkip: true, autoSkipPadding: 12 }
        };
    }

    // Writes a value label above (or for a horizontal chart, after) each bar. Used only on charts
    // with few bars, where the number is the point of the figure.
    const barValueLabels = {
        id: "barValueLabels",
        afterDatasetsDraw(chart, args, options) {
            if (!options || !options.enabled) return;
            const { ctx, chartArea } = chart;
            const horizontal = chart.options.indexAxis === "y";
            ctx.save();
            ctx.font = '600 11px system-ui, -apple-system, "Segoe UI", sans-serif';
            ctx.fillStyle = colors.ink;
            chart.data.datasets.forEach((dataset, datasetIndex) => {
                const meta = chart.getDatasetMeta(datasetIndex);
                if (meta.hidden) return;
                meta.data.forEach((bar, index) => {
                    const label = options.labels ? options.labels[index] : null;
                    if (!label) return;
                    if (horizontal) {
                        const raw = dataset.data[index];
                        const end = Array.isArray(raw) ? raw[1] : raw;
                        const negative = Number(end) < 0;
                        ctx.textBaseline = "middle";
                        // Negative bars grow left towards the item names, so their label sits just
                        // right of the zero line instead of over the names.
                        ctx.textAlign = "left";
                        const x = negative
                            ? Math.min(bar.base + 6, chartArea.right - 2)
                            : Math.min(bar.x + 6, chartArea.right - 2);
                        ctx.fillText(label, x, bar.y);
                    } else {
                        ctx.textAlign = "center";
                        ctx.textBaseline = "bottom";
                        const top = Math.min(bar.y, bar.base);
                        ctx.fillText(label, bar.x, Math.max(top - 6, chartArea.top + 12));
                    }
                });
            });
            ctx.restore();
        }
    };

    // ---------- Plain-language profit ----------

    function renderVerdict(data) {
        const verdict = document.getElementById("profitVerdict");
        const profit = data.profit;
        verdict.hidden = !data.visibility.showProfit || !profit;
        if (verdict.hidden) return;

        const net = toNumber(profit.netProfit);
        const state = net > 0 ? "profit" : net < 0 ? "loss" : "even";
        verdict.dataset.state = state;
        const icon = document.querySelector("#profitVerdictIcon i");
        icon.className = state === "profit"
            ? "bi bi-graph-up-arrow"
            : state === "loss" ? "bi bi-graph-down-arrow" : "bi bi-dash-lg";
        document.getElementById("profitVerdictBadge").textContent =
            state === "profit" ? "Profit" : state === "loss" ? "Loss" : "No profit, no loss";
        document.getElementById("profitVerdictLead").textContent =
            state === "profit"
                ? "In this period you made a profit of"
                : state === "loss" ? "In this period you are in loss by" : "In this period you broke even";
        document.getElementById("profitVerdictAmount").textContent = formatMoney(Math.abs(net));

        const sales = toNumber(profit.sales);
        const income = sales + toNumber(profit.otherIncome);
        const cogs = toNumber(profit.costOfGoodsSold);
        const expenses = toNumber(profit.runningExpenses);
        let text;
        if (income === 0 && expenses === 0 && cogs === 0) {
            text = "Nothing was sold and no expense was entered in these dates.";
        } else if (state === "profit") {
            const perHundred = income > 0 ? Math.round(net * 100 / income) : 0;
            text = `You keep about ₹${perHundred} out of every ₹100 that comes in.`;
        } else if (state === "loss") {
            text = expenses > 0 && expenses > Math.abs(net)
                ? "Costs and expenses were more than the money that came in. Check your expenses and selling prices."
                : "The cost of the goods and expenses was more than the money that came in.";
        } else {
            text = "Money in and money out were equal.";
        }
        document.getElementById("profitVerdictText").textContent = text;

        const formula = document.getElementById("profitVerdictFormula");
        formula.replaceChildren();
        const parts = [
            ["Sales (no GST, after returns)", sales, "in"],
            ["Other income", toNumber(profit.otherIncome), "in"],
            ["Cost of goods sold", cogs, "out"],
            ["Running expenses", expenses, "out"]
        ];
        parts.forEach(([label, value, kind], index) => {
            if (kind === "in" && index > 0 && value === 0) return;
            const chip = element("span", `dash-formula-chip dash-formula-${kind}`);
            chip.append(element("span", "dash-formula-sign", kind === "in" ? (index === 0 ? "" : "+") : "−"));
            chip.append(element("span", "dash-formula-label", label));
            chip.append(element("strong", null, formatWholeMoney(value)));
            formula.append(chip);
        });

        // The link exists only when the user may open the P&L report; it then opens the same dates.
        const reportLink = document.getElementById("profitVerdictLink");
        if (reportLink.hasAttribute("href")) {
            reportLink.href = makeReportUrl("profit-loss", data.from, data.to);
        } else {
            reportLink.hidden = true;
        }
    }

    function setTile(id, value, visible) {
        const tile = document.getElementById(id);
        if (!tile) return null;
        tile.hidden = !visible || !hasValue(value);
        const valueNode = tile.querySelector(".dash-tile-value");
        if (valueNode) valueNode.textContent = formatWholeMoney(value);
        return tile;
    }

    function renderTiles(data) {
        const cards = data.cards;
        setTile("tileSales", cards.sales, true);
        setTile("tilePurchases", cards.purchases, true);
        setTile("tileExpenses", data.profit ? data.profit.runningExpenses : null, data.visibility.showProfit);
        const cash = setTile("tileCash", cards.cashBank, true);
        if (cash) cash.classList.toggle("is-negative", toNumber(cards.cashBank) < 0);
        setTile("tileReceivables", cards.receivables, true);
        setTile("tilePayables", cards.payables, true);
        const stockValue = (data.inventory || []).reduce((sum, item) => sum + toNumber(item.valuation), 0);
        setTile("tileStockValue", stockValue, data.visibility.showStock);

        const salesHint = document.querySelector('[data-hint="sales"]');
        if (salesHint && data.counts.sales !== null && data.counts.sales !== undefined) {
            salesHint.textContent = `${countFormat.format(data.counts.sales)} bills · bill total with GST`;
        }
        const purchaseHint = document.querySelector('[data-hint="purchases"]');
        if (purchaseHint && data.counts.purchases !== null && data.counts.purchases !== undefined) {
            purchaseHint.textContent = `${countFormat.format(data.counts.purchases)} bills · bill total with GST`;
        }
    }

    function renderCounts(data) {
        const counts = data.counts;
        const fields = {
            Partners: counts.partners,
            Distributors: counts.distributors,
            Vendors: counts.vendors,
            Employees: counts.employees,
            Sales: counts.sales,
            Purchases: counts.purchases
        };

        let visible = 0;
        Object.entries(fields).forEach(([name, value]) => {
            const node = document.getElementById(`count${name}`);
            if (!node) return;
            const card = node.closest(".dashboard-kpi-card");
            const shown = value !== null && value !== undefined;
            node.textContent = shown ? countFormat.format(value) : "—";
            if (card) card.hidden = !shown;
            if (shown) visible += 1;
        });
        const grid = document.querySelector(".dashboard-kpi-grid");
        if (grid) grid.hidden = visible === 0;
    }

    function renderProfitBridge(data) {
        const panel = show("profitBridgePanel", data.visibility.showProfit && !!data.profit);
        if (panel.hidden) {
            destroyChart("profitBridgeChart");
            return;
        }

        const p = data.profit;
        const sales = toNumber(p.sales);
        const other = toNumber(p.otherIncome);
        const cogs = toNumber(p.costOfGoodsSold);
        const expenses = toNumber(p.runningExpenses);
        const net = toNumber(p.netProfit);
        const steps = [];
        let running = 0;
        steps.push({ label: "Sales", start: 0, end: sales, kind: "in", value: sales });
        running = sales;
        if (other !== 0) {
            steps.push({ label: "Other income", start: running, end: running + other, kind: "in", value: other });
            running += other;
        }
        steps.push({ label: "Cost of goods sold", start: running, end: running - cogs, kind: "out", value: -cogs });
        running -= cogs;
        steps.push({ label: "Running expenses", start: running, end: running - expenses, kind: "out", value: -expenses });
        steps.push({
            label: net >= 0 ? "Profit" : "Loss",
            start: 0,
            end: net,
            kind: net >= 0 ? "result" : "out",
            value: net
        });

        const hasData = [sales, other, cogs, expenses, net].some(value => value !== 0);
        const colorFor = step => step.kind === "in"
            ? colors.moneyIn
            : step.kind === "result" ? colors.profit : colors.moneyOut;

        makeChart("profitBridgeChart", "profitBridgeEmpty", hasData, {
            type: "bar",
            plugins: [barValueLabels],
            data: {
                labels: steps.map(step => step.label),
                datasets: [{
                    label: "Amount",
                    data: steps.map(step => [step.start, step.end]),
                    backgroundColor: steps.map(colorFor),
                    borderRadius: 4,
                    borderSkipped: false,
                    maxBarThickness: 64,
                    categoryPercentage: 0.7
                }]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                layout: { padding: { top: 24 } },
                plugins: {
                    legend: { display: false },
                    barValueLabels: {
                        enabled: true,
                        labels: steps.map(step =>
                            `${step.value < 0 ? "−" : ""}${formatCompactMoney(Math.abs(step.value))}`)
                    },
                    tooltip: {
                        ...baseTooltip(),
                        displayColors: false,
                        callbacks: {
                            label: context => {
                                const step = steps[context.dataIndex];
                                if (step.kind === "in") return `Money in: ${formatMoney(step.value)}`;
                                if (step.label === "Loss") return `Loss: ${formatMoney(Math.abs(step.value))}`;
                                if (step.kind === "result") return `Profit left: ${formatMoney(step.value)}`;
                                return `Money out: ${formatMoney(Math.abs(step.value))}`;
                            }
                        }
                    }
                },
                scales: {
                    x: categoryAxis(),
                    y: moneyAxis()
                }
            }
        }, "No sales or expenses in this period.");

        const facts = document.getElementById("profitFacts");
        facts.replaceChildren();
        [
            ["Gross profit", p.grossProfit, "Sales + other income − cost of goods"],
            ["Stock at start", p.openingStock, "Value of goods on the first day"],
            ["Bought in period", p.purchases, "Purchases after returns"],
            ["Stock at end", p.closingStock, "Value of goods left"]
        ].forEach(([label, value, hint]) => {
            const item = element("div", "dash-mini-fact");
            item.title = hint;
            item.append(element("dt", null, label));
            item.append(element("dd", null, formatWholeMoney(value)));
            facts.append(item);
        });
    }

    // ---------- Product-wise profit ----------

    function renderProducts(data) {
        const panel = show("productPanel", data.visibility.showSales);
        if (panel.hidden) {
            destroyChart("productProfitChart");
            return;
        }

        const key = productSort === "sales" ? "sales" : "profit";
        const rows = [...(data.products || [])]
            .sort((a, b) => toNumber(b[key]) - toNumber(a[key]) || a.item.localeCompare(b.item));
        const top = rows.slice(0, 10);
        const chartWrap = document.querySelector(".dash-chart-products");
        chartWrap.style.height = `${Math.max(220, top.length * 34 + 60)}px`;

        makeChart("productProfitChart", "productProfitEmpty", top.length > 0, {
            type: "bar",
            plugins: [barValueLabels],
            data: {
                labels: top.map(row => row.item),
                datasets: [{
                    label: key === "sales" ? "Sales" : "Profit",
                    data: top.map(row => toNumber(row[key])),
                    backgroundColor: top.map(row => toNumber(row[key]) < 0 ? colors.moneyOut : colors.moneyIn),
                    borderRadius: 4,
                    borderSkipped: false,
                    maxBarThickness: 22,
                    categoryPercentage: 0.8
                }]
            },
            options: {
                indexAxis: "y",
                responsive: true,
                maintainAspectRatio: false,
                layout: { padding: { right: 64, left: 4 } },
                plugins: {
                    legend: { display: false },
                    barValueLabels: {
                        enabled: true,
                        labels: top.map(row => formatCompactMoney(row[key]))
                    },
                    tooltip: {
                        ...baseTooltip(),
                        displayColors: false,
                        callbacks: {
                            label: context => {
                                const row = top[context.dataIndex];
                                return [
                                    `Sales: ${formatMoney(row.sales)}`,
                                    `Cost: ${formatMoney(row.cost)}`,
                                    `Profit: ${formatMoney(row.profit)}`,
                                    `Sold: ${formatQuantity(row.qtySold)} ${row.unit || ""}`.trim()
                                ];
                            }
                        }
                    }
                },
                scales: {
                    x: { ...moneyAxis(), grid: { color: colors.grid, drawTicks: false } },
                    y: {
                        grid: { display: false },
                        border: { color: colors.axis },
                        ticks: {
                            color: colors.ink,
                            callback(value) {
                                const label = this.getLabelForValue(value);
                                return label.length > 22 ? `${label.slice(0, 21)}…` : label;
                            }
                        }
                    }
                }
            }
        }, "No products were sold in this period.");

        const body = document.getElementById("productRows");
        body.replaceChildren();
        if (rows.length === 0) {
            emptyRow(body, 6, "No products were sold in this period.");
            return;
        }
        rows.forEach(row => {
            const tr = document.createElement("tr");
            const nameCell = appendCell(tr, row.item, "dash-cell-name");
            nameCell.title = row.item;
            appendCell(tr, `${formatQuantity(row.qtySold)} ${row.unit || ""}`.trim(), "text-right text-nowrap");
            appendCell(tr, formatMoney(row.sales), "text-right text-nowrap");
            appendCell(tr, formatMoney(row.cost), "text-right text-nowrap text-muted");
            const profitCell = appendCell(tr, formatMoney(row.profit), "text-right text-nowrap dash-strong");
            profitCell.classList.add(toNumber(row.profit) < 0 ? "dash-negative" : "dash-positive");
            const margin = hasValue(row.marginPercent) ? `${Number(row.marginPercent).toFixed(1)}%` : "—";
            appendCell(tr, margin, "text-right text-nowrap");
            body.append(tr);
        });
    }

    // ---------- Stock health ----------

    const stockStatusText = {
        OK: { label: "In stock", icon: "bi bi-check-circle" },
        LOW: { label: "Running low", icon: "bi bi-exclamation-triangle" },
        OUT: { label: "Out of stock", icon: "bi bi-x-circle" }
    };

    function renderStock(data) {
        const panel = show("stockPanel", data.visibility.showStock);
        if (panel.hidden) return;

        const items = data.inventory || [];
        const counts = { OK: 0, LOW: 0, OUT: 0 };
        items.forEach(item => { counts[item.status] = (counts[item.status] || 0) + 1; });
        document.getElementById("stockCountOk").textContent = countFormat.format(counts.OK);
        document.getElementById("stockCountLow").textContent = countFormat.format(counts.LOW);
        document.getElementById("stockCountOut").textContent = countFormat.format(counts.OUT);
        document.getElementById("stockCountAll").textContent = countFormat.format(items.length);

        const bar = document.getElementById("stockHealthBar");
        bar.replaceChildren();
        const total = items.length;
        bar.hidden = total === 0;
        [["OK", "ok"], ["LOW", "low"], ["OUT", "out"]].forEach(([key, css]) => {
            if (!counts[key]) return;
            const share = counts[key] * 100 / total;
            const segment = element("span", `dash-stock-segment dash-stock-segment-${css}`);
            segment.style.flexGrow = String(counts[key]);
            segment.title = `${stockStatusText[key].label}: ${counts[key]} of ${total} items`;
            if (share >= 12) segment.textContent = `${stockStatusText[key].label} ${Math.round(share)}%`;
            bar.append(segment);
        });
        bar.setAttribute("aria-label",
            `${counts.OK} items in stock, ${counts.LOW} running low, ${counts.OUT} out of stock`);

        document.querySelectorAll("[data-stock-filter]").forEach(button => {
            const active = button.dataset.stockFilter === stockFilter;
            button.classList.toggle("active", active);
            button.setAttribute("aria-pressed", active ? "true" : "false");
        });

        const order = { OUT: 0, LOW: 1, OK: 2 };
        const rows = items
            .filter(item => stockFilter === "ALL" || item.status === stockFilter)
            .sort((a, b) => order[a.status] - order[b.status] || a.item.localeCompare(b.item));
        const maxRatio = Math.max(2, ...rows.map(item =>
            toNumber(item.reorderLevel) > 0 ? toNumber(item.closingQty) / toNumber(item.reorderLevel) : 0));

        const body = document.getElementById("inventoryRows");
        body.replaceChildren();
        if (rows.length === 0) {
            emptyRow(body, 5, total === 0 ? "No items found." : "No items in this group.");
            return;
        }

        rows.forEach(item => {
            const tr = document.createElement("tr");
            const name = appendCell(tr, "", "dash-cell-name");
            name.append(element("span", "dash-item-name", item.item));
            if (item.itemType && item.itemType.toUpperCase() !== "PRODUCT") {
                name.append(element("span", "dash-item-type", item.itemType.replace(/_/g, " ").toLowerCase()));
            }
            const qty = appendCell(tr, "", "text-nowrap");
            qty.append(element("strong", null, `${formatQuantity(item.closingQty)} ${item.unit || ""}`.trim()));
            if (item.packText && item.packText !== `${formatQuantity(item.closingQty)} ${item.unit}`) {
                qty.append(element("span", "dash-sub", item.packText));
            }

            const levelCell = appendCell(tr, "", "dash-col-level");
            const reorder = toNumber(item.reorderLevel);
            const level = element("div", "dash-level");
            const track = element("div", "dash-level-track");
            const fill = element("div", `dash-level-fill dash-level-${item.status.toLowerCase()}`);
            const quantity = Math.max(0, toNumber(item.closingQty));
            const width = reorder > 0
                ? Math.min(100, (quantity / reorder) / maxRatio * 100)
                : (quantity > 0 ? 100 : 0);
            fill.style.width = `${width}%`;
            track.append(fill);
            if (reorder > 0) {
                const marker = element("span", "dash-level-marker");
                marker.style.left = `${Math.min(100, 100 / maxRatio)}%`;
                marker.title = `Reorder at ${formatQuantity(reorder)} ${item.unit || ""}`;
                track.append(marker);
            }
            level.append(track);
            level.append(element("span", "dash-sub",
                reorder > 0 ? `Reorder at ${formatQuantity(reorder)}` : "No reorder level set"));
            levelCell.append(level);

            appendCell(tr, formatMoney(item.valuation), "text-right text-nowrap");
            const statusCell = appendCell(tr, "");
            const meta = stockStatusText[item.status] || stockStatusText.OK;
            const badge = element("span", `dash-status dash-status-${item.status.toLowerCase()}`);
            const icon = element("i", meta.icon);
            icon.setAttribute("aria-hidden", "true");
            badge.append(icon, document.createTextNode(meta.label));
            statusCell.append(badge);
            body.append(tr);
        });
    }

    // ---------- Over-time and category charts ----------

    function renderSalesPurchase(data) {
        const panel = show("salesPurchasePanel", data.visibility.showSalesPurchases);
        if (panel.hidden) {
            destroyChart("salesPurchaseChart");
            return;
        }

        document.getElementById("salesPurchaseInterval").textContent = formatInterval(data.interval);
        const rows = data.salesPurchase || [];
        const labels = rows.map(row => formatPeriod(row.periodStart, data.interval));
        const datasets = [];
        if (data.visibility.showSales) {
            datasets.push({
                label: "Sales",
                data: rows.map(row => row.sales),
                borderColor: colors.series[0],
                backgroundColor: "rgba(37,125,224,0.10)",
                fill: true,
                borderWidth: 2,
                tension: 0.3,
                pointRadius: rows.length > 20 ? 0 : 3,
                pointHoverRadius: 5
            });
        }
        if (data.visibility.showPurchases) {
            datasets.push({
                label: "Purchases",
                data: rows.map(row => row.purchases),
                borderColor: colors.series[1],
                backgroundColor: colors.series[1],
                fill: false,
                borderWidth: 2,
                tension: 0.3,
                pointRadius: rows.length > 20 ? 0 : 3,
                pointHoverRadius: 5
            });
        }
        const hasData = rows.some(row => toNumber(row.sales) !== 0 || toNumber(row.purchases) !== 0);
        makeChart("salesPurchaseChart", "salesPurchaseEmpty", hasData, {
            type: "line",
            data: { labels, datasets },
            options: lineOptions()
        }, "No bills in this period.");
    }

    function lineOptions() {
        return {
            responsive: true,
            maintainAspectRatio: false,
            interaction: { intersect: false, mode: "index" },
            plugins: {
                legend: {
                    position: "top",
                    align: "end",
                    labels: { usePointStyle: true, boxWidth: 8, color: colors.inkSoft, padding: 16 }
                },
                tooltip: {
                    ...baseTooltip(),
                    callbacks: {
                        label: context => `${context.dataset.label}: ${formatMoney(context.parsed.y)}`
                    }
                }
            },
            scales: {
                x: categoryAxis(),
                y: moneyAxis()
            }
        };
    }

    function renderCategorySales(data) {
        const panel = show("categorySalesPanel", data.visibility.showSales);
        if (panel.hidden) {
            destroyChart("categorySalesChart");
            return;
        }

        const all = data.categorySales || [];
        // Keep the chart readable: top 7 categories, the rest folded into "Other".
        const rows = all.slice(0, 7).map(row => ({ category: row.category, sales: toNumber(row.sales) }));
        if (all.length > 7) {
            rows.push({
                category: "Other",
                sales: all.slice(7).reduce((sum, row) => sum + toNumber(row.sales), 0)
            });
        }
        const total = rows.reduce((sum, row) => sum + row.sales, 0);
        makeChart("categorySalesChart", "categorySalesEmpty", rows.length > 0, {
            type: "bar",
            plugins: [barValueLabels],
            data: {
                labels: rows.map(row => row.category),
                datasets: [{
                    label: "Sales",
                    data: rows.map(row => row.sales),
                    backgroundColor: colors.moneyIn,
                    borderRadius: 4,
                    borderSkipped: false,
                    maxBarThickness: 22
                }]
            },
            options: {
                indexAxis: "y",
                responsive: true,
                maintainAspectRatio: false,
                layout: { padding: { right: 80 } },
                plugins: {
                    legend: { display: false },
                    barValueLabels: {
                        enabled: true,
                        labels: rows.map(row => total > 0
                            ? `${formatCompactMoney(row.sales)} · ${Math.round(row.sales * 100 / total)}%`
                            : formatCompactMoney(row.sales))
                    },
                    tooltip: {
                        ...baseTooltip(),
                        displayColors: false,
                        callbacks: { label: context => `Sales: ${formatMoney(context.parsed.x)}` }
                    }
                },
                scales: {
                    x: { ...moneyAxis(), grid: { color: colors.grid, drawTicks: false } },
                    y: { grid: { display: false }, border: { color: colors.axis }, ticks: { color: colors.ink } }
                }
            }
        }, "No category sales for this period.");
    }

    function renderProfitTrend(data) {
        const panel = show("profitTrendPanel", data.visibility.showProfit);
        if (panel.hidden) {
            destroyChart("profitTrendChart");
            return;
        }

        const rows = data.profitTrend || [];
        const labels = rows.map(row => formatPeriod(row.periodStart, data.interval));
        document.getElementById("profitTrendInterval").textContent = formatInterval(data.interval);
        const options = lineOptions();
        options.scales.y.beginAtZero = false;
        makeChart("profitTrendChart", "profitTrendEmpty", rows.length > 0, {
            type: "line",
            data: {
                labels,
                datasets: [
                    {
                        label: "Income",
                        data: rows.map(row => row.income),
                        borderColor: colors.series[0],
                        backgroundColor: colors.series[0],
                        borderWidth: 2,
                        tension: 0.3,
                        pointRadius: rows.length > 20 ? 0 : 3
                    },
                    {
                        label: "Expenses",
                        data: rows.map(row => row.expense),
                        borderColor: colors.series[1],
                        backgroundColor: colors.series[1],
                        borderWidth: 2,
                        tension: 0.3,
                        pointRadius: rows.length > 20 ? 0 : 3
                    },
                    {
                        label: "Net profit",
                        data: rows.map(row => row.net),
                        borderColor: colors.series[2],
                        backgroundColor: colors.series[2],
                        borderWidth: 2,
                        tension: 0.3,
                        pointRadius: rows.length > 20 ? 0 : 3
                    }
                ]
            },
            options
        }, "No profit and loss data for this period.");
    }

    function renderBanks(data) {
        const panel = show("bankPanel", data.visibility.showCashBank);
        if (panel.hidden) return;

        const rows = data.bankBalances || [];
        const list = document.getElementById("bankBalanceRows");
        list.replaceChildren();
        if (rows.length === 0) {
            list.append(element("li", "dash-bank-empty", "No bank account added yet."));
            return;
        }
        const max = Math.max(...rows.map(bank => Math.abs(toNumber(bank.balance))), 1);
        rows.forEach(bank => {
            const item = element("li", "dash-bank-item");
            const head = element("div", "dash-bank-head");
            const name = element("div", "dash-bank-name");
            name.append(element("strong", null, bank.bankName));
            name.append(element("span", "dash-sub", bank.accountNo ? `A/c ${bank.accountNo}` : "Account number not set"));
            const overdrawn = String(bank.drCr).toUpperCase() === "CR" && toNumber(bank.balance) !== 0;
            const amount = element("span", `dash-bank-amount${overdrawn ? " dash-negative" : ""}`,
                `${formatMoney(bank.balance)} ${bank.drCr}`);
            head.append(name, amount);
            const track = element("div", "dash-bank-track");
            const fill = element("div", `dash-bank-fill${overdrawn ? " is-negative" : ""}`);
            fill.style.width = `${Math.max(2, Math.abs(toNumber(bank.balance)) / max * 100)}%`;
            track.append(fill);
            item.append(head, track);
            list.append(item);
        });
    }

    // ---------- Recent vouchers ----------

    function voucherListUrl(voucher) {
        const type = String(voucher.voucherType || "").toUpperCase();
        if (["SALE", "PURCHASE", "SALE_RETURN", "PURCHASE_RETURN"].includes(type)) {
            const url = new URL(root.dataset.billUrl, window.location.origin);
            url.searchParams.set("billType", type);
            url.searchParams.set("search", voucher.voucherNo);
            return `${url.pathname}${url.search}`;
        }

        if (["RECEIPT", "PAYMENT", "JOURNAL", "CONTRA"].includes(type)) {
            const url = new URL(root.dataset.voucherUrl, window.location.origin);
            url.searchParams.set("voucherType", type);
            url.searchParams.set("search", voucher.voucherNo);
            return `${url.pathname}${url.search}`;
        }

        return makeReportUrl("day-book", voucher.voucherDate, voucher.voucherDate);
    }

    const voucherTypeNames = {
        SALE: "Sale",
        PURCHASE: "Purchase",
        SALE_RETURN: "Sale return",
        PURCHASE_RETURN: "Purchase return",
        RECEIPT: "Money received",
        PAYMENT: "Money paid",
        CONTRA: "Cash / bank transfer",
        JOURNAL: "Adjustment",
        LOAN_EMI: "Loan EMI",
        VEHICLE_TRIP: "Car trip"
    };

    function destroyRecentTable() {
        if (window.jQuery
            && window.jQuery.fn
            && window.jQuery.fn.dataTable
            && window.jQuery.fn.dataTable.isDataTable(recentTable)) {
            window.jQuery(recentTable).DataTable().destroy();
        }
    }

    function renderRecentVouchers(data) {
        const rows = data.recentVouchers || [];
        destroyRecentTable();
        recentRows.replaceChildren();

        rows.forEach(voucher => {
            const row = document.createElement("tr");
            const linkCell = document.createElement("td");
            const link = element("a", "dashboard-voucher-link", voucher.voucherNo);
            link.href = voucherListUrl(voucher);
            link.setAttribute("aria-label", `Find voucher ${voucher.voucherNo}`);
            linkCell.append(link);
            row.append(linkCell);

            const dateCell = appendCell(row, formatDate(voucher.voucherDate), "text-nowrap");
            dateCell.dataset.order = voucher.voucherDate;
            const type = String(voucher.voucherType || "").toUpperCase();
            const typeCell = appendCell(row, "");
            typeCell.append(element("span", `dash-type dash-type-${type.toLowerCase()}`,
                voucherTypeNames[type] || voucher.voucherType));
            appendCell(row, voucher.party);
            appendCell(row, formatMoney(voucher.amount), "text-right text-nowrap dash-strong");

            const statusCell = document.createElement("td");
            const posted = voucher.status === "POSTED";
            const statusBadge = element("span", `dash-status ${posted ? "dash-status-ok" : "dash-status-neutral"}`);
            const icon = element("i", posted ? "bi bi-check-lg" : "bi bi-clock");
            icon.setAttribute("aria-hidden", "true");
            statusBadge.append(icon, document.createTextNode(posted ? "Saved" : voucher.status));
            statusCell.append(statusBadge);
            row.append(statusCell);
            recentRows.append(row);
        });

        if (rows.length === 0) {
            emptyRow(recentRows, 6, "No entries yet.");
        }

        if (rows.length > 0
            && window.jQuery
            && window.jQuery.fn
            && window.jQuery.fn.DataTable) {
            window.jQuery(recentTable).DataTable({
                pageLength: 10,
                lengthChange: false,
                searching: false,
                paging: false,
                info: false,
                ordering: true,
                order: [[1, "desc"]],
                autoWidth: false,
                language: { emptyTable: "No entries yet." }
            });
        }
    }

    // ---------- Load ----------

    function renderDashboard(data) {
        if (!data || !data.cards || !data.counts || !data.visibility) {
            throw new Error("The dashboard response is incomplete. Refresh and try again.");
        }

        lastData = data;
        renderVerdict(data);
        renderTiles(data);
        renderCounts(data);
        renderProfitBridge(data);
        renderProducts(data);
        renderStock(data);
        renderSalesPurchase(data);
        renderCategorySales(data);
        renderProfitTrend(data);
        renderBanks(data);
        renderRecentVouchers(data);
        layoutGrids();
        updateJumpNav();

        rangeLabel.textContent = data.from === data.to
            ? formatDate(data.from)
            : `${formatDate(data.from)} – ${formatDate(data.to)}`;
        rangeSelect.value = data.range;
        fromInput.value = data.from;
        toInput.value = data.to;
        markRangeButton(data);

        if (typeof window.Chart !== "function") {
            setError("Chart.js did not load. Reload the page to retry the dashboard charts.");
        }
    }

    // A two-column row with one section switched off (locked menu or no permission) uses the full width.
    function layoutGrids() {
        document.querySelectorAll(".dash-grid").forEach(grid => {
            const visible = [...grid.children].filter(child => !child.hidden).length;
            grid.hidden = visible === 0;
            grid.classList.toggle("dash-grid-single", visible === 1);
        });
    }

    function markRangeButton(data) {
        const tillDate = data.range === "CUSTOM"
            && data.from === root.dataset.financialYearStart
            && data.to === root.dataset.asOn;
        document.querySelectorAll(".dash-range-btn").forEach(button => {
            const active = button.dataset.range === "TILL_DATE" ? tillDate : button.dataset.range === data.range;
            button.classList.toggle("active", active);
            button.setAttribute("aria-pressed", active ? "true" : "false");
        });
    }

    async function loadDashboard(range, from, to) {
        const requestId = ++latestRequest;
        const requestUrl = new URL(root.dataset.dataUrl, window.location.origin);
        requestUrl.searchParams.set("range", range);
        if (range === "CUSTOM") {
            requestUrl.searchParams.set("from", from);
            requestUrl.searchParams.set("to", to);
        }
        if (branchSelect && branchSelect.value) {
            requestUrl.searchParams.set("bCode", branchSelect.value);
        }

        root.classList.add("is-loading");
        setFilterLoading(true);
        status.textContent = "Loading dashboard data.";
        try {
            const response = await fetch(requestUrl, {
                method: "GET",
                credentials: "same-origin",
                cache: "no-store",
                headers: { Accept: "application/json" }
            });
            const responseText = await response.text();
            if (requestId !== latestRequest) return;
            let payload = null;
            try {
                payload = responseText ? JSON.parse(responseText) : null;
            } catch {
                payload = null;
            }

            if (!response.ok) {
                throw new Error(payload && payload.message
                    ? payload.message
                    : `Dashboard request failed (${response.status}).`);
            }
            if (response.redirected || !payload) {
                throw new Error("The dashboard response was not valid JSON. Your session may have expired.");
            }

            clearError();
            renderDashboard(payload);
            savePreference("erp.dash.range", payload.range);
            if (payload.range === "CUSTOM") {
                savePreference("erp.dash.from", payload.from);
                savePreference("erp.dash.to", payload.to);
            }
            status.textContent = `Dashboard updated for ${rangeLabel.textContent}.`;
        } catch (error) {
            if (requestId === latestRequest) {
                setError(error instanceof Error ? error.message : "The dashboard could not be loaded.");
            }
        } finally {
            if (requestId === latestRequest) {
                root.classList.remove("is-loading");
                setFilterLoading(false);
            }
        }
    }

    rangeSelect.addEventListener("change", () => {
        const range = rangeSelect.value;
        clearError();
        if (range !== "CUSTOM") {
            savePreference("erp.dash.range", range);
            loadDashboard(range);
        } else {
            fromInput.focus();
        }
    });

    branchSelect?.addEventListener("change", () => {
        clearError();
        loadDashboard(
            rangeSelect.value,
            rangeSelect.value === "CUSTOM" ? fromInput.value : undefined,
            rangeSelect.value === "CUSTOM" ? toInput.value : undefined);
    });

    filterForm.addEventListener("submit", event => {
        event.preventDefault();
        const from = fromInput.value;
        const to = toInput.value;
        if (!from || !to) {
            setError("Choose both a start date and an end date.");
            return;
        }
        if (from > to) {
            setError("The start date cannot be after the end date.");
            return;
        }

        clearError();
        savePreference("erp.dash.range", "CUSTOM");
        savePreference("erp.dash.from", from);
        savePreference("erp.dash.to", to);
        loadDashboard("CUSTOM", from, to);
    });

    document.querySelectorAll(".dash-range-btn").forEach(button => {
        button.addEventListener("click", () => {
            clearError();
            if (button.dataset.range === "TILL_DATE") {
                rangeSelect.value = "CUSTOM";
                loadDashboard("CUSTOM", root.dataset.financialYearStart, root.dataset.asOn);
                return;
            }
            rangeSelect.value = button.dataset.range;
            loadDashboard(button.dataset.range);
        });
    });

    document.querySelectorAll("[data-product-sort]").forEach(button => {
        button.addEventListener("click", () => {
            productSort = button.dataset.productSort;
            document.querySelectorAll("[data-product-sort]").forEach(other =>
                other.classList.toggle("active", other === button));
            if (lastData) renderProducts(lastData);
        });
    });

    document.querySelectorAll("[data-stock-filter]").forEach(button => {
        button.addEventListener("click", () => {
            stockFilter = stockFilter === button.dataset.stockFilter ? "ALL" : button.dataset.stockFilter;
            if (lastData) renderStock(lastData);
        });
    });


    // ---------- Section links, open / fold panels ----------

    const jumpNav = document.getElementById("dashJump");
    const jumpLinks = jumpNav ? [...jumpNav.querySelectorAll(".dash-jump-link")] : [];
    const scrollRoot = document.querySelector(".erp-content");
    const reduceMotion = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    let firstJumpDone = false;
    let spyFrame = 0;
    let spyLockUntil = 0;

    function isShown(el) {
        return !!el && el.getClientRects().length > 0;
    }

    function setCollapsed(panel, collapsed) {
        panel.classList.toggle("dash-collapsed", collapsed);
        const button = panel.querySelector(".dash-fold-btn");
        if (button) {
            button.setAttribute("aria-expanded", collapsed ? "false" : "true");
            button.title = collapsed ? "Open this section" : "Fold this section";
            button.querySelector(".visually-hidden").textContent = collapsed ? "Open section" : "Fold section";
        }
    }

    // Every panel gets a fold button in its header; a section link always opens its panel again.
    document.querySelectorAll(".dashboard-page .dashboard-panel[id] > .dashboard-panel-header").forEach(header => {
        const panel = header.parentElement;
        const button = element("button", "dash-fold-btn");
        button.type = "button";
        button.setAttribute("aria-controls", panel.id);
        button.innerHTML = '<i class="bi bi-chevron-up" aria-hidden="true"></i><span class="visually-hidden"></span>';
        button.addEventListener("click", () => setCollapsed(panel, !panel.classList.contains("dash-collapsed")));
        header.appendChild(button);
        setCollapsed(panel, false);
    });

    function setActiveLink(id) {
        jumpLinks.forEach(link => {
            const active = link.dataset.target === id;
            link.classList.toggle("active", active);
            if (active) {
                link.setAttribute("aria-current", "location");
                const list = link.closest(".dash-jump-list");
                if (list && list.scrollWidth > list.clientWidth) {
                    const left = link.offsetLeft - (list.clientWidth - link.offsetWidth) / 2;
                    list.scrollTo({ left: Math.max(0, left), behavior: reduceMotion ? "auto" : "smooth" });
                }
            } else {
                link.removeAttribute("aria-current");
            }
        });
    }

    function setJumpOffset() {
        if (!jumpNav) return;
        // When stuck, the bar sits below the scroll area's top padding; sections must land below the bar.
        const stuckTop = scrollRoot ? parseFloat(getComputedStyle(scrollRoot).paddingTop) || 0 : 0;
        const offset = Math.ceil(stuckTop + jumpNav.getBoundingClientRect().height) + 14;
        root.style.setProperty("--dash-jump-offset", offset + "px");
    }

    function jumpTo(id, smooth) {
        const target = document.getElementById(id);
        if (!isShown(target)) return;
        if (target.classList.contains("dash-collapsed")) setCollapsed(target, false);
        setActiveLink(id);
        spyLockUntil = Date.now() + 900;
        target.scrollIntoView({ behavior: smooth && !reduceMotion ? "smooth" : "auto", block: "start" });
        target.classList.remove("dash-flash");
        void target.offsetWidth;
        target.classList.add("dash-flash");
        if (!target.hasAttribute("tabindex")) target.setAttribute("tabindex", "-1");
        target.focus({ preventScroll: true });
        if (history.replaceState) history.replaceState(null, "", "#" + id);
    }

    // Links for sections the user cannot see (locked menu, no permission) are hidden.
    function updateJumpNav() {
        if (!jumpNav) return;
        let shown = 0;
        jumpLinks.forEach(link => {
            const visible = isShown(document.getElementById(link.dataset.target));
            link.parentElement.hidden = !visible;
            if (visible) shown++;
        });
        jumpNav.hidden = shown < 2;
        setJumpOffset();
        spyActiveSection();
        if (!firstJumpDone) {
            firstJumpDone = true;
            const hashId = decodeURIComponent((location.hash || "").slice(1));
            if (hashId && jumpLinks.some(link => link.dataset.target === hashId)) {
                requestAnimationFrame(() => jumpTo(hashId, false));
            }
        }
    }

    // Marks the link of the section at the top of the screen while scrolling.
    function spyActiveSection() {
        spyFrame = 0;
        if (!jumpNav || jumpNav.hidden || Date.now() < spyLockUntil) return;
        const line = jumpNav.getBoundingClientRect().bottom + 24;
        let current = null;
        jumpLinks.forEach(link => {
            if (link.parentElement.hidden) return;
            const target = document.getElementById(link.dataset.target);
            if (target && target.getBoundingClientRect().top <= line) current = link.dataset.target;
        });
        const scroller = scrollRoot || document.scrollingElement;
        if (scroller && scroller.scrollTop + scroller.clientHeight >= scroller.scrollHeight - 4) {
            const last = jumpLinks.filter(link => !link.parentElement.hidden).pop();
            if (last) current = last.dataset.target;
        }
        if (!current) {
            const first = jumpLinks.find(link => !link.parentElement.hidden);
            current = first ? first.dataset.target : null;
        }
        setActiveLink(current);
    }

    function queueSpy() {
        if (!spyFrame) spyFrame = requestAnimationFrame(spyActiveSection);
    }

    jumpLinks.forEach(link => {
        link.addEventListener("click", event => {
            event.preventDefault();
            jumpTo(link.dataset.target, true);
        });
    });
    (scrollRoot || window).addEventListener("scroll", queueSpy, { passive: true });
    window.addEventListener("resize", () => { setJumpOffset(); queueSpy(); });
    document.addEventListener("animationend", event => {
        if (event.animationName === "dashFlash") event.target.classList.remove("dash-flash");
    });

    // First visit (nothing saved): use the server's default (setting Dashboard:DefaultRange).
    // TILL_DATE = financial year start to today, the same as the "Year till today" button.
    let initialRange = readPreference("erp.dash.range");
    let initialFrom = null;
    let initialTo = null;
    if (!supportedRanges.has(initialRange)) {
        const serverDefault = root.dataset.defaultRange;
        if (serverDefault === "TILL_DATE") {
            initialRange = "CUSTOM";
            initialFrom = root.dataset.financialYearStart;
            initialTo = root.dataset.asOn;
        } else {
            initialRange = supportedRanges.has(serverDefault) ? serverDefault : "THIS_MONTH";
        }
    } else if (initialRange === "CUSTOM") {
        initialFrom = readPreference("erp.dash.from");
        initialTo = readPreference("erp.dash.to");
        if (!initialFrom || !initialTo || initialFrom > initialTo) {
            initialRange = "THIS_MONTH";
        }
    }
    rangeSelect.value = initialRange;
    if (initialRange === "CUSTOM") {
        fromInput.value = initialFrom;
        toInput.value = initialTo;
    }
    loadDashboard(initialRange, initialFrom, initialTo);

})();
