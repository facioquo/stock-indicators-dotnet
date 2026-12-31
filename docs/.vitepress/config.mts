import path from "path";
import { fileURLToPath } from "url";
import { defineConfig, type DefaultTheme, type HeadConfig } from "vitepress";
import llmstxt, { copyOrDownloadAsMarkdownButtons } from "vitepress-plugin-llms";
import {
  AGENT_DETAILS,
  identityBlock,
  readBuildInfo,
  SITE_URL,
  writeAgentArtifacts
} from "./agent-artifacts.ts";
import { pageRoute } from "./routes.ts";
import { styleContainers } from "./style-containers.ts";
import {
  INDICATOR_STYLE_DEFAULT,
  INDICATOR_STYLE_KEY,
  INDICATOR_STYLES
} from "./theme/indicator-style-keys.ts";

const __dirname = path.dirname(fileURLToPath(import.meta.url));

function createLlmsSidebar(
  configSidebar: DefaultTheme.Sidebar | undefined
): DefaultTheme.SidebarItem[] {
  const sections = Array.isArray(configSidebar)
    ? configSidebar
    : Object.values(configSidebar ?? {}).flat();
  const seenLinks = new Set<string>();

  const deduplicate = (item: DefaultTheme.SidebarItem): DefaultTheme.SidebarItem | undefined => {
    const link = item.link?.split("#", 1)[0]?.replace(/\/$/, "");
    const hasNewLink = link !== undefined && !link.startsWith("http") && !seenLinks.has(link);

    if (hasNewLink) seenLinks.add(link);
    const items = item.items
      ?.map(deduplicate)
      .filter((child): child is DefaultTheme.SidebarItem => child !== undefined);
    if (!hasNewLink && items?.length) {
      const { link: _link, ...group } = item;
      return { ...group, items };
    }
    if (!hasNewLink) return undefined;

    return items ? { ...item, items } : item;
  };

  return sections
    .map(deduplicate)
    .filter((item): item is DefaultTheme.SidebarItem => item !== undefined);
}

// Analytics must be explicitly enabled for production builds by
// setting `ANALYTICS_ENABLED=true` (opt-in). This fails safely off.
const analyticsEnabled = process.env.ANALYTICS_ENABLED === "true";

// Build timestamp and commit, stamped into the agent-facing Markdown output.
const buildInfo = readBuildInfo();

// Google Analytics (gtag) head entries — injected only when analyticsEnabled is true.
const googleAnalytics: HeadConfig[] = [
  ["script", { async: "", src: "https://www.googletagmanager.com/gtag/js?id=G-7602GXEZ0R" }],
  [
    "script",
    {},
    `window.dataLayer = window.dataLayer || [];
function gtag(){dataLayer.push(arguments);}
gtag('js', new Date());
gtag('config', 'G-7602GXEZ0R', { cookie_flags: 'SameSite=Lax; Secure' });`
  ]
];

// Single source for the default theme: feeds both `appearance` below and the
// early dark-mode script, so they can't drift apart.
const APPEARANCE_FALLBACK = "dark";
const APPEARANCE_KEY = "vitepress-theme-appearance";

// Shared top-level navigation — referenced once and reused in every sidebar context
const siteNav = {
  text: "Documentation",
  collapsed: true,
  items: [
    { text: "Getting started", link: "/guide/getting-started" },
    { text: "Guide", link: "/guide/" },
    { text: "Indicators", link: "/indicators" },
    { text: "Utilities", link: "/utilities/" },
    { text: "Migration (v2→v3)", link: "/migration/v3" },
    { text: "Contributing", link: "/contributing" },
    { text: "About", link: "/about" }
  ]
};

// Guide sidebar; the stream hub sub-pages are listed only within that section
function guideSidebar(withStreamPages: boolean): DefaultTheme.SidebarItem[] {
  return [
    siteNav,
    {
      text: "Guide",
      items: [
        { text: "Overview", link: "/guide/" },
        {
          text: "Getting started",
          link: "/guide/getting-started",
          items: [
            { text: "Agent setup", link: "/guide/agent-setup" },
            { text: "Guidance MCP server", link: "/guide/guidance-server" }
          ]
        },
        {
          text: "Indicator styles",
          items: [
            { text: "Styles overview", link: "/guide/styles" },
            { text: "Batch (Series)", link: "/guide/styles/batch" },
            { text: "Buffer lists", link: "/guide/styles/buffer" },
            {
              text: "Stream hubs",
              link: "/guide/styles/stream",
              ...(withStreamPages && {
                items: [
                  { text: "Threading and live feeds", link: "/guide/styles/stream/threading" },
                  { text: "Corrections and memory", link: "/guide/styles/stream/corrections" },
                  {
                    text: 'Persist and restore state <span class="VPBadge warning">experimental</span>',
                    link: "/guide/styles/stream/persistence"
                  }
                ]
              })
            }
          ]
        },
        { text: "Chaining", link: "/guide/chaining" },
        { text: "Custom indicators", link: "/guide/customization" },
        { text: "Custom observers", link: "/guide/custom-observers" }
      ]
    }
  ];
}

// https://vitepress.dev/reference/site-config
export default defineConfig({
  title: "stock indicators",
  titleTemplate: "Stock Indicators for .NET",
  description: "Transform price quotes into trading insights.",

  // Default to dark theme (toggle still available)
  appearance: APPEARANCE_FALLBACK,

  sitemap: {
    hostname: SITE_URL
  },

  head: [
    ["link", { rel: "icon", href: "/favicon.ico" }],
    ["link", { rel: "icon", type: "image/svg+xml", href: "/favicon.svg" }],
    [
      "link",
      { rel: "apple-touch-icon", sizes: "180x180", href: "/assets/icons/apple-touch-icon.png" }
    ],
    [
      "link",
      { rel: "icon", type: "image/png", sizes: "32x32", href: "/assets/icons/favicon-32x32.png" }
    ],
    [
      "link",
      { rel: "icon", type: "image/png", sizes: "16x16", href: "/assets/icons/favicon-16x16.png" }
    ],
    ["link", { rel: "manifest", href: "/assets/manifest.json" }],
    ["meta", { name: "theme-color", content: "#1b1b1f" }],

    // Paint the first frame dark (#2169). The browser's navigation canvas is
    // drawn before the external stylesheet loads; without these it defaults to
    // white, flashing light for dark-theme (default) visitors. Both apply at
    // parse time, ahead of CSS. Light theme instead takes the brief dark flash
    // by design; custom.scss restores light backgrounds via more-specific
    // selectors once the real CSS arrives.
    // The inline fallback keeps the first frame dark, and `--vp-c-bg` is used
    // once VitePress's theme CSS has loaded so the value stays aligned with the
    // site's dark theme token. tests/theme-flash.spec.ts cross-checks it
    // against the body background at runtime.
    ["meta", { name: "color-scheme", content: "dark" }],
    ["style", {}, "html, body { background-color: var(--vp-c-bg, #1b1b1f); }"],

    // Duplicates VitePress's own dark-mode script (#2169): Cloudflare Rocket
    // Loader rewrites every <script> tag's type on this zone and re-inserts
    // it after the page renders, so the deployed site's `.dark` class — and
    // everything gated on it, not just the canvas above — arrives late.
    // `data-cfasync="false"` is Rocket Loader's documented opt-out; only this
    // copy carries it, so it alone still runs at parse time.
    [
      "script",
      { id: "check-dark-mode-early", "data-cfasync": "false" },
      `;(() => {
        const preference = localStorage.getItem('${APPEARANCE_KEY}') || '${APPEARANCE_FALLBACK}'
        const prefersDark = window.matchMedia('(prefers-color-scheme: dark)').matches
        if (!preference || preference === 'auto' ? prefersDark : preference === 'dark')
          document.documentElement.classList.add('dark')
      })()`
    ],
    // Applies the reader's saved indicator style (Series, Buffer, or Stream)
    // before first paint, so `custom.scss` hides the other styles' content
    // with no flash. Same Rocket Loader opt-out as the dark-mode script above.
    [
      "script",
      { id: "check-indicator-style-early", "data-cfasync": "false" },
      `;(() => {
        let style
        try { style = localStorage.getItem('${INDICATOR_STYLE_KEY}') } catch {}
        document.documentElement.dataset.indicatorStyle =
          ${JSON.stringify(INDICATOR_STYLES)}.includes(style) ? style : '${INDICATOR_STYLE_DEFAULT}'
      })()`
    ],
    ["meta", { property: "og:type", content: "website" }],
    ["meta", { property: "og:image", content: `${SITE_URL}/assets/social-banner.png` }],
    ["meta", { name: "twitter:card", content: "summary" }],
    ["meta", { name: "twitter:site", content: "@daveskender" }],

    // Google Analytics (gtag) — injected only when analytics are enabled.
    ...(analyticsEnabled ? googleAnalytics : [])
  ],

  themeConfig: {
    // https://vitepress.dev/reference/default-theme-config
    logo: {
      src: "/favicon.svg",
      alt: "Stock Indicators for .NET"
    },

    nav: [
      {
        text: "Guide",
        items: [
          { text: "Overview", link: "/guide/" },
          { text: "Getting started", link: "/guide/getting-started" },
          {
            text: "Indicator styles",
            items: [
              { text: "Styles overview", link: "/guide/styles" },
              { text: "Batch (Series)", link: "/guide/styles/batch" },
              { text: "Buffer lists", link: "/guide/styles/buffer" },
              { text: "Stream hubs", link: "/guide/styles/stream" }
            ]
          },
          { text: "Chaining", link: "/guide/chaining" },
          { text: "Custom indicators", link: "/guide/customization" },
          { text: "Custom observers", link: "/guide/custom-observers" }
        ]
      },
      { text: "Indicators", link: "/indicators", activeMatch: "^/indicators" },
      { text: "Utilities", link: "/utilities/", activeMatch: "^/utilities" },
      {
        text: "AI tools",
        items: [
          { text: "Agent setup", link: "/guide/agent-setup" },
          { text: "Guidance MCP server", link: "/guide/guidance-server" },
          { text: "Docs index (LLMs)", link: "/llms.txt" },
          { text: "Complete docs (LLMs)", link: "/llms-full.txt" }
        ]
      },
      {
        text: "More",
        items: [
          { text: "Migration (v2→v3)", link: "/migration/v3" },
          { text: "Legacy docs (v2)", link: "https://v2.dotnet.stockindicators.dev" },
          { text: "Contributing", link: "/contributing" },
          { text: "About", link: "/about" }
        ]
      }
    ],

    sidebar: {
      // listed before '/guide/' so llms.txt includes the stream hub sub-pages
      "/guide/styles/stream": guideSidebar(true),
      "/guide/": guideSidebar(false),
      "/utilities": [
        siteNav,
        {
          text: "Utilities",
          items: [
            { text: "Overview", link: "/utilities/" },
            {
              text: "Bar utilities",
              link: "/utilities/bars",
              collapsed: true,
              items: [
                { text: "Use alternate price", link: "/utilities/bars#use-alternate-price" },
                { text: "Sort price bars", link: "/utilities/bars#sort-bars" },
                { text: "Validate bar history", link: "/utilities/bars#validate-bar-history" },
                { text: "Resize bar history", link: "/utilities/bars#resize-bar-history" },
                {
                  text: "Streaming aggregator hubs",
                  link: "/utilities/bars#streaming-aggregator-hubs"
                },
                {
                  text: "Extended candle properties",
                  link: "/utilities/bars#extended-candle-properties"
                }
              ]
            },
            {
              text: "Result utilities",
              link: "/utilities/results",
              collapsed: true,
              items: [
                {
                  text: "Trim results",
                  link: "/utilities/results#trim-results",
                  items: [
                    {
                      text: "Remove warmup periods",
                      link: "/utilities/results#remove-warmup-periods"
                    },
                    { text: "Condense", link: "/utilities/results#condense" }
                  ]
                },
                {
                  text: "Find and sort",
                  link: "/utilities/results#find-and-sort",
                  items: [
                    { text: "Find by date", link: "/utilities/results#find-by-date" },
                    { text: "Sort results", link: "/utilities/results#sort-results" }
                  ]
                },
                {
                  text: "Export to CSV, JSON, or console",
                  link: "/utilities/results#export-to-csv-json-or-console"
                }
              ]
            },
            {
              text: "Additional utilities",
              link: "/utilities/helpers",
              collapsed: true,
              items: [
                { text: "Numerical methods", link: "/utilities/helpers#numerical-methods" },
                { text: "NullMath", link: "/utilities/helpers#nullmath" },
                { text: "DeMath", link: "/utilities/helpers#demath" }
              ]
            },
            { text: "Indicator catalog", link: "/utilities/catalog" }
          ]
        }
      ],
      "/examples": [
        siteNav,
        {
          text: "Examples",
          items: [
            { text: "Example usage code", link: "/examples/" },
            { text: "Custom chart (bring your own data)", link: "/examples/custom-chart" }
          ]
        }
      ],
      "/migration/v3": [siteNav],
      "/contributing": [siteNav],
      "/about": [siteNav],
      "/indicators": [
        siteNav,
        {
          text: "Price trends",
          link: "/indicators/price-trends",
          collapsed: true,
          items: [
            { text: "Average Directional Index (ADX / DMI)", link: "/indicators/adx" },
            { text: "Aroon", link: "/indicators/aroon" },
            { text: "ATR Trailing Stop", link: "/indicators/atr-stop" },
            { text: "Elder-ray Index", link: "/indicators/elder-ray" },
            { text: "Ichimoku Cloud", link: "/indicators/ichimoku" },
            { text: "Moving Average Convergence / Divergence", link: "/indicators/macd" },
            { text: "Pivot Points", link: "/indicators/pivot-points" },
            { text: "Rate of Change with Bands", link: "/indicators/roc-wb" },
            { text: "Rolling Pivot Points", link: "/indicators/rolling-pivots" },
            { text: "SuperTrend", link: "/indicators/super-trend" },
            { text: "Vortex Indicator", link: "/indicators/vortex" },
            { text: "Williams Alligator", link: "/indicators/alligator" }
          ]
        },
        {
          text: "Price channels",
          link: "/indicators/price-channels",
          collapsed: true,
          items: [
            { text: "Bollinger Bands®", link: "/indicators/bollinger-bands" },
            { text: "Donchian Channels (Price Channels)", link: "/indicators/donchian" },
            { text: "Fractal Chaos Bands", link: "/indicators/fcb" },
            { text: "Keltner Channels", link: "/indicators/keltner" },
            { text: "Moving Average Envelopes", link: "/indicators/ma-envelopes" },
            { text: "Pivot Points", link: "/indicators/pivot-points" },
            { text: "Rolling Pivot Points", link: "/indicators/rolling-pivots" },
            { text: "STARC Bands", link: "/indicators/starc-bands" },
            { text: "Standard Deviation Channels", link: "/indicators/std-dev-channels" }
          ]
        },
        {
          text: "Oscillators",
          link: "/indicators/oscillators",
          collapsed: true,
          items: [
            { text: "Awesome Oscillator", link: "/indicators/awesome" },
            { text: "Chande Momentum Oscillator", link: "/indicators/cmo" },
            { text: "Commodity Channel Index", link: "/indicators/cci" },
            { text: "ConnorsRSI", link: "/indicators/connors-rsi" },
            { text: "Detrended Price Oscillator", link: "/indicators/dpo" },
            { text: "Gator Oscillator", link: "/indicators/gator" },
            { text: "Price Momentum Oscillator", link: "/indicators/pmo" },
            { text: "Relative Strength Index", link: "/indicators/rsi" },
            { text: "Schaff Trend Cycle", link: "/indicators/stc" },
            { text: "Stochastic Momentum Index", link: "/indicators/smi" },
            { text: "Stochastic Oscillator (KDJ)", link: "/indicators/stoch" },
            { text: "Stochastic RSI", link: "/indicators/stoch-rsi" },
            { text: "Triple EMA Oscillator (TRIX)", link: "/indicators/trix" },
            { text: "True Strength Index", link: "/indicators/tsi" },
            { text: "Ultimate Oscillator", link: "/indicators/ultimate" },
            { text: "Williams %R", link: "/indicators/williams-r" }
          ]
        },
        {
          text: "Stop and reverse",
          link: "/indicators/stop-and-reverse",
          collapsed: true,
          items: [
            { text: "ATR Trailing Stop", link: "/indicators/atr-stop" },
            { text: "Chandelier Exit", link: "/indicators/chandelier" },
            { text: "Parabolic SAR", link: "/indicators/parabolic-sar" },
            { text: "SuperTrend", link: "/indicators/super-trend" },
            { text: "Volatility Stop", link: "/indicators/volatility-stop" }
          ]
        },
        {
          text: "Candlestick patterns",
          link: "/indicators/candlestick-patterns",
          collapsed: true,
          items: [
            { text: "Doji", link: "/indicators/doji" },
            { text: "Hammer", link: "/indicators/hammer" },
            { text: "Inverted Hammer", link: "/indicators/inverted-hammer" },
            { text: "Marubozu", link: "/indicators/marubozu" },
            {
              // No `collapsed` key: these entries show whenever the parent group is open
              text: "Other price patterns",
              items: [
                { text: "Pivots", link: "/indicators/pivots" },
                { text: "Williams Fractal", link: "/indicators/fractal" }
              ]
            }
          ]
        },
        {
          text: "Volume-based",
          link: "/indicators/volume-based",
          collapsed: true,
          items: [
            { text: "Accumulation Distribution Line", link: "/indicators/adl" },
            { text: "Chaikin Money Flow", link: "/indicators/cmf" },
            { text: "Chaikin Oscillator", link: "/indicators/chaikin-osc" },
            { text: "Force Index", link: "/indicators/force-index" },
            { text: "Klinger Volume Oscillator", link: "/indicators/kvo" },
            { text: "Money Flow Index", link: "/indicators/mfi" },
            { text: "On-Balance Volume", link: "/indicators/obv" },
            { text: "Percentage Volume Oscillator", link: "/indicators/pvo" },
            { text: "Volume Weighted Average Price", link: "/indicators/vwap" },
            { text: "Volume Weighted Moving Average", link: "/indicators/vwma" }
          ]
        },
        {
          text: "Moving averages",
          link: "/indicators/moving-averages",
          collapsed: true,
          items: [
            { text: "Arnaud Legoux Moving Average", link: "/indicators/alma" },
            { text: "Double Exponential Moving Average", link: "/indicators/dema" },
            { text: "Endpoint Moving Average (LSMA)", link: "/indicators/epma" },
            { text: "Exponential Moving Average", link: "/indicators/ema" },
            { text: "Hilbert Transform Instantaneous Trendline", link: "/indicators/ht-trendline" },
            { text: "Hull Moving Average", link: "/indicators/hma" },
            { text: "Kaufman's Adaptive Moving Average", link: "/indicators/kama" },
            { text: "MESA Adaptive Moving Average", link: "/indicators/mama" },
            { text: "McGinley Dynamic", link: "/indicators/dynamic" },
            { text: "Simple Moving Average", link: "/indicators/sma" },
            { text: "Smoothed Moving Average (MMA, RMA)", link: "/indicators/smma" },
            { text: "Tillson T3 Moving Average", link: "/indicators/t3" },
            { text: "Triple Exponential Moving Average", link: "/indicators/tema" },
            { text: "Volume Weighted Average Price", link: "/indicators/vwap" },
            { text: "Volume Weighted Moving Average", link: "/indicators/vwma" },
            { text: "Weighted Moving Average", link: "/indicators/wma" }
          ]
        },
        {
          text: "Price transforms",
          link: "/indicators/price-transforms",
          collapsed: true,
          items: [
            { text: "Basic price bar transforms", link: "/indicators/bar-part" },
            { text: "Ehlers Fisher Transform", link: "/indicators/fisher-transform" },
            { text: "Heikin Ashi", link: "/indicators/heikin-ashi" },
            { text: "IndyMath", link: "/indicators/indy-math" },
            { text: "Renko Charts", link: "/indicators/renko" },
            { text: "ZigZag", link: "/indicators/zig-zag" }
          ]
        },
        {
          text: "Price characteristics",
          link: "/indicators/price-characteristics",
          collapsed: true,
          items: [
            { text: "Average True Range and Normalized ATR", link: "/indicators/atr" },
            { text: "Balance of Power", link: "/indicators/bop" },
            { text: "Bull and Bear Power", link: "/indicators/elder-ray" },
            { text: "Choppiness Index", link: "/indicators/chop" },
            { text: "Dominant Cycle Periods", link: "/indicators/ht-trendline" },
            { text: "Hurst Exponent and Rescaled Range", link: "/indicators/hurst" },
            { text: "Price Momentum Oscillator (PMO)", link: "/indicators/pmo" },
            { text: "Price Relative Strength (PRS)", link: "/indicators/prs" },
            { text: "Rate of Change (ROC) and Momentum (MO)", link: "/indicators/roc" },
            { text: "Rate of Change with Bands", link: "/indicators/roc-wb" },
            { text: "True Range (TR)", link: "/indicators/tr" },
            { text: "True Strength Index (TSI)", link: "/indicators/tsi" },
            { text: "Ulcer Index (UI)", link: "/indicators/ulcer-index" },
            {
              text: "Numerical analysis",
              link: "/indicators/numerical-analysis",
              collapsed: false,
              items: [
                { text: "Beta coefficient", link: "/indicators/beta" },
                {
                  text: "Correlation coefficient and R-squared (R²)",
                  link: "/indicators/correlation"
                },
                { text: "Slope and linear regression", link: "/indicators/slope" },
                { text: "SMA analysis (MAD, MAPE, MSE)", link: "/indicators/sma-analysis" },
                {
                  text: "Standard deviation, Z-score, and volatility (HV)",
                  link: "/indicators/std-dev"
                }
              ]
            }
          ]
        }
      ]
    },

    // Shown only on pages without a sidebar (home and hub pages)
    footer: {
      message:
        'Released under the <a href="https://opensource.org/licenses/Apache-2.0">Apache 2.0 License</a>.'
    },

    socialLinks: [{ icon: "github", link: "https://github.com/facioquo/stock-indicators-dotnet" }],

    search: {
      provider: "local",
      options: {
        miniSearch: {
          // VitePress sends these functions to the client as source text, so
          // they cannot reference anything outside their own body.
          options: {
            // Leaves common words out of body text, so the index chunk stays small; titles keep every word
            processTerm: (term: string, field?: string) => {
              const word = term.toLowerCase();
              const common =
                /^(?:an?|and|are|as|at|be|been|but|by|can|do|does|from|for|has|have|if|in|into|is|it|its|itself|of|on|or|that|the|their|then|there|these|they|this|to|was|when|which|will|with|you|your)$/;
              return field === "text" && common.test(word) ? null : word;
            }
          },
          searchOptions: {
            // Queries keep every word: "for" is also a prefix of "force"
            processTerm: (term: string) => term.toLowerCase(),
            // Replaces the default boost object whole, so the defaults are restated
            boost: { title: 4, text: 2, titles: 2 },
            // A page's H1 entry (no parent headings) outranks its section fragments
            boostDocument: (_id: string, _term: string, fields?: Record<string, unknown>) =>
              Array.isArray(fields?.titles) && fields.titles.length === 0 ? 3 : 1
          }
        }
      }
    },

    editLink: {
      pattern: "https://github.com/facioquo/stock-indicators-dotnet/edit/main/docs/:path",
      text: "Edit this page on GitHub"
    }
  },

  // Page-specific canonical and Open Graph metadata, so legacy, alternate-case,
  // and redirected routes all resolve to one authoritative URL. Added through
  // frontmatter `head` because vitepress-plugin-llms wraps `transformHead`.
  transformPageData(pageData, { siteConfig }) {
    if (pageData.isNotFound) return;
    const url = `${SITE_URL}${pageRoute(pageData.relativePath)}`;
    const head: HeadConfig[] = [
      // html-proofer would otherwise test production rather than this build
      ["link", { rel: "canonical", href: url, "data-proofer-ignore": "" }],
      ["meta", { property: "og:url", content: url }],
      ["meta", { property: "og:title", content: pageData.title || "Stock Indicators for .NET" }],
      [
        "meta",
        { property: "og:description", content: pageData.description || siteConfig.site.description }
      ]
    ];
    const pageHead = pageData.frontmatter.head as HeadConfig[] | undefined;
    pageData.frontmatter.head = [...(pageHead ?? []), ...head];
  },

  buildEnd(siteConfig) {
    const sourcePages = siteConfig.pages.map((page) => siteConfig.rewrites.map[page] ?? page);
    writeAgentArtifacts(siteConfig.outDir, sourcePages, buildInfo);
  },

  cleanUrls: true,

  // Git commit time per page, for the sitemap's <lastmod>; custom.scss hides
  // it on the page. CI checks out full history for it.
  lastUpdated: true,

  // Source-file rewrites (build-time path remaps).
  // Legacy URL → page redirects live in .vitepress/public/_redirects.
  rewrites: {
    // Case-sensitivity fix: serve CONTRIBUTING.md at /contributing
    "CONTRIBUTING.md": "contributing.md"
  },

  markdown: {
    // ```prompt fences are copy-paste agent prompts; render as plain text
    languageAlias: { prompt: "txt" },
    config(md) {
      md.use(copyOrDownloadAsMarkdownButtons, { showDownload: false });

      // ::: series / ::: buffer / ::: stream blocks; see style-containers.ts
      md.use(styleContainers);

      // name the copy control for what it copies; custom.scss shows it as a labelled button
      const fence = md.renderer.rules.fence;
      if (!fence) throw new Error("markdown-it has no fence renderer to wrap");
      md.renderer.rules.fence = (...args) => {
        const html = fence(...args);
        return args[0][args[1]]?.info.trim() === "prompt"
          ? html.replace('title="Copy code"', 'title="Copy prompt" aria-label="Copy prompt"')
          : html;
      };
    }
  },

  vite: {
    plugins: [
      llmstxt({
        customLLMsTxtTemplate: [
          "# {title}",
          "{description}",
          "{details}",
          "## Library identity",
          "{identity}",
          "## Table of Contents",
          "{toc}"
        ].join("\n\n"),
        customTemplateVariables: {
          title: "Stock Indicators for .NET",
          details: AGENT_DETAILS,
          identity: identityBlock(buildInfo)
        },
        sidebar: createLlmsSidebar
      })
    ],
    publicDir: path.resolve(__dirname, "public"),
    server: {
      fs: {
        allow: [".."]
      },
      proxy: {
        // Proxy chart API calls to avoid CORS in local development.
        // The browser calls /chart-api-proxy/* and Vite forwards server-side.
        "/chart-api-proxy": {
          target: "https://charts-api.stockindicators.dev",
          changeOrigin: true,
          rewrite: (path) => path.replace(/^\/chart-api-proxy/, "")
        }
      }
    },
    optimizeDeps: {
      // The theme imports these, but Vite's startup scan only covers pages, so
      // it would otherwise discover them on the first request and re-optimize
      // mid-load, failing that page's dynamic import (it renders as a 404).
      include: ["@facioquo/indy-charts", "@facioquo/indy-charts/vue"]
    },
    ssr: {
      // `@facioquo/indy-charts` and its bundled deps must execute in the server
      // bundle (rather than via dynamic import) so VitePress SSG can build pages
      // that mount <StockIndicatorChart> behind <ClientOnly>.
      noExternal: ["@facioquo/indy-charts", "chartjs-plugin-annotation", "chart.js"]
    },
    build: {
      // Above Vite's default for the local search index, which loads only when search opens
      chunkSizeWarningLimit: 600
    }
  },

  // Keep non-page sources and local artifacts out of the build
  srcExclude: [
    ".offline/**",
    ".vs/**",
    "assets/**",
    "examples/Backtest/**",
    "examples/ConsoleApp/**",
    "examples/CustomIndicatorsUsage/**",
    "examples/UseQuoteApi/**",
    "examples/LiveSignals/**",
    "examples/**/*.{sln,csproj,cs,json,png,zip,editorconfig}",
    "shared/**",
    "tests/**",
    "playwright-report/**",
    "README.md",
    "AGENTS.md",
    "PRINCIPLES.md"
  ]
});
