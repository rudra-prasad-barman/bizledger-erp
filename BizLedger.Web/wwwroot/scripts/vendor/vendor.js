document.addEventListener("change", function (event) {
    if (event.target.matches("[data-vendor-photo]")) {
        const preview = document.querySelector("[data-vendor-photo-preview]");
        const file = event.target.files && event.target.files[0];
        if (!preview || !file) return;
        preview.src = URL.createObjectURL(file);
        preview.classList.remove("d-none");
    }
});

document.addEventListener("click", function (event) {
    const confirmButton = event.target.closest("[data-confirm]");
    if (confirmButton && !window.confirm(confirmButton.dataset.confirm)) {
        event.preventDefault();
    }
});
