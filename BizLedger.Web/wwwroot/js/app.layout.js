(function () {
    "use strict";

    const body = document.body;
    const sidebar = document.querySelector(".erp-sidebar");
    const toggle = document.querySelector("[data-sidebar-toggle]");
    const backdrop = document.querySelector("[data-sidebar-close]");
    const storageKey = "erp.sidebar.collapsed";
    const menuStateKey = sidebar?.dataset.menuStateKey || `${storageKey}.openMenu`;
    const mobileQuery = window.matchMedia("(max-width: 899.98px)");
    const menuLists = Array.from(document.querySelectorAll(".erp-nav-sub.collapse"));
    const quickToggle = document.getElementById("erpQuickToggle");
    const quickPanel = document.getElementById("erpQuickPanel");
    const menuSearch = document.getElementById("erpMenuSearch");
    fetch("/data/glossary.json", { credentials: "same-origin" })
        .then(response => response.ok ? response.json() : {})
        .then(glossary => {
            window.erpGlossary = glossary;
            window.erpTerm = function(term) {
                const meaning = glossary[term];
                return meaning
                    ? `${term} <span class="term-hint">(${meaning})</span>`
                    : term;
            };
        })
        .catch(() => {
            window.erpGlossary = {};
            window.erpTerm = function(term) { return term; };
        });

    function collapseMenu(menu, action) {
        const $menu = $(menu);
        if (!$menu.data("bs.collapse")) {
            $menu.collapse({ toggle: false });
        }
        $menu.collapse(action);
    }

    function readStorage(key, fallback) {
        try {
            return window.localStorage.getItem(key) ?? fallback;
        } catch (error) {
            console.warn("Unable to read a saved navigation preference.", error);
            return fallback;
        }
    }

    function writeStorage(key, value) {
        try {
            window.localStorage.setItem(key, value);
        } catch (error) {
            console.warn("Unable to save a navigation preference.", error);
        }
    }

    function setCollapsed(collapsed) {
        if (!mobileQuery.matches) {
            closeAllMenus();
        }
        body.classList.toggle("erp-sidebar-collapsed", collapsed);
        writeStorage(storageKey, collapsed ? "true" : "false");
        refreshFlyouts();
        if (toggle) {
            toggle.setAttribute("aria-expanded", mobileQuery.matches
                ? (body.classList.contains("erp-mobile-sidebar-open") ? "true" : "false")
                : (collapsed ? "false" : "true"));
        }
    }

    function closeMobileSidebar() {
        body.classList.remove("erp-mobile-sidebar-open");
        if (toggle && mobileQuery.matches) {
            toggle.setAttribute("aria-expanded", "false");
        }
    }

    function positionFlyout(menu) {
        if (!body.classList.contains("erp-sidebar-collapsed") || mobileQuery.matches) {
            return;
        }

        const toggleButton = document.querySelector(`[aria-controls="${menu.id}"]`);
        if (!toggleButton) {
            return;
        }

        const availableHeight = Math.max(0, window.innerHeight - 16);
        const height = Math.min(menu.scrollHeight, availableHeight);
        const top = Math.max(8, Math.min(
            toggleButton.getBoundingClientRect().top,
            window.innerHeight - height - 8));
        menu.classList.add("erp-nav-flyout");
        menu.style.top = `${top}px`;
        menu.style.maxHeight = `${availableHeight}px`;
    }

    function clearFlyout(menu) {
        menu.classList.remove("erp-nav-flyout");
        menu.style.removeProperty("top");
        menu.style.removeProperty("max-height");
    }

    function refreshFlyouts() {
        menuLists.forEach(menu => {
            if (menu.classList.contains("show")
                && body.classList.contains("erp-sidebar-collapsed")
                && !mobileQuery.matches) {
                positionFlyout(menu);
            } else {
                clearFlyout(menu);
            }
        });
    }

    function closeOtherMenus(menu) {
        menuLists.forEach(otherMenu => {
            if (otherMenu !== menu && otherMenu.classList.contains("show")) {
                collapseMenu(otherMenu, "hide");
            }
        });
    }

    function closeAllMenus() {
        menuLists.forEach(menu => {
            if (menu.classList.contains("show")) {
                collapseMenu(menu, "hide");
            }
            clearFlyout(menu);
        });
    }

    setCollapsed(readStorage(storageKey, "false") === "true");

    if (toggle) {
        toggle.addEventListener("click", function () {
            if (mobileQuery.matches) {
                const isOpen = body.classList.toggle("erp-mobile-sidebar-open");
                toggle.setAttribute("aria-expanded", isOpen ? "true" : "false");
            } else {
                setCollapsed(!body.classList.contains("erp-sidebar-collapsed"));
            }
        });
    }

    if (backdrop) {
        backdrop.addEventListener("click", closeMobileSidebar);
    }

    if (menuLists.length && (!window.jQuery || !$.fn.collapse)) {
        throw new Error("Bootstrap Collapse is required to render the sidebar menu.");
    }

    menuLists.forEach(menu => {
        menu.addEventListener("show.bs.collapse", function () {
            writeStorage(menuStateKey, menu.dataset.menuId || "");
            closeOtherMenus(menu);
        });
        menu.addEventListener("shown.bs.collapse", function () {
            positionFlyout(menu);
        });
        menu.addEventListener("hidden.bs.collapse", function () {
            if (readStorage(menuStateKey, null) === (menu.dataset.menuId || "")) {
                writeStorage(menuStateKey, "");
            }
            clearFlyout(menu);
        });
    });

    document.querySelectorAll(".erp-nav-group").forEach(group => {
        const submenu = group.querySelector(".erp-nav-sub");
        if (!submenu) return;
        submenu.addEventListener("mouseenter", () => group.classList.add("erp-nav-sub-hover"));
        submenu.addEventListener("mouseleave", () => group.classList.remove("erp-nav-sub-hover"));
    });

    const savedMenuId = readStorage(menuStateKey, null);
    const activeMenu = document.querySelector(".erp-nav-sub-link.active")?.closest(".erp-nav-sub");
    const menuToRestore = savedMenuId === null
        ? activeMenu
        : savedMenuId === ""
            ? null
            : menuLists.find(menu => menu.dataset.menuId === savedMenuId) || null;
    if (menuToRestore) {
        collapseMenu(menuToRestore, "show");
    } else if (savedMenuId && savedMenuId !== "") {
        writeStorage(menuStateKey, "");
    }

    window.addEventListener("resize", refreshFlyouts);
    sidebar?.addEventListener("scroll", refreshFlyouts, { passive: true });

    quickToggle?.addEventListener("click", function (event) {
        event.preventDefault();
        const isOpen = quickPanel.hidden;
        quickPanel.hidden = !isOpen;
        quickToggle.setAttribute("aria-expanded", isOpen ? "true" : "false");
    });

    document.addEventListener("click", function (event) {
        if (quickPanel && quickToggle && !quickPanel.contains(event.target) && !quickToggle.contains(event.target)) {
            quickPanel.hidden = true;
            quickToggle.setAttribute("aria-expanded", "false");
        }
    });

    menuSearch?.addEventListener("input", function () {
        const query = menuSearch.value.trim().toLocaleLowerCase();
        document.querySelectorAll(".erp-nav-group").forEach(function (group) {
            const links = Array.from(group.querySelectorAll(".erp-nav-sub-link"));
            const directLink = group.querySelector(".erp-nav-direct");
            const matchesGroup = group.querySelector(".erp-nav-label")?.textContent
                .toLocaleLowerCase().includes(query) || false;
            const matchingLinks = links.filter(link => link.textContent.toLocaleLowerCase().includes(query));
            group.hidden = Boolean(query) && !matchesGroup && matchingLinks.length === 0;
            links.forEach(link => {
                link.closest("li").hidden = Boolean(query) && !matchesGroup
                    && !link.textContent.toLocaleLowerCase().includes(query);
            });
            if (directLink) {
                group.hidden = Boolean(query) && !directLink.textContent.toLocaleLowerCase().includes(query);
            }
            if (query && !group.hidden && links.length) {
                const menu = group.querySelector(".erp-nav-sub");
                if (menu && !menu.classList.contains("show")) {
                    collapseMenu(menu, "show");
                }
            }
        });
    });

    body.addEventListener("click", function (event) {
        if (mobileQuery.matches && event.target instanceof Element && event.target.closest(".erp-sidebar a")) {
            closeMobileSidebar();
        }
    });

    document.addEventListener("keydown", function (event) {
        if (event.key === "Escape") {
            closeMobileSidebar();
        }
    });

    document.addEventListener("keydown", function (event) {
        if (event.ctrlKey && event.key.toLowerCase() === "a") {
            const form = document.querySelector("main form");
            if (form) {
                event.preventDefault();
                if (typeof form.requestSubmit === "function") {
                    form.requestSubmit();
                } else {
                    form.submit();
                }
            }
        }
        if (event.key === "F2") {
            const dateField = document.querySelector('input[type="date"]');
            if (dateField) {
                event.preventDefault();
                dateField.focus();
                dateField.showPicker?.();
            }
        }
        if (event.ctrlKey && event.key.toLowerCase() === "p") {
            event.preventDefault();
            window.print();
        }
        if (event.key === "Enter" && !(event.target instanceof HTMLTextAreaElement)
            && !(event.target instanceof HTMLButtonElement)) {
            event.preventDefault();
            const fields = Array.from(document.querySelectorAll(
                "main form input:not([disabled]):not([readonly]), main form select:not([disabled]), main form textarea:not([disabled])"));
            const index = fields.indexOf(event.target);
            if (index >= 0) {
                const next = event.shiftKey ? fields[index - 1] : fields[index + 1];
                next?.focus();
            }
        }
    });

    mobileQuery.addEventListener("change", function () {
        closeMobileSidebar();
        refreshFlyouts();
    });
})();
