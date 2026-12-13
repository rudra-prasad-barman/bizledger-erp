$(function () {
    $("#investmentBank").on("change", function () {
        if ($(this).val()) $("#investmentMode").val("");
    });
    $("#investmentMode").on("change", function () {
        if ($(this).val()) $("#investmentBank").val("");
    });
});
