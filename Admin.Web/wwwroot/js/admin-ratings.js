(() => {
    "use strict";

    const canvas = document.getElementById("rt-chart");
    if (!canvas || !window.Chart) {
        return;
    }

    const labels = JSON.parse(canvas.dataset.labels || "[]");
    const counts = JSON.parse(canvas.dataset.counts || "[]");
    const styles = getComputedStyle(document.documentElement);
    const token = name => styles.getPropertyValue(name).trim();
    const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;

    new window.Chart(canvas, {
        type: "bar",
        data: {
            labels,
            datasets: [{
                data: counts,
                backgroundColor: token("--peel"),
                hoverBackgroundColor: token("--peel-hover"),
                borderRadius: 6,
                borderSkipped: false,
                maxBarThickness: 18
            }]
        },
        options: {
            indexAxis: "y",
            responsive: true,
            maintainAspectRatio: false,
            animation: reduceMotion ? false : { duration: 400 },
            plugins: {
                legend: { display: false },
                tooltip: {
                    displayColors: false,
                    callbacks: {
                        label: item => item.parsed.x === 1 ? "1 rating" : `${item.parsed.x} ratings`
                    }
                }
            },
            scales: {
                x: {
                    beginAtZero: true,
                    ticks: { precision: 0, color: token("--ash"), font: { family: token("--mono") } },
                    grid: { color: token("--well") },
                    border: { display: false }
                },
                y: {
                    ticks: { color: token("--char"), font: { family: token("--mono"), weight: "bold" } },
                    grid: { display: false },
                    border: { display: false }
                }
            }
        }
    });
})();
