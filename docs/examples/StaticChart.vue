<script setup lang="ts">
import { ref, watch, onMounted, onBeforeUnmount } from "vue";
import { useData } from "vitepress";

import { OverlayChart, loadStaticQuotes, setupIndyCharts, type Bar } from "@facioquo/indy-charts";

import type { ChartDataset, ScatterDataPoint } from "chart.js";

import { SAMPLE_QUOTES } from "./sample-quotes";

const quotes = loadStaticQuotes(SAMPLE_QUOTES);

const { isDark } = useData();
const canvasEl = ref<HTMLCanvasElement | null>(null);
let overlayChart: OverlayChart | null = null;

function computeEma(closes: number[], period: number): number[] {
  if (!Number.isInteger(period) || period <= 0) {
    throw new Error(`EMA period must be a positive integer, got ${String(period)}`);
  }
  const k = 2 / (period + 1);
  const result = closes.map(() => NaN);
  if (closes.length < period) return result;

  let ema = closes.slice(0, period).reduce((sum, close) => sum + close, 0) / period;
  result[period - 1] = ema;

  for (let i = period; i < closes.length; i++) {
    ema = (closes[i] ?? NaN) * k + ema * (1 - k);
    result[i] = ema;
  }
  return result;
}

function buildEmaDataset(quotes: Bar[], period: number): ChartDataset<"line", ScatterDataPoint[]> {
  const ema = computeEma(
    quotes.map((q) => q.close),
    period
  );
  return {
    type: "line",
    label: `EMA(${String(period)})`,
    data: quotes.map((q, i) => ({ x: new Date(q.timestamp).valueOf(), y: ema[i] ?? NaN })),
    yAxisID: "y",
    borderColor: "#FFA726",
    backgroundColor: "#FFA726",
    borderWidth: 1.5,
    pointRadius: 0,
    fill: false,
    spanGaps: false,
    order: 0
  };
}

function renderChart(): void {
  if (!canvasEl.value) return;
  setupIndyCharts();
  // OverlayChart.destroy() releases the wrapper state and the underlying Chart.js instance.
  overlayChart?.destroy();
  overlayChart = new OverlayChart(canvasEl.value, {
    isDarkTheme: isDark.value,
    showTooltips: false
  });
  overlayChart.render(quotes);

  // Push an EMA(20) line onto the candlestick + volume chart.
  overlayChart.chart?.data.datasets.push(buildEmaDataset(quotes, 20));
  overlayChart.chart?.update("none");
}

watch(isDark, renderChart);

onMounted(renderChart);

onBeforeUnmount(() => {
  overlayChart?.destroy();
  overlayChart = null;
});
</script>

<template>
  <div class="static-chart-wrap">
    <canvas ref="canvasEl" />
  </div>
</template>

<style scoped>
.static-chart-wrap {
  position: relative;
  width: 100%;
  aspect-ratio: 2.5;
}

@media (width <= 880px) {
  .static-chart-wrap {
    aspect-ratio: 2;
  }
}
</style>
