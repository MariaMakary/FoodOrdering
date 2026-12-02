(() => {
    "use strict";

    const page = document.querySelector("[data-reports]");
    if (!page || !window.Chart) {
        return;
    }

    const settings = page.dataset;
    const statusTitles = JSON.parse(settings.statusTitles || "{}");
    const form = page.querySelector("[data-report-form]");
    const fromInput = page.querySelector("[data-report-from]");
    const toInput = page.querySelector("[data-report-to]");
    const periodText = page.querySelector("[data-report-period]");
    const errorBox = page.querySelector("[data-report-error]");
    const chartArea = page.querySelector("[data-report-charts]");
    const charts = {};
    let pending = null;

    const css = getComputedStyle(document.documentElement);
    const token = name => css.getPropertyValue(name).trim();
    const colors = {
        line: token("--basil"),
        peak: token("--peel"),
        fill: token("--basil-wash"),
        grid: token("--ring"),
        axis: token("--ash"),
        text: token("--char"),
        tooltip: token("--char")
    };
    const statusColors = {
        Delivered: token("--basil"),
        Rejected: token("--chili-deep"),
        Cancelled: token("--chili")
    };

    Chart.defaults.font.family = token("--mono");
    Chart.defaults.font.size = 11;
    Chart.defaults.color = colors.axis;
    Chart.defaults.borderColor = colors.grid;
    Chart.defaults.maintainAspectRatio = false;
    Chart.defaults.plugins.legend.display = false;
    Chart.defaults.plugins.tooltip.backgroundColor = colors.tooltip;
    Chart.defaults.plugins.tooltip.titleFont = { family: token("--text"), weight: "700" };
    Chart.defaults.plugins.tooltip.bodyFont = { family: token("--mono") };
    Chart.defaults.plugins.tooltip.padding = 10;
    Chart.defaults.plugins.tooltip.displayColors = false;
    Chart.defaults.animation.duration = window.matchMedia("(prefers-reduced-motion: reduce)").matches ? 0 : 400;

    const money = value => "$" + Number(value).toLocaleString("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    const count = value => Number(value).toLocaleString("en-US");
    const minutes = value => value === null || value === undefined ? "-" : Number(value).toFixed(1) + " min";
    const percent = value => (Number(value) * 100).toFixed(1) + "%";
    const shortDay = label => label.slice(5);

    function dayCount(from, to) {
        const days = Math.round((Date.parse(to) - Date.parse(from)) / 86400000) + 1;
        return days === 1 ? "1 day" : days + " days";
    }

    function peakIndex(values) {
        let best = -1;
        values.forEach((value, i) => {
            if (Number(value) > 0 && (best < 0 || Number(value) > Number(values[best]))) {
                best = i;
            }
        });
        return best;
    }

    function highlight(values, peakColor, otherColor) {
        const peak = peakIndex(values);
        return values.map((_, i) => i === peak ? peakColor : otherColor);
    }

    function countAxis() {
        return { beginAtZero: true, ticks: { precision: 0 }, grid: { color: colors.grid }, border: { display: false } };
    }

    function categoryAxis(font) {
        return { grid: { display: false }, border: { color: colors.grid }, ticks: font ? { font: font } : {} };
    }

    function lineChart(series, format) {
        const values = series.values.map(Number);
        const peak = peakIndex(values);
        return {
            type: "line",
            data: {
                labels: series.labels.map(shortDay),
                datasets: [{
                    data: values,
                    borderColor: colors.line,
                    backgroundColor: colors.fill,
                    borderWidth: 2.5,
                    fill: true,
                    tension: 0.3,
                    pointRadius: values.map((_, i) => i === peak ? 5 : 0),
                    pointHoverRadius: 5,
                    pointBackgroundColor: values.map((_, i) => i === peak ? colors.peak : colors.line),
                    pointBorderColor: values.map((_, i) => i === peak ? colors.peak : colors.line)
                }]
            },
            options: {
                interaction: { mode: "index", intersect: false },
                scales: {
                    x: categoryAxis(),
                    y: Object.assign(countAxis(), { ticks: { precision: 0, callback: value => format(value) } })
                },
                plugins: {
                    tooltip: {
                        callbacks: {
                            title: items => series.labels[items[0].dataIndex],
                            label: item => format(item.raw)
                        }
                    }
                }
            }
        };
    }

    function barChart(labels, values, barColors, horizontal, format) {
        const valueAxis = countAxis();
        const labelAxis = categoryAxis(horizontal ? { family: token("--text"), size: 12, weight: "600" } : null);
        if (horizontal) {
            labelAxis.ticks.color = colors.text;
        }

        return {
            type: "bar",
            data: {
                labels: labels,
                datasets: [{
                    data: values,
                    backgroundColor: barColors,
                    borderRadius: 6,
                    maxBarThickness: horizontal ? 22 : 28
                }]
            },
            options: {
                indexAxis: horizontal ? "y" : "x",
                scales: horizontal ? { x: valueAxis, y: labelAxis } : { x: labelAxis, y: valueAxis },
                plugins: {
                    tooltip: { callbacks: { label: item => format(item.raw) } }
                }
            }
        };
    }

    function buildConfigs(data) {
        const perHour = data.ordersPerHour.values.map(Number);
        const dishes = data.topDishes.values.map(Number);
        const statuses = data.ordersByStatus.labels
            .map((status, i) => ({ status: status, value: Number(data.ordersByStatus.values[i]) }))
            .filter(entry => entry.value > 0);

        return {
            ordersPerDay: lineChart(data.ordersPerDay, count),
            revenuePerDay: lineChart(data.revenuePerDay, money),
            ordersPerHour: barChart(data.ordersPerHour.labels, perHour, highlight(perHour, colors.peak, colors.line), false, count),
            topDishes: barChart(data.topDishes.labels, dishes, highlight(dishes, colors.peak, colors.line), true, count),
            ordersByStatus: barChart(
                statuses.map(entry => statusTitles[entry.status] || entry.status),
                statuses.map(entry => entry.value),
                statuses.map(entry => statusColors[entry.status] || colors.axis),
                true,
                count)
        };
    }

    function isEmpty(config) {
        const values = config.data.datasets[0].data;
        return values.length === 0 || values.every(value => Number(value) === 0);
    }

    function drawCharts(data) {
        const configs = buildConfigs(data);
        Object.keys(configs).forEach(name => {
            const canvas = page.querySelector('[data-chart="' + name + '"]');
            if (!canvas) {
                return;
            }

            if (charts[name]) {
                charts[name].destroy();
                delete charts[name];
            }

            const empty = isEmpty(configs[name]);
            canvas.parentElement.dataset.empty = empty ? "true" : "false";
            if (!empty) {
                charts[name] = new Chart(canvas, configs[name]);
            }
        });
    }

    function showPeaks(data) {
        const peaks = {
            ordersPerDay: [data.ordersPerDay, count, label => label],
            revenuePerDay: [data.revenuePerDay, money, label => label],
            ordersPerHour: [data.ordersPerHour, count, label => label + ":00"]
        };

        Object.keys(peaks).forEach(name => {
            const target = page.querySelector('[data-peak="' + name + '"]');
            const [series, format, labelOf] = peaks[name];
            const peak = peakIndex(series.values);
            if (target) {
                target.textContent = peak < 0 ? "" : "Peak " + labelOf(series.labels[peak]) + " · " + format(series.values[peak]);
            }
        });
    }

    function showSummary(summary) {
        const texts = {
            totalOrders: count(summary.totalOrders),
            revenue: money(summary.revenue),
            averageOrderValue: money(summary.averageOrderValue),
            averagePrepMinutes: minutes(summary.averagePrepMinutes),
            cancellationRate: percent(summary.cancellationRate)
        };

        Object.keys(texts).forEach(key => {
            const target = page.querySelector('[data-summary="' + key + '"]');
            if (target) {
                target.textContent = texts[key];
            }
        });
    }

    function rangeUrl(base, from, to) {
        const url = new URL(base, window.location.origin);
        url.searchParams.set("from", from);
        url.searchParams.set("to", to);
        return url.pathname + url.search;
    }

    function showRange(from, to) {
        fromInput.value = from;
        toInput.value = to;
        periodText.textContent = from + " to " + to + " · " + dayCount(from, to);

        page.querySelectorAll("[data-export]").forEach(link => {
            link.href = rangeUrl(link.dataset.export === "pdf" ? settings.pdfUrl : settings.excelUrl, from, to);
        });

        page.querySelectorAll("[data-period-from]").forEach(chip => {
            const selected = chip.dataset.periodFrom === from && chip.dataset.periodTo === to;
            if (selected) {
                chip.setAttribute("aria-current", "page");
            } else {
                chip.removeAttribute("aria-current");
            }
        });

        window.history.replaceState(null, "", rangeUrl(window.location.pathname, from, to));
    }

    async function load(from, to) {
        if (pending) {
            pending.abort();
        }

        const request = new AbortController();
        pending = request;
        chartArea.setAttribute("aria-busy", "true");

        try {
            const response = await fetch(rangeUrl(settings.dataUrl, from, to), {
                headers: { Accept: "application/json" },
                signal: request.signal
            });
            if (!response.ok) {
                throw new Error("Report data request failed with " + response.status);
            }

            const data = await response.json();
            errorBox.hidden = true;
            showRange(data.from, data.to);
            showSummary(data.summary);
            showPeaks(data);
            drawCharts(data);
        } catch (error) {
            if (error.name !== "AbortError") {
                errorBox.hidden = false;
                console.error(error);
            }
        } finally {
            if (pending === request) {
                pending = null;
                chartArea.removeAttribute("aria-busy");
            }
        }
    }

    form.addEventListener("submit", event => {
        event.preventDefault();
        if (form.reportValidity()) {
            load(fromInput.value, toInput.value);
        }
    });

    page.querySelectorAll("[data-period-from]").forEach(chip => {
        chip.addEventListener("click", event => {
            event.preventDefault();
            load(chip.dataset.periodFrom, chip.dataset.periodTo);
        });
    });

    load(fromInput.value, toInput.value);
})();
