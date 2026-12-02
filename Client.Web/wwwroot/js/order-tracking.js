(() => {
  const script = document.currentScript;
  const hubUrl = script?.dataset.hubUrl;
  if (!hubUrl || typeof signalR === "undefined") {
    return;
  }

  const finalStatuses = new Set(["Delivered", "Rejected", "Cancelled"]);
  const retryDelayMs = 5000;
  const reloadDelayMs = 2500;

  const badgeLabel = (status) => (status === "OutForDelivery" ? "Out for delivery" : status);

  const statusText = (status, pickup) => ({
    Placed: "Waiting for the restaurant",
    Accepted: "Accepted",
    Preparing: "Being prepared",
    Ready: pickup ? "Ready to collect" : "Ready, waiting for the driver",
    OutForDelivery: "On the way",
    Delivered: pickup ? "Collected" : "Delivered",
    Rejected: "The restaurant couldn't take this order",
    Cancelled: "Cancelled"
  }[status] ?? status);

  const detailsHint = (status, pickup) => ({
    Placed: "You can still cancel it until the restaurant accepts it.",
    Accepted: "The kitchen is on it.",
    Preparing: "The kitchen is on it.",
    Ready: pickup ? "Come to the counter to pick it up." : "A driver will pick it up soon.",
    OutForDelivery: "Your food is on its way to you.",
    Delivered: "Enjoy your meal!"
  }[status] ?? "");

  const formatTime = (date) => date.toLocaleTimeString([], { hour: "2-digit", minute: "2-digit" });

  const updateBadges = (orderId, status) => {
    document.querySelectorAll(`[data-order-id="${orderId}"] [data-status-badge]`).forEach((badge) => {
      badge.className = `badge rounded-pill status-badge status-badge--${status.toLowerCase()}`;
      badge.dataset.status = status;
      badge.textContent = badgeLabel(status);
    });
  };

  const updateStatusCard = (orderId, status, timeline) => {
    const card = document.getElementById(`status-${orderId}`);
    if (!card) {
      return;
    }

    const pickup = card.dataset.deliveryType === "Pickup";
    card.dataset.status = status;
    card.querySelector("[data-status-text]").textContent = statusText(status, pickup);

    const hint = card.querySelector("[data-status-hint]");
    hint.textContent = timeline ? detailsHint(status, pickup) : "Open the order to follow every step.";
    hint.hidden = hint.textContent === "";

    card.querySelector(".order-status__dot")?.classList.toggle("order-status__dot--waiting", status === "Placed");
  };

  const updateEta = (orderId, status, estimatedTime) => {
    const box = document.getElementById(`eta-${orderId}`);
    if (!box) {
      return;
    }

    const time = box.querySelector("time");
    if (estimatedTime) {
      time.setAttribute("datetime", estimatedTime);
      time.textContent = formatTime(new Date(estimatedTime));
    }

    box.hidden = !time.getAttribute("datetime") || finalStatuses.has(status);
  };

  const updateTimeline = (timeline, status) => {
    const steps = [...timeline.querySelectorAll("[data-step]")];
    const current = steps.findIndex((step) => step.dataset.step === status);
    if (current < 0) {
      return;
    }

    steps.forEach((step, index) => {
      const done = index < current || (index === current && status === "Delivered");
      step.classList.toggle("is-done", done);
      step.classList.toggle("is-current", index === current && !done);
      step.classList.toggle("is-pending", index > current);
      if (index === current) {
        step.setAttribute("aria-current", "step");
      } else {
        step.removeAttribute("aria-current");
      }
    });

    const time = steps[current].querySelector(".order-timeline__time");
    if (time && !time.textContent.trim()) {
      time.textContent = formatTime(new Date());
    }
  };

  const updateActions = (status) => {
    if (status !== "Placed") {
      document.querySelectorAll("[data-cancel-form]").forEach((form) => form.remove());
    }

    if (status === "Delivered") {
      document.querySelectorAll("[data-rate-link]").forEach((link) => {
        link.hidden = false;
      });
    }

    document.querySelectorAll(".order-actions[data-order-actions]").forEach((actions) => {
      actions.hidden = ![...actions.children].some((child) => !child.hidden);
    });
  };

  const orderNumberOf = (orderId) =>
    document.querySelector(`[data-order-id="${orderId}"][data-order-number]`)?.dataset.orderNumber;

  const toastContainer = () => {
    let container = document.getElementById("order-toasts");
    if (!container) {
      container = document.createElement("div");
      container.id = "order-toasts";
      container.className = "toast-container position-fixed bottom-0 end-0 p-3";
      document.body.append(container);
    }

    return container;
  };

  const showToast = (orderId, status) => {
    const number = orderNumberOf(orderId);
    const toast = document.createElement("div");
    toast.className = "toast order-toast align-items-center border-0";
    toast.setAttribute("role", "status");
    toast.setAttribute("aria-live", "polite");
    toast.setAttribute("aria-atomic", "true");

    const row = document.createElement("div");
    row.className = "d-flex";
    const body = document.createElement("div");
    body.className = "toast-body";
    const subject = number ? "Order " + number : "Your order";
    body.textContent = `${subject} is now ${badgeLabel(status)}`;
    const close = document.createElement("button");
    close.type = "button";
    close.className = "btn-close btn-close-white me-2 m-auto";
    close.dataset.bsDismiss = "toast";
    close.setAttribute("aria-label", "Close");
    row.append(body, close);
    toast.append(row);

    toastContainer().append(toast);
    toast.addEventListener("hidden.bs.toast", () => toast.remove());
    bootstrap.Toast.getOrCreateInstance(toast, { delay: 6000 }).show();
  };

  const onStatusUpdated = (orderId, status, estimatedTime) => {
    showToast(orderId, status);
    updateBadges(orderId, status);

    const card = document.getElementById(`status-${orderId}`);
    if (!card) {
      return;
    }

    const timeline = document.querySelector(".order-timeline");
    if (timeline && (status === "Rejected" || status === "Cancelled")) {
      setTimeout(() => window.location.reload(), reloadDelayMs);
      return;
    }

    updateStatusCard(orderId, status, timeline);
    updateEta(orderId, status, estimatedTime);
    if (timeline) {
      updateTimeline(timeline, status);
      updateActions(status);
    }
  };

  const connection = new signalR.HubConnectionBuilder()
    .withUrl(hubUrl)
    .withAutomaticReconnect()
    .build();

  connection.on("OrderStatusUpdated", onStatusUpdated);
  connection.onreconnected(() => window.location.reload());

  const start = async (reloadWhenConnected) => {
    try {
      await connection.start();
      if (reloadWhenConnected) {
        window.location.reload();
      }
    } catch {
      setTimeout(() => void start(reloadWhenConnected), retryDelayMs);
    }
  };

  connection.onclose(() => setTimeout(() => void start(true), retryDelayMs));
  void start(false);
})();
