(() => {
    "use strict";

    const board = document.getElementById("kb-board");
    if (!board || !window.signalR) {
        return;
    }

    const settings = board.dataset;
    const cardTemplate = document.getElementById("kb-card-template");
    const live = document.getElementById("kb-live");
    const liveText = live.querySelector(".kb-live-text");
    const soundButton = document.getElementById("kb-sound");
    const reducedMotion = window.matchMedia("(prefers-reduced-motion: reduce)");
    const columns = new Map();
    board.querySelectorAll(".kb-col").forEach(column => columns.set(column.dataset.status, column));

    const liveLabels = {
        connecting: "Connecting…",
        live: "Live",
        reconnecting: "Reconnecting…",
        offline: "Offline"
    };

    function cardsOf(column) {
        return column.querySelectorAll(".kb-ticket:not(.kb-leaving)");
    }

    function findCard(orderId) {
        return document.getElementById("order-" + orderId);
    }

    function minutesSince(isoTime) {
        const placed = Date.parse(isoTime);
        return Number.isNaN(placed) ? 0 : Math.max(0, Math.floor((Date.now() - placed) / 60000));
    }

    function refreshAge(card) {
        const column = card.closest(".kb-col");
        const chip = card.querySelector("[data-field='age']");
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
        board.querySelectorAll(".kb-grid .kb-ticket").forEach(refreshAge);
    }

    function refreshCounts() {
        const totals = {};
        columns.forEach(column => {
            const count = cardsOf(column).length;
            column.querySelector("[data-column-count]").textContent = count;
            column.querySelector("[data-column-empty]").hidden = count > 0;
            const group = column.dataset.summary;
            if (group) {
                totals[group] = (totals[group] || 0) + count;
            }
        });

        board.querySelectorAll("[data-summary-count]").forEach(element => {
            const value = String(totals[element.dataset.summaryCount] || 0);
            if (element.textContent !== value) {
                element.textContent = value;
            }
        });
    }

    function payStateOf(paymentMethod, isPaid) {
        if (isPaid) {
            return "Paid";
        }

        return paymentMethod === "Cash" ? "Cash" : "Awaiting";
    }

    function applyPayment(card, isPaid) {
        card.dataset.paid = String(isPaid);
        if (isPaid) {
            card.dataset.awaitingPayment = "false";
        }

        card.querySelector("[data-field='pay']").dataset.pay = payStateOf(card.dataset.paymentMethod, isPaid);
        const accept = card.querySelector(".kb-go");
        if (accept) {
            accept.disabled = card.dataset.awaitingPayment === "true";
        }
    }

    function renderActions(card) {
        const container = card.querySelector("[data-field='actions']");
        const template = board.querySelector(
            "template[data-actions-for='" + card.dataset.status + "-" + card.dataset.deliveryType + "']");
        if (!template) {
            container.replaceChildren();
            return;
        }

        const actions = template.content.cloneNode(true);
        actions.querySelectorAll("form[action]").forEach(form => {
            form.setAttribute("action", form.getAttribute("action").replace(settings.templateId, card.dataset.orderId));
        });
        container.replaceChildren(actions);
    }

    function fillItems(list, items) {
        const sample = list.querySelector(".kb-item");
        list.replaceChildren();
        (items || []).forEach(item => {
            const line = sample.cloneNode(true);
            line.querySelector("[data-field='quantity']").textContent = item.quantity + "×";
            line.querySelector("[data-field='name']").textContent = item.name;
            const extras = line.querySelector("[data-field='extras']");
            if (item.extras) {
                extras.textContent = item.extras;
            } else {
                extras.remove();
            }
            list.appendChild(line);
        });
    }

    function buildCard(orderCard) {
        const card = cardTemplate.content.firstElementChild.cloneNode(true);
        card.id = "order-" + orderCard.id;
        card.dataset.orderId = orderCard.id;
        card.dataset.status = orderCard.status;
        card.dataset.deliveryType = orderCard.deliveryType;
        card.dataset.paymentMethod = orderCard.paymentMethod;
        card.dataset.awaitingPayment = String(Boolean(orderCard.isAwaitingPayment));
        card.dataset.placedAt = orderCard.placedAt;
        card.setAttribute("aria-label", "Order " + orderCard.orderNumber);
        card.querySelector("[data-field='number']").textContent = orderCard.orderNumber;
        card.querySelector("[data-field='customer']").textContent = orderCard.customerName;
        card.querySelector("[data-field='mode']").textContent = orderCard.deliveryType;
        card.querySelector("[data-field='total']").textContent = "$" + Number(orderCard.total).toFixed(2);
        fillItems(card.querySelector("[data-field='items']"), orderCard.items);
        renderActions(card);
        applyPayment(card, Boolean(orderCard.isPaid));
        return card;
    }

    function placeCard(card, column) {
        const container = column.querySelector("[data-column-cards]");
        const placed = Date.parse(card.dataset.placedAt);
        const later = Array.from(cardsOf(column)).find(other =>
            other !== card && Date.parse(other.dataset.placedAt) > placed);
        container.insertBefore(card, later || null);
        refreshAge(card);
    }

    function highlight(card) {
        card.classList.remove("kb-new");
        void card.offsetWidth;
        card.classList.add("kb-new");
    }

    function removeCard(card) {
        const finish = () => {
            card.remove();
            refreshCounts();
        };

        if (reducedMotion.matches) {
            finish();
            return;
        }

        card.classList.add("kb-leaving");
        refreshCounts();
        card.addEventListener("animationend", finish, { once: true });
        window.setTimeout(() => {
            if (card.isConnected) {
                finish();
            }
        }, 600);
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

    function readBoardPage(html) {
        const page = new DOMParser().parseFromString(html, "text/html");
        return page.getElementById("kb-board") ? page : null;
    }

    function applyBoardPage(page) {
        const highlighted = new Set(Array.from(board.querySelectorAll(".kb-ticket.kb-new"), card => card.id));
        page.querySelectorAll("#kb-board .kb-col").forEach(fresh => {
            const column = columns.get(fresh.dataset.status);
            if (!column) {
                return;
            }

            const cards = Array.from(fresh.querySelectorAll("[data-column-cards] > .kb-ticket"), card => {
                const imported = document.importNode(card, true);
                if (highlighted.has(imported.id)) {
                    imported.classList.add("kb-new");
                }
                return imported;
            });
            column.querySelector("[data-column-cards]").replaceChildren(...cards);
        });
        refreshAllAges();
        refreshCounts();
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

    let syncing = false;
    let syncAgain = false;

    async function syncBoard() {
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
            const page = readBoardPage(await response.text());
            if (!response.ok || !page) {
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

    function onNewOrder(orderCard) {
        const column = columns.get(orderCard.status);
        if (!column || findCard(orderCard.id)) {
            return;
        }

        const card = buildCard(orderCard);
        placeCard(card, column);
        highlight(card);
        refreshCounts();
        playChime();
    }

    function onOrderUpdated(orderId, status, isPaid) {
        const card = findCard(orderId);
        const column = columns.get(status);
        if (!column) {
            if (card) {
                removeCard(card);
            }
            return;
        }

        if (!card) {
            syncBoard();
            return;
        }

        if (card.dataset.status !== status) {
            card.dataset.status = status;
            renderActions(card);
            placeCard(card, column);
        }
        applyPayment(card, Boolean(isPaid));
        refreshCounts();
    }

    function onPendingCountChanged(count) {
        const placed = columns.get("Placed");
        if (placed && cardsOf(placed).length !== Number(count)) {
            syncBoard();
        }
    }

    function setLive(state) {
        live.dataset.state = state;
        liveText.textContent = liveLabels[state];
    }

    board.addEventListener("click", event => {
        const minutesButton = event.target.closest("[data-minutes]");
        if (!minutesButton) {
            return;
        }

        const form = minutesButton.closest("form");
        const minutes = minutesButton.dataset.minutes;
        form.querySelector("[data-estimated-minutes]").value = minutes;
        form.querySelector("[data-accept-minutes]").textContent = minutes;
        form.querySelectorAll("[data-minutes]").forEach(button => {
            button.setAttribute("aria-pressed", String(button === minutesButton));
        });
    });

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
                const card = form.closest(".kb-ticket");
                if (card) {
                    applyPayment(card, card.dataset.paid === "true");
                }
            }
        }
    }

    board.addEventListener("submit", event => {
        const form = event.target;
        if (!form.closest(".kb-ticket")) {
            return;
        }

        event.preventDefault();
        sendAction(form, event.submitter);
    });

    const clearHighlight = event => {
        const card = event.target.closest && event.target.closest(".kb-ticket.kb-new");
        if (card) {
            card.classList.remove("kb-new");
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
    connection.on(settings.orderUpdatedEvent, onOrderUpdated);
    connection.on(settings.pendingCountEvent, onPendingCountChanged);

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
    refreshCounts();
    start();
})();
