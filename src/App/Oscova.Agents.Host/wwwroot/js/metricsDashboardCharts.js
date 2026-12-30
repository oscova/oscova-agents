const charts = [];

export function renderMetricsDashboardCharts(payload) {
    renderChart("metrics-usage-chart", buildUsageOptions(payload));
    renderChart("metrics-token-mix-chart", buildTokenMixOptions(payload));
    renderChart("metrics-distribution-chart", buildDistributionOptions(payload));
}

export function disposeMetricsDashboardCharts() {
    for (const chart of charts) {
        try {
            chart.destroy();
        } catch {
            // ApexCharts may already have detached during Blazor disposal.
        }
    }

    charts.length = 0;
}

function renderChart(elementId, options) {
    // The user can leave the page while the call is on its way.
    const element = document.getElementById(elementId);
    if (!element) {
        return;
    }

    const chart = new ApexCharts(element, options);
    charts.push(chart);
    chart.render();
}

function buildUsageOptions(payload) {
    return withBaseOptions({
        chart: {
            type: "line",
            height: 320,
            toolbar: { show: false },
            background: "transparent"
        },
        series: [
            {
                name: payload.tokenMix[0].name,
                data: payload.inputTokens
            },
            {
                name: payload.tokenMix[1].name,
                data: payload.outputTokens
            },
            {
                name: payload.egressName,
                data: payload.egress
            }
        ],
        stroke: {
            curve: "smooth",
            width: 3
        },
        xaxis: { categories: payload.labels },
        yaxis: [
            // Input and output share the left scale so their heights compare directly.
            { min: 0, seriesName: [payload.tokenMix[0].name, payload.tokenMix[1].name] },
            { min: 0, opposite: true }
        ],
        markers: { size: 0 },
        tooltip: { shared: true },
        colors: ["#167bff", "#6c74f8", "#4caf50"]
    });
}

function buildTokenMixOptions(payload) {
    return withBaseOptions({
        chart: {
            type: "donut",
            height: 280,
            parentHeightOffset: 0,
            toolbar: { show: false },
            background: "transparent"
        },
        series: payload.tokenMix.map((item) => item.value),
        labels: payload.tokenMix.map((item) => item.name),
        legend: {
            position: "top",
            horizontalAlign: "left"
        },
        grid: {
            padding: {
                top: 0,
                right: 0,
                bottom: 18,
                left: 0
            }
        },
        plotOptions: {
            pie: {
                customScale: 0.76,
                offsetY: -6,
                donut: {
                    size: "64%",
                    labels: {
                        show: true,
                        value: { formatter: (value) => formatWholeNumber(value) },
                        total: {
                            show: true,
                            label: payload.tokenMixTotal,
                            formatter: (chart) => formatWholeNumber(chart.globals.seriesTotals.reduce((sum, value) => sum + value, 0))
                        }
                    }
                }
            }
        },
        colors: ["#167bff", "#6c74f8"]
    });
}

function buildDistributionOptions(payload) {
    return withBaseOptions({
        chart: {
            type: "bar",
            height: 260,
            toolbar: { show: false },
            background: "transparent"
        },
        series: [
            {
                name: payload.distributionTitle,
                data: payload.distribution.map((item) => item.value)
            }
        ],
        xaxis: {
            categories: payload.distribution.map((item) => item.name),
            labels: {
                formatter: (value) => formatCompactNumber(value)
            }
        },
        yaxis: {
            labels: {
                maxWidth: 140
            }
        },
        tooltip: {
            y: {
                formatter: (value) => formatWholeNumber(value)
            }
        },
        legend: { show: false },
        plotOptions: {
            bar: {
                horizontal: true,
                borderRadius: 5,
                barHeight: "48%"
            }
        },
        colors: ["#167bff"]
    });
}

function withBaseOptions(options) {
    const baseGrid = {
        borderColor: "rgba(148, 163, 184, 0.2)",
        strokeDashArray: 4
    };

    return {
        ...options,
        dataLabels: { enabled: false },
        grid: {
            ...baseGrid,
            ...(options.grid ?? {})
        },
        legend: options.legend ?? {
            position: "top",
            horizontalAlign: "left",
            // Keep one row in series order when series share an axis.
            clusterGroupedSeries: false,
            markers: { radius: 6 }
        },
        noData: {
            text: ""
        }
    };
}

function toNumber(value) {
    const number = Number(value);
    return Number.isFinite(number) ? Math.max(0, number) : 0;
}

function formatCompactNumber(value) {
    const number = toNumber(value);
    if (number >= 1000000) {
        return `${Math.round(number / 100000) / 10}M`;
    }

    if (number >= 1000) {
        return `${Math.round(number / 100) / 10}K`;
    }

    return formatWholeNumber(number);
}

function formatWholeNumber(value) {
    return Math.round(toNumber(value)).toLocaleString();
}
