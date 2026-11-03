/**
 * Local teacher-tools smoke without a live login:
 * AV grant round controls on the student card, whiteboard متن/Undo/پاک contrast, clear wipes strokes.
 *
 * Run: node scripts/classroom-teacher-tools-smoke.mjs
 */
import { chromium } from "playwright";

const SITE = process.env.SITE_URL || "http://localhost:8088";

/** WCAG contrast of an element's text against the first opaque background behind it. */
async function contrastOf(locator) {
  return locator.evaluate((el) => {
    const parse = (c) => (String(c).match(/[\d.]+/g) || []).map(Number);
    const lin = (v) => {
      const x = v / 255;
      return x <= 0.03928 ? x / 12.92 : ((x + 0.055) / 1.055) ** 2.4;
    };
    const lum = ([r, g, b]) => 0.2126 * lin(r) + 0.7152 * lin(g) + 0.0722 * lin(b);
    let node = el;
    let bg = [255, 255, 255];
    while (node && node instanceof Element) {
      const c = parse(getComputedStyle(node).backgroundColor);
      if (c.length >= 3 && (c.length < 4 || c[3] > 0.5)) {
        bg = c.slice(0, 3);
        break;
      }
      node = node.parentElement;
    }
    const fg = parse(getComputedStyle(el).color).slice(0, 3);
    const [a, b] = [lum(fg), lum(bg)].sort((x, y) => y - x);
    return { ratio: (a + 0.05) / (b + 0.05), fg: getComputedStyle(el).color, bg: `rgb(${bg.join(",")})` };
  });
}

async function countPaintedPixels(canvas) {
  return canvas.evaluate((el) => {
    const ctx = el.getContext("2d");
    const data = ctx.getImageData(0, 0, el.width, el.height).data;
    let n = 0;
    for (let i = 3; i < data.length; i += 4) if (data[i] > 10) n += 1;
    return n;
  });
}

async function main() {
  const browser = await chromium.launch({
    channel: "chrome",
    headless: true,
  });
  const page = await browser.newPage({ viewport: { width: 1280, height: 800 } });
  page.setDefaultTimeout(45000);

  await page.goto(`${SITE}/classroom-tools-preview`, { waitUntil: "domcontentloaded" });
  // Server HTML is visible before React attaches the handlers (slow under next dev): drawing needs them.
  await page.waitForLoadState("networkidle");

  const avControls = page.getByTestId("peer-av-controls");
  await avControls.waitFor({ state: "visible", timeout: 20000 });
  const audioBtn = page.getByRole("button", { name: "اجازه صدا" });
  const videoBtn = page.getByRole("button", { name: "اجازه تصویر" });
  await audioBtn.waitFor({ state: "visible" });
  await videoBtn.waitFor({ state: "visible" });
  const av = await contrastOf(audioBtn);
  if (av.ratio < 3) {
    throw new Error(`AV control contrast too low: ${JSON.stringify(av)}`);
  }
  console.log("AV_CONTROLS_OK");

  const textBtn = page.getByTestId("wb-text");
  const undoBtn = page.getByTestId("wb-undo");
  const clearBtn = page.getByTestId("wb-clear");
  await textBtn.waitFor({ state: "visible" });

  const colors = await Promise.all([textBtn, undoBtn, clearBtn].map((btn) => contrastOf(btn)));
  for (const [i, c] of colors.entries()) {
    // Undo starts disabled (nothing to undo) and is dimmed on purpose; only enabled tools must pass.
    if (i === 1) continue;
    if (c.ratio < 3) {
      throw new Error(`Whiteboard button ${i} contrast too low: ${JSON.stringify(c)}`);
    }
  }
  console.log("WB_CONTRAST_OK", colors);

  if (await clearBtn.isDisabled()) {
    throw new Error("Clear button disabled for teacher");
  }

  const canvas = page.getByTestId("wb-canvas");
  await canvas.waitFor({ state: "visible" });
  // The board is below the fold of the preview page; mouse events only reach what is on screen.
  await canvas.scrollIntoViewIfNeeded();
  const box = await canvas.boundingBox();
  if (!box) throw new Error("canvas has no box");
  await page.mouse.move(box.x + 30, box.y + 30);
  await page.mouse.down();
  await page.mouse.move(box.x + 120, box.y + 80, { steps: 8 });
  await page.mouse.up();

  const painted = await countPaintedPixels(canvas);
  if (painted < 10) {
    throw new Error(`Draw did not paint canvas pixels=${painted}`);
  }

  await undoBtn.click();
  const afterUndo = await countPaintedPixels(canvas);
  console.log("WB_UNDO", { painted, afterUndo });
  if (afterUndo >= painted) {
    throw new Error(`Undo did not reduce pixels painted=${painted} after=${afterUndo}`);
  }

  await page.mouse.move(box.x + 40, box.y + 40);
  await page.mouse.down();
  await page.mouse.move(box.x + 140, box.y + 90, { steps: 8 });
  await page.mouse.up();
  await clearBtn.click();
  const afterClear = await countPaintedPixels(canvas);
  if (afterClear > 5) {
    throw new Error(`Clear did not wipe canvas pixels=${afterClear}`);
  }
  console.log("WB_CLEAR_OK", { afterClear });
  console.log("TEACHER_TOOLS_OK");
  await browser.close();
}

main().catch((e) => {
  console.error("TEACHER_TOOLS_FAIL", e);
  process.exit(1);
});
