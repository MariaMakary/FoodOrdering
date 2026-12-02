(() => {
    "use strict";

    function choose(form, minutes, custom) {
        const input = form.querySelector("[data-estimated-minutes]");
        if (!input) {
            return;
        }

        input.value = minutes;
        form.querySelector("[data-accept-minutes]").textContent = minutes;
        form.querySelectorAll("[data-minutes]").forEach(button => {
            button.setAttribute("aria-pressed", String(!custom && button.dataset.minutes === String(minutes)));
        });

        const other = form.querySelector("[data-other-minutes]");
        if (other) {
            other.classList.toggle("is-picked", custom);
        }
    }

    function readPick(form) {
        const input = form.querySelector("[data-estimated-minutes]");
        const other = form.querySelector("[data-other-minutes]");
        return input ? { minutes: input.value, typed: other ? other.value : "" } : null;
    }

    function restorePick(form, pick) {
        const other = form.querySelector("[data-other-minutes]");
        if (other) {
            other.value = pick.typed;
        }
        choose(form, pick.minutes, pick.typed !== "");
    }

    document.addEventListener("click", event => {
        const button = event.target.closest("[data-minutes]");
        if (!button) {
            return;
        }

        const form = button.closest("form");
        const other = form.querySelector("[data-other-minutes]");
        if (other) {
            other.value = "";
        }
        choose(form, button.dataset.minutes, false);
    });

    document.addEventListener("input", event => {
        const other = event.target.closest("[data-other-minutes]");
        if (!other) {
            return;
        }

        const form = other.closest("form");
        const typed = other.value.trim();
        if (typed === "") {
            choose(form, form.querySelector("[data-estimated-minutes]").defaultValue, false);
        } else {
            choose(form, typed, true);
        }
    });

    const modal = document.getElementById("reject-order-modal");
    if (modal) {
        const form = modal.querySelector("[data-reject-form]");
        const reason = form.querySelector("[data-reject-reason]");

        const checkReason = () => {
            reason.setCustomValidity(reason.value.trim() === "" ? "Write a reason for the customer." : "");
        };

        modal.addEventListener("show.bs.modal", event => {
            const trigger = event.relatedTarget;
            if (!trigger) {
                return;
            }

            if (form.getAttribute("action") !== trigger.dataset.rejectUrl) {
                reason.value = "";
            }
            form.setAttribute("action", trigger.dataset.rejectUrl);
            form.querySelector("[data-reject-return-url]").value = trigger.dataset.returnUrl;
            modal.querySelector("[data-reject-number]").textContent = trigger.dataset.orderNumber;
            checkReason();
        });

        modal.addEventListener("shown.bs.modal", () => reason.focus());
        reason.addEventListener("input", checkReason);
    }

    window.orderActions = { readPick, restorePick };
})();
