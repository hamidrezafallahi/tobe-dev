// Exports every screen as PNG in desktop, tablet and mobile sizes, prototype and wireframe.
// Usage: node export.js <outDir> [screenId …]   (needs index.html from build.js; uses installed Edge or Chrome via Playwright)
// With screen ids only those screens are exported; file numbers still follow the full site order.
const path = require('path'), fs = require('fs');
const { chromium } = require(require.resolve('playwright', { paths: [path.join(__dirname, '../../FrontEnd')] }));
const out = path.resolve(process.argv[2] || path.join(__dirname, 'screens'));
const only = new Set(process.argv.slice(3));
const SIZES = { desktop: [1440, 900, 1], tablet: [834, 1112, 2], mobile: [390, 844, 2] };

(async () => {
  let browser;
  for (const channel of ['msedge', 'chrome']) { try { browser = await chromium.launch({ channel }); break; } catch (e) { } }
  if (!browser) throw new Error('Edge or Chrome not found');
  let n = 0;
  for (const [dev, [w, h, scale]] of Object.entries(SIZES)) {
    const ctx = await browser.newContext({ viewport: { width: 1600, height: 1200 }, deviceScaleFactor: scale });
    const page = await ctx.newPage();
    await page.goto('file:///' + path.join(__dirname, 'index.html').replace(/\\/g, '/'));
    await page.evaluate(() => document.fonts.ready);
    const ids = await page.evaluate(() => ORDER.filter(id => P[id].kind !== 'doc'));
    for (const mode of ['prototype', 'wireframe']) {
      const dirOut = path.join(out, mode, dev);
      fs.mkdirSync(dirOut, { recursive: true });
      for (let i = 0; i < ids.length; i++) {
        const id = ids[i];
        if (only.size && !only.has(id)) continue;
        await page.evaluate(({ id, dev, w, h, mode }) => {
          const p = P[id];
          V.ui = {}; V.mode = mode === 'wireframe' ? 'wf' : 'proto';
          if (p.role && p.role !== 'any' && p.role !== 'public') V.role = p.role; else if (p.role === 'any') V.role = p.defRole || 'teacher';
          document.body.style.cssText = 'margin:0;background:#fff';
          document.body.innerHTML = `<div id="cap" class="scr ${V.mode === 'wf' ? 'wf' : ''}" data-frame="${dev}" lang="fa" dir="rtl" style="width:${w}px;height:${h}px">${p.render({ dev, role: roleFor(p) })}</div>`;
          const cap = document.getElementById('cap');
          const sc = cap.querySelector('.pscroll,.dbody,[data-scroll=pay],[data-scroll=login],[data-scroll=wait],[data-scroll=pj]');
          if (sc && !cap.querySelector('.room')) {
            const extra = sc.scrollHeight - sc.clientHeight;
            if (extra > 0) cap.style.height = Math.min(h + extra, 9000) + 'px';
          }
        }, { id, dev, w, h, mode });
        await page.evaluate(() => document.fonts.ready);
        const file = path.join(dirOut, `${String(i + 1).padStart(2, '0')}-${id}.png`);
        await page.locator('#cap').screenshot({ path: file, animations: 'disabled' });
        n++;
      }
    }
    await ctx.close();
  }
  await browser.close();
  console.log('exported', n, 'screenshots to', out);
})().catch(e => { console.error(e); process.exit(1); });
