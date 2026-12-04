import { expect, test, type Page } from "@playwright/test";

// The landing page NuGet badge sits beside the hero title where the title row
// has room for it, and in the page body otherwise (see NuGetBadge.vue and
// `.nuget-badge-hero` in custom.scss). Exactly one copy is ever visible.

const heroBadge = ".VPHero .nuget-badge-hero";
const bodyBadge = ".nuget-badge-body";

async function box(page: Page, selector: string) {
  const bounds = await page.locator(selector).boundingBox();
  if (!bounds) throw new Error(`${selector} has no layout box`);
  return bounds;
}

test("NuGet badge sits beside the title where the row has room", async ({ page }) => {
  for (const width of [640, 768, 960, 1280, 1440]) {
    await page.setViewportSize({ width, height: 800 });
    await page.goto("/", { waitUntil: "networkidle" });

    await expect(page.locator(heroBadge), `${String(width)}px`).toBeVisible();
    await expect(page.locator(bodyBadge), `${String(width)}px`).toBeHidden();

    const [name, badge, main] = await Promise.all([
      box(page, ".VPHero .name"),
      box(page, `${heroBadge} img`),
      box(page, ".VPHero .main")
    ]);
    expect(badge.x, `${String(width)}px: right of the title`).toBeGreaterThan(name.x + name.width);
    expect(badge.x + badge.width, `${String(width)}px: within the hero`).toBeLessThanOrEqual(
      main.x + main.width
    );
    const baseline = await page.locator(".VPHero .name").evaluate((el) => {
      const probe = document.createElement("span");
      probe.style.cssText = "display:inline-block;width:0;height:0;vertical-align:baseline";
      el.appendChild(probe);
      const y = probe.getBoundingClientRect().top;
      probe.remove();
      return y;
    });
    expect(
      Math.abs(badge.y + badge.height - baseline),
      `${String(width)}px: sits on the title baseline`
    ).toBeLessThanOrEqual(2);
  }
});

test("NuGet badge stays in the page body on narrow viewports", async ({ page }) => {
  for (const width of [375, 639]) {
    await page.setViewportSize({ width, height: 800 });
    await page.goto("/", { waitUntil: "networkidle" });

    await expect(page.locator(bodyBadge), `${String(width)}px`).toBeVisible();
    await expect(page.locator(heroBadge), `${String(width)}px`).toBeHidden();
  }
});
