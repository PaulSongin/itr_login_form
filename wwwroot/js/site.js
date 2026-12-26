document.addEventListener("DOMContentLoaded", function () {
    // Initialize Bootstrap tooltips without animations
    const tooltipElements = document.querySelectorAll('[data-bs-toggle="tooltip"]');
    tooltipElements.forEach(function (el) {
        new bootstrap.Tooltip(el, { animation: false });
    });

    // Password visibility toggle on Login / Register forms
    document.querySelectorAll("[data-toggle-password]").forEach(function (btn) {
        btn.addEventListener("click", function () {
            const targetId = btn.getAttribute("data-toggle-password");
            const input = document.getElementById(targetId);
            if (!input) return;

            const isPassword = input.type === "password";
            input.type = isPassword ? "text" : "password";

            const icon = btn.querySelector("i");
            if (icon) {
                icon.className = isPassword ? "bi bi-eye-slash" : "bi bi-eye";
            }
        });
    });

    // Select all / deselect all checkboxes & toolbar button state
    const selectAll = document.getElementById("selectAllCheckbox");
    const rowCheckboxes = Array.from(document.querySelectorAll(".user-checkbox"));
    const selectionButtons = Array.from(document.querySelectorAll("[data-requires-selection]"));

    function updateToolbarState() {
        const checkedCount = rowCheckboxes.filter(cb => cb.checked).length;
        const hasSelection = checkedCount > 0;

        selectionButtons.forEach(function (btn) {
            btn.disabled = !hasSelection;
        });

        if (selectAll) {
            selectAll.checked = rowCheckboxes.length > 0 && checkedCount === rowCheckboxes.length;
            selectAll.indeterminate = checkedCount > 0 && checkedCount < rowCheckboxes.length;
        }
    }

    if (selectAll) {
        selectAll.addEventListener("change", function () {
            rowCheckboxes.forEach(function (cb) {
                cb.checked = selectAll.checked;
            });
            updateToolbarState();
        });
    }

    rowCheckboxes.forEach(function (cb) {
        cb.addEventListener("change", updateToolbarState);
    });

    updateToolbarState();
});
