(function ($) {
    "use strict";

    $(function () {
        function resetForm(form, idField, title, addTitle, cancelButton) {
            form.reset();
            document.getElementById(idField).value = "";
            document.getElementById(title).textContent = addTitle;
            cancelButton.classList.add("d-none");
        }

        const categoryForm = document.getElementById("itemCategoryForm");
        const categoryCancel = document.getElementById("itemCategoryCancelEdit");
        if (categoryForm && categoryCancel) {
            document.querySelectorAll("[data-item-category-edit]").forEach(function (button) {
                button.addEventListener("click", function () {
                    document.getElementById("itemCategoryId").value = button.dataset.id;
                    document.getElementById("itemCategoryName").value = button.dataset.name;
                    document.getElementById("itemCategoryActive").checked = button.dataset.active === "true";
                    document.getElementById("itemCategoryFormTitle").textContent = "Edit category";
                    categoryCancel.classList.remove("d-none");
                    categoryForm.scrollIntoView({ behavior: "smooth", block: "start" });
                });
            });
            categoryCancel.addEventListener("click", function () {
                resetForm(categoryForm, "itemCategoryId", "itemCategoryFormTitle", "Add category", categoryCancel);
            });
        }

        const subcategoryForm = document.getElementById("itemSubcategoryForm");
        const subcategoryCancel = document.getElementById("itemSubcategoryCancelEdit");
        if (subcategoryForm && subcategoryCancel) {
            document.querySelectorAll("[data-item-subcategory-edit]").forEach(function (button) {
                button.addEventListener("click", function () {
                    document.getElementById("itemSubcategoryId").value = button.dataset.id;
                    document.getElementById("itemSubcategoryCategory").value = button.dataset.categoryId;
                    document.getElementById("itemSubcategoryName").value = button.dataset.name;
                    document.getElementById("itemSubcategoryActive").checked = button.dataset.active === "true";
                    document.getElementById("itemSubcategoryFormTitle").textContent = "Edit subcategory";
                    subcategoryCancel.classList.remove("d-none");
                    subcategoryForm.scrollIntoView({ behavior: "smooth", block: "start" });
                });
            });
            subcategoryCancel.addEventListener("click", function () {
                resetForm(subcategoryForm, "itemSubcategoryId", "itemSubcategoryFormTitle", "Add subcategory", subcategoryCancel);
            });
        }

        const mappingForm = document.getElementById("itemMappingForm");
        const mappingCancel = document.getElementById("itemMappingCancelEdit");
        if (mappingForm && mappingCancel) {
            document.querySelectorAll("[data-item-mapping-edit]").forEach(function (button) {
                button.addEventListener("click", function () {
                    document.getElementById("itemMappingId").value = button.dataset.id;
                    document.getElementById("itemMappingProduct").value = button.dataset.productId;
                    document.getElementById("itemMappingRaw").value = button.dataset.rawId;
                    document.getElementById("itemMappingQuantity").value = button.dataset.quantity;
                    document.getElementById("itemMappingFormTitle").textContent = "Edit mapping";
                    mappingCancel.classList.remove("d-none");
                    mappingForm.scrollIntoView({ behavior: "smooth", block: "start" });
                });
            });
            mappingCancel.addEventListener("click", function () {
                resetForm(mappingForm, "itemMappingId", "itemMappingFormTitle", "Add mapping", mappingCancel);
            });
        }

        const itemCategory = document.getElementById("itemCategoryId");
        const itemSubcategory = document.getElementById("itemSubcategoryId");
        if (itemCategory && itemSubcategory) {
            const filterSubcategories = function () {
                const categoryId = itemCategory.value;
                Array.from(itemSubcategory.options).forEach(function (option) {
                    if (!option.value) {
                        option.hidden = false;
                        return;
                    }

                    const visible = categoryId !== "" && option.dataset.categoryId === categoryId;
                    option.hidden = !visible;
                    option.disabled = !visible;
                });
                const selected = itemSubcategory.selectedOptions[0];
                if (selected && selected.value && selected.disabled) {
                    itemSubcategory.value = "";
                }
                itemSubcategory.disabled = categoryId === "";
            };
            itemCategory.addEventListener("change", filterSubcategories);
            filterSubcategories();
        }
    });
})(window.jQuery);
