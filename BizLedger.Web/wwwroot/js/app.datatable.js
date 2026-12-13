(function () {
    "use strict";

    window.erpDataTable = function (selector, options) {
        const settings = $.extend(true, {
            processing: true,
            serverSide: true,
            paging: true,
            searching: true,
            lengthMenu: [[10, 25, 50, 100], [10, 25, 50, 100]]
        }, options || {});

        return $(selector).DataTable(settings);
    };
})();
