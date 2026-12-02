(() => {
    const describe = (stars) => (stars ? `${stars} of 5 stars` : "Not rated yet, will be skipped");

    document.querySelectorAll("[data-stars-group]").forEach((group) => {
        const status = group.querySelector("[data-stars-status]");
        const radios = group.querySelectorAll('input[type="radio"]');
        const clear = group.querySelector("[data-stars-clear]");

        const update = () => {
            const checked = group.querySelector('input[type="radio"]:checked');
            status.textContent = describe(checked ? checked.value : null);
            clear.hidden = !checked;
        };

        radios.forEach((radio) => radio.addEventListener("change", update));
        clear.addEventListener("click", () => {
            radios.forEach((radio) => {
                radio.checked = false;
            });
            update();
            radios[radios.length - 1].focus();
        });

        update();
    });
})();
