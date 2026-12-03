window.Wasel = Object.freeze({
  formatMoney: (amount) =>
    "$" + Number(amount).toLocaleString("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 })
});

(() => {
  const busyClass = "is-busy";
  const submittingAttribute = "data-submitting";

  const showFallback = (image) => {
    image.nextElementSibling?.removeAttribute("hidden");
    image.remove();
  };

  document.addEventListener("error", (event) => {
    if (event.target instanceof HTMLImageElement && event.target.hasAttribute("data-fallback")) {
      showFallback(event.target);
    }
  }, true);

  document.querySelectorAll("img[data-fallback]").forEach((image) => {
    if (image.complete && image.naturalWidth === 0) {
      showFallback(image);
    }
  });

  document.addEventListener("submit", (event) => {
    const form = event.target;
    if (!(form instanceof HTMLFormElement) || event.defaultPrevented) {
      return;
    }

    if (form.hasAttribute(submittingAttribute)) {
      event.preventDefault();
      return;
    }

    if (form.dataset.confirm && !window.confirm(form.dataset.confirm)) {
      event.preventDefault();
      return;
    }

    if (form.method.toLowerCase() !== "post") {
      return;
    }

    form.setAttribute(submittingAttribute, "");
    const buttons = [...form.querySelectorAll("button[type=submit], button:not([type]), input[type=submit]")];
    window.setTimeout(() => {
      if (event.defaultPrevented) {
        form.removeAttribute(submittingAttribute);
        return;
      }

      buttons.forEach((button) => {
        button.disabled = true;
        button.classList.add(busyClass);
        button.setAttribute("aria-busy", "true");
      });
    }, 0);
  });

  window.addEventListener("pageshow", (event) => {
    if (!event.persisted) {
      return;
    }

    document.querySelectorAll(`[${submittingAttribute}]`).forEach((form) => form.removeAttribute(submittingAttribute));
    document.querySelectorAll("." + busyClass).forEach((button) => {
      button.disabled = false;
      button.classList.remove(busyClass);
      button.removeAttribute("aria-busy");
    });
  });
})();
