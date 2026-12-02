(() => {
    "use strict";

    const settings = document.body.dataset;
    if (!settings.adminHub || !settings.pendingCountEvent || !window.signalR) {
        return;
    }

    function heroTextFor(hero, count) {
        if (count === 0) {
            return hero.dataset.textNone;
        }

        return count === 1 ? hero.dataset.textOne : hero.dataset.textMany;
    }

    function showPendingCount(value) {
        const count = Number(value);
        if (!Number.isInteger(count) || count < 0) {
            return;
        }

        document.querySelectorAll("[data-pending-count]").forEach(element => {
            element.textContent = String(count);
        });

        document.querySelectorAll("[data-pending-badge]").forEach(badge => {
            badge.hidden = count === 0;
        });

        document.querySelectorAll("[data-pending-hero]").forEach(hero => {
            hero.dataset.state = count > 0 ? "busy" : "clear";
            const text = hero.querySelector("[data-pending-text]");
            if (text) {
                text.textContent = heroTextFor(hero, count);
            }
        });
    }

    const retryDelayMs = 15000;
    const stateListeners = [];
    let state = "connecting";

    function setState(next) {
        state = next;
        stateListeners.forEach(listener => listener(next));
    }

    const connection = new signalR.HubConnectionBuilder()
        .withUrl(settings.adminHub)
        .withAutomaticReconnect()
        .build();

    connection.on(settings.pendingCountEvent, showPendingCount);

    async function start() {
        try {
            await connection.start();
            setState("live");
        } catch (error) {
            console.error("Could not connect to the admin hub.", error);
            setState("offline");
            window.setTimeout(start, retryDelayMs);
        }
    }

    connection.onreconnecting(() => setState("reconnecting"));
    connection.onreconnected(() => setState("live"));
    connection.onclose(() => {
        setState("offline");
        window.setTimeout(start, retryDelayMs);
    });

    window.adminHub = {
        on: (eventName, handler) => connection.on(eventName, handler),
        onStateChange: listener => {
            stateListeners.push(listener);
            listener(state);
        }
    };

    start();
})();
