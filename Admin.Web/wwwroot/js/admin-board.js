(() => {
    "use strict";

    const board = document.getElementById("kb-board");
    if (!board || !window.signalR) {
        return;
    }

    const settings = board.dataset;
    const live = document.getElementById("kb-live");
    const liveText = live.querySelector(".kb-live-text");
    const soundButton = document.getElementById("kb-sound");
    const highlighted = new Set();
    const arriving = new Set();

    const liveLabels = {
        connecting: "Connecting…",
        live: "Live",
        reconnecting: "Reconnecting…",
        offline: "Offline"
    };

    function minutesSince(isoTime) {
        const placed = Date.parse(isoTime);
        return Number.isNaN(placed) ? 0 : Math.max(0, Math.floor((Date.now() - placed) / 60000));
    }

    function refreshAge(card) {
        const column = card.closest(".kb-col");
        const chip = card.querySelector(".kb-age");
        if (!column || !chip) {
            return;
        }

        const minutes = minutesSince(card.dataset.placedAt);
        const late = minutes >= Number(column.dataset.lateAfter);
        chip.textContent = minutes + "m";
        chip.classList.toggle("is-late", late);
        chip.setAttribute("aria-label", minutes + " minutes" + (late ? ", running late" : ""));
    }

    function refreshAllAges() {
        board.querySelectorAll(".kb-ticket").forEach(refreshAge);
    }

    function selectMinutes(form, minutes) {
        const input = form.querySelector("[data-estimated-minutes]");
        if (!input) {
            return;
        }

        input.value = minutes;
        form.querySelector("[data-accept-minutes]").textContent = minutes;
        form.querySelectorAll("[data-minutes]").forEach(button => {
            button.setAttribute("aria-pressed", String(button.dataset.minutes === String(minutes)));
        });
    }

    function readBoardPage(html) {
        const page = new DOMParser().parseFromString(html, "text/html");
        return page.querySelector("#kb-board .kb-grid") ? page : null;
    }

    function applyBoardPage(page) {
        const pickedMinutes = new Map();
        board.querySelectorAll(".kb-ticket [data-estimated-minutes]").forEach(input => {
            pickedMinutes.set(input.closest(".kb-ticket").id, input.value);
        });

        ["#kb-board .kb-grid", "#kb-board .kb-summary"].forEach(selector => {
            const fresh = page.querySelector(selector);
            const current = board.querySelector(selector.replace("#kb-board ", ""));
            if (fresh && current) {
                current.replaceWith(document.importNode(fresh, true));
            }
        });

        pickedMinutes.forEach((minutes, id) => {
            const form = document.querySelector("#" + CSS.escape(id) + " .kb-accept");
            if (form) {
                selectMinutes(form, minutes);
            }
        });

        highlighted.forEach(id => {
            const card = document.getElementById(id);
            if (card) {
                card.classList.add("kb-new");
                if (arriving.delete(id)) {
                    card.classList.add("kb-arrived");
                }
            } else {
                highlighted.delete(id);
                arriving.delete(id);
            }
        });

        refreshAllAges();
    }

    function showAlertsFrom(page) {
        const main = board.closest("main");
        if (!main) {
            return;
        }

        main.querySelectorAll(":scope > .alert").forEach(alert => alert.remove());
        const alerts = Array.from(page.querySelectorAll("main > .alert"), alert => document.importNode(alert, true));
        main.prepend(...alerts);
    }

    function rejectIsOpen() {
        return board.querySelector(".kb-reject[open]") !== null;
    }

    let syncing = false;
    let syncAgain = false;
    let syncAfterReject = false;

    async function syncBoard() {
        if (rejectIsOpen()) {
            syncAfterReject = true;
            return;
        }

        if (syncing) {
            syncAgain = true;
            return;
        }

        syncing = true;
        try {
            const response = await fetch(settings.boardUrl, {
                credentials: "same-origin",
                headers: { Accept: "text/html" }
            });
            const page = response.ok ? readBoardPage(await response.text()) : null;
            if (!page) {
                window.location.reload();
                return;
            }

            applyBoardPage(page);
        } catch (error) {
            console.error(error);
        } finally {
            syncing = false;
            if (syncAgain) {
                syncAgain = false;
                syncBoard();
            }
        }
    }

    async function sendAction(form, submitter) {
        const buttons = form.querySelectorAll("button");
        buttons.forEach(button => button.disabled = true);
        try {
            const response = await fetch(form.action, {
                method: "POST",
                body: submitter ? new FormData(form, submitter) : new FormData(form),
                credentials: "same-origin",
                headers: { Accept: "text/html" }
            });
            const page = response.ok ? readBoardPage(await response.text()) : null;
            if (!page) {
                window.location.assign(response.ok ? response.url : settings.boardUrl);
                return;
            }

            showAlertsFrom(page);
            applyBoardPage(page);
        } catch (error) {
            console.error(error);
            form.submit();
        } finally {
            if (form.isConnected) {
                buttons.forEach(button => button.disabled = false);
            }
            if (syncAfterReject && !rejectIsOpen()) {
                syncAfterReject = false;
                syncBoard();
            }
        }
    }

    let audio = null;

    function soundReady() {
        return audio !== null && audio.state === "running";
    }

    function refreshSoundButton() {
        soundButton.hidden = soundReady();
    }

    function unlockSound() {
        const AudioContextClass = window.AudioContext || window.webkitAudioContext;
        if (!AudioContextClass) {
            return;
        }

        if (audio === null) {
            audio = new AudioContextClass();
        }

        if (audio.state === "suspended") {
            audio.resume().then(refreshSoundButton, refreshSoundButton);
        }
        refreshSoundButton();
    }

    function playChime() {
        if (!soundReady()) {
            soundButton.hidden = false;
            return;
        }

        const start = audio.currentTime + 0.02;
        [[880, 0], [1318.5, 0.16]].forEach(([frequency, offset]) => {
            const oscillator = audio.createOscillator();
            const gain = audio.createGain();
            const at = start + offset;
            oscillator.type = "sine";
            oscillator.frequency.setValueAtTime(frequency, at);
            gain.gain.setValueAtTime(0.0001, at);
            gain.gain.exponentialRampToValueAtTime(0.22, at + 0.02);
            gain.gain.exponentialRampToValueAtTime(0.0001, at + 0.5);
            oscillator.connect(gain).connect(audio.destination);
            oscillator.start(at);
            oscillator.stop(at + 0.55);
        });
    }

    function onNewOrder(orderCard) {
        highlighted.add("order-" + orderCard.id);
        arriving.add("order-" + orderCard.id);
        playChime();
        syncBoard();
    }

    function setLive(state) {
        live.dataset.state = state;
        liveText.textContent = liveLabels[state];
    }

    board.addEventListener("click", event => {
        const minutesButton = event.target.closest("[data-minutes]");
        if (minutesButton) {
            selectMinutes(minutesButton.closest("form"), minutesButton.dataset.minutes);
        }
    });

    board.addEventListener("submit", event => {
        const form = event.target;
        if (form.closest(".kb-ticket")) {
            event.preventDefault();
            sendAction(form, event.submitter);
        }
    });

    board.addEventListener("toggle", event => {
        if (event.target.matches(".kb-reject") && !event.target.open && syncAfterReject && !rejectIsOpen()) {
            syncAfterReject = false;
            syncBoard();
        }
    }, true);

    const clearHighlight = event => {
        const card = event.target.closest && event.target.closest(".kb-ticket.kb-new");
        if (card) {
            card.classList.remove("kb-new");
            highlighted.delete(card.id);
        }
    };
    board.addEventListener("pointerdown", clearHighlight);
    board.addEventListener("focusin", clearHighlight);

    ["pointerdown", "keydown"].forEach(type => document.addEventListener(type, unlockSound, { capture: true }));
    soundButton.addEventListener("click", () => {
        unlockSound();
        if (audio !== null) {
            audio.resume().then(() => {
                refreshSoundButton();
                playChime();
            }, refreshSoundButton);
        }
    });
    soundButton.hidden = false;

    const connection = new signalR.HubConnectionBuilder()
        .withUrl(settings.hubPath)
        .withAutomaticReconnect()
        .build();

    connection.on(settings.newOrderEvent, onNewOrder);
    connection.on(settings.orderUpdatedEvent, syncBoard);
    connection.on(settings.pendingCountEvent, syncBoard);

    let missedEvents = false;

    async function start() {
        try {
            await connection.start();
            setLive("live");
            if (missedEvents) {
                missedEvents = false;
                syncBoard();
            }
        } catch (error) {
            console.error(error);
            missedEvents = true;
            setLive("offline");
            window.setTimeout(start, 15000);
        }
    }

    connection.onreconnecting(() => setLive("reconnecting"));
    connection.onreconnected(() => {
        setLive("live");
        syncBoard();
    });
    connection.onclose(() => {
        missedEvents = true;
        setLive("offline");
        window.setTimeout(start, 15000);
    });

    window.setInterval(refreshAllAges, 30000);
    document.addEventListener("visibilitychange", () => {
        if (!document.hidden) {
            refreshAllAges();
        }
    });

    refreshAllAges();
    start();
})();
