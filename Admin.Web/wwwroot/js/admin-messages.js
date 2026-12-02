(function () {
    "use strict";

    function formatPayload(text) {
        if (!text) {
            return "(empty)";
        }

        try {
            return JSON.stringify(JSON.parse(text), null, 2);
        } catch {
            return text;
        }
    }

    function setText(modal, selector, value) {
        const target = modal.querySelector(selector);
        if (target) {
            target.textContent = value || "";
        }
    }

    const modal = document.getElementById("message-payload-modal");
    if (modal) {
        modal.addEventListener("show.bs.modal", function (event) {
            const trigger = event.relatedTarget;
            if (!trigger) {
                return;
            }

            const data = trigger.dataset;
            setText(modal, "[data-payload-type]", data.type);
            setText(modal, "[data-payload-status]", data.status);
            setText(modal, "[data-payload-message-id]", data.messageId);
            setText(modal, "[data-payload-queue]", data.queue);
            setText(modal, "[data-payload-direction]", data.direction);
            setText(modal, "[data-payload-time]", data.time);
            setText(modal, "[data-payload-json]", formatPayload(data.payload));

            const error = modal.querySelector("[data-payload-error]");
            if (error) {
                error.textContent = data.error || "";
                error.hidden = !data.error;
            }
        });

        document.querySelectorAll("[data-payload-row]").forEach(function (row) {
            row.addEventListener("click", function (event) {
                if (event.target.closest("button, a") || String(window.getSelection())) {
                    return;
                }

                const opener = row.querySelector(".km-open");
                if (opener) {
                    opener.click();
                }
            });
        });
    }

    document.querySelectorAll("form[data-confirm]").forEach(function (form) {
        form.addEventListener("submit", function (event) {
            if (!window.confirm(form.dataset.confirm)) {
                event.preventDefault();
            }
        });
    });
})();
