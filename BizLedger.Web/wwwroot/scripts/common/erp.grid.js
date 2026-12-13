(function () {
    "use strict";

    window.erp = window.erp || {};

    function readColumns(table, options) {
        if (options.columns) {
            return options.columns;
        }

        if (table.dataset.columns) {
            try {
                return JSON.parse(table.dataset.columns);
            } catch (error) {
                throw new Error("The grid data-columns value is not valid JSON.");
            }
        }

        const headers = Array.from(table.querySelectorAll("thead th[data-name]"));
        if (headers.length) {
            return headers.map(function (header) {
                return {
                    data: header.dataset.name,
                    name: header.dataset.name,
                    orderable: header.dataset.orderable !== "false",
                    searchable: header.dataset.searchable !== "false"
                };
            });
        }

        throw new Error("Define grid columns with data-columns or data-name headers.");
    }

    function init(table, options) {
        if (!table || table.tagName !== "TABLE") {
            throw new TypeError("erp.grid.init requires a table element.");
        }
        if (!window.jQuery || !window.jQuery.fn || !window.jQuery.fn.DataTable) {
            throw new Error("jQuery DataTables must be loaded before initializing this grid.");
        }

        const settings = options || {};
        const url = settings.url || table.dataset.url;
        if (!url) {
            throw new Error("Set data-url or pass a URL when initializing the grid.");
        }

        const $table = window.jQuery(table);
        if (window.jQuery.fn.DataTable.isDataTable(table)) {
            return $table.DataTable();
        }

        return $table.DataTable(Object.assign({
            processing: true,
            serverSide: true,
            searching: true,
            paging: true,
            pageLength: 25,
            lengthMenu: [10, 25, 50, 100],
            columns: readColumns(table, settings),
            ajax: {
                url: url,
                type: "GET",
                dataSrc: function (response) {
                    return response.data || response.Data || [];
                },
                error: function (xhr) {
                    const response = xhr.responseJSON || {};
                    const message = response.message || response.Message || "Unable to load grid data.";
                    if (window.erp.form) {
                        window.erp.form.showToast(message, false);
                    } else {
                        console.error(message, xhr);
                    }
                }
            }
        }, settings.dataTable || {}));
    }

    window.erp.grid = { init: init };
})();
