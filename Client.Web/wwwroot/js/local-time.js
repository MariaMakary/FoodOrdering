(() => {
  const formats = {
    time: { hour: "2-digit", minute: "2-digit" },
    date: { day: "numeric", month: "short", year: "numeric", hour: "2-digit", minute: "2-digit" }
  };

  document.querySelectorAll("time[data-local-time]").forEach((time) => {
    const value = time.getAttribute("datetime");
    if (!value) {
      return;
    }

    const format = formats[time.dataset.localTime] ?? formats.time;
    time.textContent = new Date(value).toLocaleString([], format);
  });
})();
