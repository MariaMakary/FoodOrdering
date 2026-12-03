(function () {
    "use strict";

    const renumberAttributes = ["name", "id", "for", "data-valmsg-for"];

    function renumberRow(row, index) {
        row.querySelectorAll("*").forEach(function (element) {
            renumberAttributes.forEach(function (attribute) {
                const value = element.getAttribute(attribute);
                if (value === null) {
                    return;
                }
                element.setAttribute(attribute, value
                    .replace(/Extras\[\d+\]/g, "Extras[" + index + "]")
                    .replace(/Extras_\d+__/g, "Extras_" + index + "__"));
            });
        });
    }

    function refreshValidation(form) {
        const jq = window.jQuery;
        if (!form || !jq || !jq.validator || !jq.validator.unobtrusive) {
            return;
        }
        jq(form).removeData("validator").removeData("unobtrusiveValidation");
        jq.validator.unobtrusive.parse(form);
    }

    function setUpExtras(editor) {
        const list = editor.querySelector("[data-extras-list]");
        const template = editor.querySelector("[data-extra-template]");
        const head = editor.querySelector("[data-extras-head]");
        const empty = editor.querySelector("[data-extras-empty]");
        const form = editor.closest("form");

        function renumberAll() {
            const rows = list.querySelectorAll("[data-extra-row]");
            rows.forEach(renumberRow);
            head.hidden = rows.length === 0;
            empty.hidden = rows.length > 0;
            refreshValidation(form);
        }

        editor.querySelector("[data-extra-add]").addEventListener("click", function () {
            const row = template.content.firstElementChild.cloneNode(true);
            list.appendChild(row);
            renumberAll();
            row.querySelector("input[name$='.Name']").focus();
        });

        list.addEventListener("click", function (event) {
            const button = event.target.closest("[data-extra-remove]");
            if (!button) {
                return;
            }
            const row = button.closest("[data-extra-row]");
            const next = row.nextElementSibling || row.previousElementSibling;
            row.remove();
            renumberAll();
            const target = next ? next.querySelector("[data-extra-remove]") : editor.querySelector("[data-extra-add]");
            target.focus();
        });
    }

    function setUpPhoto(area) {
        const input = area.querySelector("[data-photo-input]");
        const preview = area.querySelector("[data-photo-preview]");
        const error = area.querySelector("[data-photo-error]");
        const maxBytes = Number(area.dataset.maxBytes) || 0;
        const originalSrc = preview.getAttribute("src");
        let objectUrl = null;

        function showMessage(text) {
            error.textContent = text;
        }

        function showOriginal() {
            preview.hidden = !originalSrc;
            if (originalSrc) {
                preview.src = originalSrc;
            }
        }

        preview.addEventListener("error", function () {
            if (objectUrl && preview.src === objectUrl) {
                showMessage("This file isn't a JPG or PNG image we can open.");
                URL.revokeObjectURL(objectUrl);
                objectUrl = null;
                showOriginal();
            } else {
                preview.hidden = true;
            }
        });

        input.addEventListener("change", function () {
            if (objectUrl) {
                URL.revokeObjectURL(objectUrl);
                objectUrl = null;
            }
            showMessage("");
            const file = input.files && input.files[0];
            if (!file) {
                showOriginal();
                return;
            }
            if (!/^image\/(jpeg|png)$/.test(file.type)) {
                showMessage("The photo must be a JPG or PNG image.");
            } else if (maxBytes > 0 && file.size > maxBytes) {
                showMessage("The photo must be " + area.dataset.maxText + " or smaller.");
            }
            objectUrl = URL.createObjectURL(file);
            preview.src = objectUrl;
            preview.hidden = false;
        });
    }

    document.querySelectorAll("[data-extras]").forEach(setUpExtras);
    document.querySelectorAll("[data-photo]").forEach(setUpPhoto);
})();
