import { test, expect } from "@playwright/test";

/**
 * Guards against the light-theme flash on page load (#2169).
 *
 * The browser paints the navigation canvas before external stylesheets
 * arrive. The inline <style> + color-scheme meta injected in config.mts
 * must keep that first frame dark; custom.scss then restores light
 * backgrounds for visitors who explicitly chose the light theme.
 */

const DARK_CANVAS = "rgb(27, 27, 31)"; // #1b1b1f, matches theme-color meta
const LIGHT_CANVAS = "rgb(255, 255, 255)";

const APPEARANCE_KEY = "vitepress-theme-appearance";

test.describe("theme flash on load (#2169)", () => {
  test("canvas is dark before external stylesheets load", async ({ page }) => {
    // Hold back all external CSS so the pre-CSS window stays open long
    // enough to sample it deterministically.
    await page.route("**/*.css*", async (route) => {
      await new Promise((resolve) => setTimeout(resolve, 5_000));
      await route.continue();
    });

    await page.goto("/", { waitUntil: "commit" });

    // Wait for the head inline style to be parsed, then assert atomically
    // that the canvas is dark while no external stylesheet has landed yet.
    // The color-scheme meta is checked by DOM presence: it darkens UA
    // widgets (scrollbars, form controls) pre-CSS without changing the
    // computed `colorScheme` value, so presence is the only reliable probe.
    await expect
      .poll(
        () =>
          page.evaluate(() => ({
            bg: getComputedStyle(document.documentElement).backgroundColor,
            bodyBg: getComputedStyle(document.querySelector("body") ?? document.documentElement)
              .backgroundColor,
            externalCssLoaded: [...document.styleSheets].some((s) => s.href),
            hasColorSchemeMeta: !!document.querySelector(
              'meta[name="color-scheme"][content="dark"]'
            )
          })),
        { timeout: 3_000 }
      )
      .toEqual({
        bg: DARK_CANVAS,
        bodyBg: DARK_CANVAS,
        externalCssLoaded: false,
        hasColorSchemeMeta: true
      });
  });

  test("default (dark) theme stays dark after full load", async ({ page }) => {
    await page.goto("/", { waitUntil: "load" });

    await expect(page.locator("html")).toHaveClass(/dark/);
    // body's background resolves from VitePress's dark --vp-c-bg; asserting
    // it matches the inline-style canvas guards against drift if a VitePress
    // upgrade changes its dark background color.
    const state = await page.evaluate(() => ({
      html: getComputedStyle(document.documentElement).backgroundColor,
      body: getComputedStyle(document.body).backgroundColor
    }));
    expect(state.html).toBe(DARK_CANVAS);
    expect(state.body).toBe(DARK_CANVAS);
  });

  // The site opens dark whatever the visitor's system theme, and only a click
  // on the appearance switch changes that. VitePress stores a choice that
  // matches the system theme as `auto`, so a choice must survive a reload
  // under both system themes, not just read back from storage.
  for (const colorScheme of ["light", "dark"] as const) {
    test(`${colorScheme} system theme opens dark until the visitor switches`, async ({ page }) => {
      await page.emulateMedia({ colorScheme });
      const html = page.locator("html");
      const appearance = page.locator(".VPNavBar .VPSwitchAppearance");

      await page.goto("/", { waitUntil: "load" });
      await expect(html).toHaveClass(/dark/);

      await appearance.click();
      await expect(html).not.toHaveClass(/dark/);
      await page.reload({ waitUntil: "load" });
      await expect(html).not.toHaveClass(/dark/);

      await appearance.click();
      await expect(html).toHaveClass(/dark/);
      await page.reload({ waitUntil: "load" });
      await expect(html).toHaveClass(/dark/);
    });
  }

  test("explicit light preference restores light canvas and controls", async ({ page }) => {
    await page.addInitScript((key) => {
      localStorage.setItem(key, "light");
    }, APPEARANCE_KEY);

    await page.goto("/", { waitUntil: "load" });

    await expect(page.locator("html")).not.toHaveClass(/dark/);
    const state = await page.evaluate(() => ({
      bg: getComputedStyle(document.documentElement).backgroundColor,
      bodyBg: getComputedStyle(document.body).backgroundColor,
      colorScheme: getComputedStyle(document.documentElement).colorScheme
    }));
    expect(state.bg).toBe(LIGHT_CANVAS);
    expect(state.bodyBg).toBe(LIGHT_CANVAS);
    expect(state.colorScheme).toBe("light");
  });

  test("early dark-mode script opts out of Cloudflare Rocket Loader", async ({ page }) => {
    // Production (behind Cloudflare Rocket Loader) still flashed light after
    // the fix above shipped: Rocket Loader rewrites every <script> tag's type
    // so the browser skips it at parse time, then re-inserts it after the
    // page renders — including VitePress's own dark-mode script, so `.dark`
    // arrived after everything gated on it had already painted light. This
    // guards the `data-cfasync="false"` opt-out that keeps our copy exempt.
    await page.goto("/", { waitUntil: "commit" });

    const script = page.locator("script#check-dark-mode-early");
    await expect(script).toHaveAttribute("data-cfasync", "false");

    // Our copy must stay byte-for-byte identical to VitePress's own script:
    // a VitePress upgrade that changes the preference key or fallback logic
    // (id="check-dark-mode") would otherwise drift from our exempt copy
    // silently, with nothing to notice the two disagree.
    const own = await script.evaluate((el) => el.textContent);
    const vitepress = await page.locator("script#check-dark-mode").evaluate((el) => el.textContent);
    expect(own).toBe(vitepress);
  });
});
