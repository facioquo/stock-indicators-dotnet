<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from "vue";
import { useData } from "vitepress";

import {
  ChartManager,
  createApiClient,
  createDefaultSelection,
  loadStaticIndicatorData,
  setupIndyCharts,
  type IndicatorListing,
  type IndicatorSelection
} from "@facioquo/indy-charts";

import { DARK_SURFACE, LIGHT_SURFACE } from "../theme/chart-theme";
import { CHART_API_BASE_URL, CHART_API_RESILIENCE } from "../theme/chart-api";
import { LANDING_OVERLAY_SPECS } from "../theme/landing-overlays";

const BAR_COUNT = 250;
const { isDark } = useData();
const overlayCanvas = ref<HTMLCanvasElement | null>(null);
const phase = ref<"idle" | "loading" | "ready" | "error">("idle");
const errorMessage = ref("Unable to load chart preview.");
// The translucent backdrop for axis/annotation labels. Deliberately not
// `--vp-c-bg`: that is solid and would obscure the chart data behind the labels.
const chartBackground = computed(() => (isDark.value ? DARK_SURFACE : LIGHT_SURFACE));

let chartManager: ChartManager | null = null;
let resizeHandler: (() => void) | null = null;
let disposed = false;
let loadToken = 0;

// A function, not an inline test: TypeScript would otherwise keep its narrowing
// of these module variables across the awaits that let them change.
function isStale(token: number): boolean {
  return disposed || token !== loadToken;
}

function currentSettings() {
  return {
    isDarkTheme: isDark.value,
    showTooltips: false,
    background: chartBackground.value
  };
}

function destroyChart(): void {
  chartManager?.destroy();
  chartManager = null;
}

function updateTheme(): void {
  chartManager?.updateTheme(currentSettings());
}

function normalizeSelection(selection: IndicatorSelection, label: string): IndicatorSelection {
  selection.label = label;
  selection.results.forEach((result) => {
    result.label = label;
  });
  return selection;
}

function applySeriesColors(selection: IndicatorSelection, colors?: string[]): void {
  if (!colors?.length) return;
  selection.results.forEach((result, index) => {
    const color = colors[index];
    if (color) {
      result.color = color;
    }
  });
}

function findListing(listings: IndicatorListing[], uiid: string): IndicatorListing | undefined {
  return listings.find((listing) => listing.uiid.toLowerCase() === uiid.toLowerCase());
}

async function renderCharts(): Promise<void> {
  const token = ++loadToken;
  phase.value = "loading";
  errorMessage.value = "Unable to load chart preview.";
  destroyChart();

  try {
    const canvas = overlayCanvas.value;
    if (!canvas) {
      throw new Error("Overlay chart canvas is not available.");
    }

    setupIndyCharts();

    const client = createApiClient({ baseUrl: CHART_API_BASE_URL, ...CHART_API_RESILIENCE });
    const [quotes, listings] = await Promise.all([client.getQuotes(), client.getListings()]);
    if (isStale(token)) return;

    const manager = new ChartManager({ settings: currentSettings() });
    chartManager = manager;
    manager.initializeOverlay(canvas, quotes, BAR_COUNT);

    // Requested together so an API outage costs one retry window, not five.
    const overlays = await Promise.all(
      LANDING_OVERLAY_SPECS.map(async (spec) => {
        const listing = findListing(listings, spec.uiid);
        if (!listing) {
          throw new Error(`Indicator listing not found for uiid "${spec.uiid}".`);
        }

        const selection = normalizeSelection(
          createDefaultSelection(listing, spec.params, "landing-home-"),
          spec.label
        );
        applySeriesColors(selection, spec.colors);
        const data = loadStaticIndicatorData(await client.getSelectionData(selection, listing));
        return { selection, listing, data };
      })
    );
    if (isStale(token)) return;

    for (const { selection, listing, data } of overlays) {
      manager.processSelectionData(selection, listing, data);
      manager.displaySelection(selection, listing);
    }

    if (isStale(token)) return;
    phase.value = "ready";
    await Promise.resolve();
    manager.resize();
  } catch (error) {
    if (isStale(token)) return;
    destroyChart();
    phase.value = "error";
    errorMessage.value = error instanceof Error ? error.message : errorMessage.value;
  }
}

watch(isDark, updateTheme);

onMounted(() => {
  void renderCharts();

  resizeHandler = () => {
    chartManager?.resize();
  };
  window.addEventListener("resize", resizeHandler);
});

onBeforeUnmount(() => {
  disposed = true;
  loadToken += 1;
  if (resizeHandler) {
    window.removeEventListener("resize", resizeHandler);
    resizeHandler = null;
  }
  destroyChart();
});
</script>

<template>
  <section class="home-charts-stack" data-testid="landing-charts-root" :data-state="phase">
    <div class="indy-demo__canvas-wrap indy-demo__canvas-wrap--overlay">
      <canvas
        ref="overlayCanvas"
        class="indy-demo__canvas"
        data-testid="landing-charts-overlay-canvas"
      />
      <div
        v-if="phase === 'loading'"
        class="indy-demo__status indy-demo__status--loading home-charts-stack__status"
      >
        Loading chart preview...
      </div>
      <div
        v-else-if="phase === 'error'"
        class="indy-demo__status indy-demo__status--error home-charts-stack__status"
      >
        {{ errorMessage }}
      </div>
    </div>

    <StockIndicatorChart id="landing-macd" indicator="Macd" :bar-count="BAR_COUNT" />
    <StockIndicatorChart id="landing-stc" indicator="Stc" :bar-count="BAR_COUNT" />
  </section>
</template>

<style scoped>
/* Stretch the loading/error message across the canvas instead of sitting beneath it. */
.home-charts-stack__status {
  position: absolute;
  inset: 0;
  display: flex;
  align-items: center;
  justify-content: center;
  text-align: center;
}
</style>
