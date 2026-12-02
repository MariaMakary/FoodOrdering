(() => {
  const busyClass = "is-busy";

  document.addEventListener("submit", (event) => {
    const form = event.target;
    if (!(form instanceof HTMLFormElement) || form.method.toLowerCase() !== "post") {
      return;
    }

    const buttons = [...form.querySelectorAll("button[type=submit], button:not([type]), input[type=submit]")];
    window.setTimeout(() => {
      if (event.defaultPrevented) {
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

    document.querySelectorAll("." + busyClass).forEach((button) => {
      button.disabled = false;
      button.classList.remove(busyClass);
      button.removeAttribute("aria-busy");
    });
  });
})();
