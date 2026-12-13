document.addEventListener("change", function (event) {
    if (event.target.id === "icardDistributor" && event.target.value) {
        window.location.href = "/Distributor/Party/ICard?id=" + encodeURIComponent(event.target.value);
    }

    if (event.target.matches("[data-distributor-photo]")) {
        const preview = document.querySelector("[data-distributor-photo-preview]");
        const file = event.target.files && event.target.files[0];
        if (!preview || !file) return;
        preview.src = URL.createObjectURL(file);
        preview.classList.remove("d-none");
    }
});

document.addEventListener("click", function (event) {
    if (event.target.closest("[data-distributor-print]")) window.print();
    const confirmButton = event.target.closest("[data-confirm]");
    if (confirmButton && !window.confirm(confirmButton.dataset.confirm)) {
        event.preventDefault();
    }
});
