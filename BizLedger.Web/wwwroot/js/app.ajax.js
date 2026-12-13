(function () {
    "use strict";

    window.erpAjax = {
        postForm: function ($form) {
            const form = $form[0];
            const hasFiles = form.querySelector('input[type="file"]') !== null;
            return $.ajax({
                url: $form.attr("action"),
                method: "POST",
                data: hasFiles ? new FormData(form) : $form.serialize(),
                context: form,
                processData: !hasFiles,
                contentType: hasFiles ? false : "application/x-www-form-urlencoded; charset=UTF-8"
            });
        },
        showMessage: function (response) {
            $(".erp-toast").remove();
            const toast = $("<div/>")
                .addClass("erp-toast")
                .toggleClass("error", !response.success)
                .attr({ role: "alert", "aria-live": "assertive" })
                .text(response.message || (response.success ? "Success" : "Request failed"));
            $("body").append(toast);
            window.setTimeout(function () { toast.fadeOut(200, function () { toast.remove(); }); }, 3500);
        }
    };

    $(document).on("submit", "form[data-erp-ajax], #loginForm", function (event) {
        event.preventDefault();
        const $form = $(this);
        erpAjax.postForm($form).done(function (response) {
            if (response && response.success === false) {
                window.erpFormValidation?.showServerErrors($form[0], response);
            }
            erpAjax.showMessage(response);
            if (response.success && response.data && response.data.redirectUrl) {
                window.setTimeout(function () { window.location.href = response.data.redirectUrl; }, 200);
            } else if (response.success && $form[0].hasAttribute("data-refresh-on-success")) {
                window.setTimeout(function () { window.location.reload(); }, 900);
            }
        }).fail(function (xhr) {
            window.erpFormValidation?.showServerErrors($form[0], xhr.responseJSON);
            erpAjax.showMessage({
                success: false,
                message: xhr.responseJSON?.message || "Request failed."
            });
        });
    });
})();
