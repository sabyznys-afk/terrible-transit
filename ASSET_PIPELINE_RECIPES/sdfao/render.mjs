// Serve on 127.0.0.1, drive headless Chromium, save screenshots and buffers, stop the server.
//   node render.mjs <upstream Fast-SDF-AO> <node scratch dir> <work dir>
import fs from 'node:fs';
import http from 'node:http';
import path from 'node:path';
import { createRequire } from 'node:module';
import { fileURLToPath } from 'node:url';

const [, , upstream, nodeDir, work] = process.argv;
const here = path.dirname(fileURLToPath(import.meta.url));
const { chromium } = createRequire(path.join(nodeDir, 'package.json'))('playwright');
const mounts = {
  '/fsdf/': upstream,
  '/three/': path.join(nodeDir, 'node_modules', 'three'),
  '/three170/': path.join(nodeDir, 'node_modules', 'three170'),
  '/out/': work,
  '/': here,
};
const types = { '.html': 'text/html', '.js': 'text/javascript', '.mjs': 'text/javascript', '.json': 'application/json' };

const server = http.createServer((req, res) => {
  const url = decodeURIComponent(new URL(req.url, 'http://x').pathname);
  const prefix = Object.keys(mounts).find(p => url.startsWith(p));
  const file = path.resolve(mounts[prefix], url.slice(prefix.length));
  if (!file.startsWith(path.resolve(mounts[prefix])) || !fs.existsSync(file) || !fs.statSync(file).isFile()) {
    res.writeHead(404).end();
    return;
  }
  res.writeHead(200, { 'Content-Type': types[path.extname(file)] || 'application/octet-stream' });
  fs.createReadStream(file).pipe(res);
});
await new Promise(r => server.listen(0, '127.0.0.1', r));
const base = `http://127.0.0.1:${server.address().port}`;

// Reuse the newest complete full Chromium already in the shared browser folder (agents share it).
const browsers = process.env.PLAYWRIGHT_BROWSERS_PATH;
const revision = fs.readdirSync(browsers)
  .filter(n => /^chromium-\d+$/.test(n) && fs.existsSync(path.join(browsers, n, 'INSTALLATION_COMPLETE')))
  .sort((a, b) => Number(a.split('-')[1]) - Number(b.split('-')[1])).pop();
if (!revision) throw new Error('no installed Chromium; run: playwright install chromium');

const browser = await chromium.launch({
  executablePath: path.join(browsers, revision, 'chrome-win64', 'chrome.exe'), // new headless: real GPU
  args: ['--use-angle=d3d11', '--enable-unsafe-webgpu', '--ignore-gpu-blocklist'],
});
const result = { browser: browser.version(), browserDir: revision, errors: [] };
const savePng = (name, url) => fs.writeFileSync(path.join(work, name), Buffer.from(url.split(',')[1], 'base64'));
const saveBin = (name, b64) => fs.writeFileSync(path.join(work, name), Buffer.from(b64, 'base64'));

async function open(url, viewport = { width: 1280, height: 720 }) {
  const page = await browser.newPage({ viewport });
  page.on('pageerror', e => result.errors.push(`${url}: ${e.message}`));
  page.on('console', m => { if (m.type() === 'error' || m.type() === 'warning') result.errors.push(`${url} [${m.type()}]: ${m.text().slice(0, 300)}`); });
  // No network: the upstream demo's pinned CDN imports are answered from the local three@0.170.0 copy.
  await page.route('**/*', route => {
    const u = route.request().url();
    if (u.startsWith(base) || u.startsWith('data:') || u.startsWith('blob:')) return route.continue();
    const m = u.match(/^https:\/\/cdn\.jsdelivr\.net\/npm\/three@0\.170\.0\/(.+)$/);
    if (m) return route.fulfill({ path: path.join(mounts['/three170/'], m[1]), contentType: 'text/javascript' });
    return route.abort();
  });
  await page.goto(base + url);
  return page;
}

try {
  // 1. WebGL2: library drop-in material, Traced mode, buffers for the ray-traced comparison.
  const gl = await open('/page.html');
  await gl.waitForFunction(() => window.ready, null, { timeout: 120000 });
  result.webgl2 = await gl.evaluate(() => window.harness.info());
  for (const [name, view, ao, bus] of [
    ['off', 'corner', false, false], ['on', 'corner', true, false],
    ['shelter_off', 'shelter', false, false], ['shelter_on', 'shelter', true, false],
    ['bus_on', 'bus', true, true],
  ]) savePng(`beauty_${name}.png`, await gl.evaluate(a => window.harness.beauty(...a), [view, ao, bus]));
  result.traced = {};
  for (const [tag, view, bus] of [['corner', 'corner', false], ['shelter', 'shelter', false], ['bus', 'bus', true]]) {
    const g = await gl.evaluate(a => window.harness.gbuffer(...a), [view, bus]);
    for (const [k, v] of Object.entries(g)) saveBin(`${tag}_${k}.f32`, v);
    const t = await gl.evaluate(a => window.harness.traced(...a), [view, bus, 64]);
    saveBin(`${tag}_traced.f32`, t.ao);
    result.traced[tag] = { buildMs: t.buildMs, bvh: t.bvh, frames: 64 };
  }
  result.timing = await gl.evaluate(() => window.harness.timing('corner'));
  result.glError = await gl.evaluate(() => window.harness.glError());
  await gl.close();

  // 2. WebGPU / TSL aoNode.
  const gpu = await open('/tsl.html');
  await gpu.waitForFunction(() => window.ready || window.failed, null, { timeout: 120000 });
  const failed = await gpu.evaluate(() => window.failed);
  if (failed) result.tsl = { ok: false, error: failed };
  else {
    savePng('tsl_off.png', await gpu.evaluate(() => window.harness.shot('corner', false)));
    savePng('tsl_on.png', await gpu.evaluate(() => window.harness.shot('corner', true)));
    result.tsl = { ok: true };
  }
  await gpu.close();

  // 3. Upstream WebGPU demo (GPU SDF baker + AO + diffuse GI) with our mesh.
  try {
    const demo = await open('/fsdf/webgpu.html', { width: 1500, height: 1100 });
    await demo.waitForFunction(() => window.wgpuDemo, null, { timeout: 180000 });
    const objText = fs.readFileSync(path.join(work, 'street_corner_yup_vcol.obj'), 'utf8');
    result.demo = await demo.evaluate(t => window.wgpuDemo.loadCustomOBJ(t, 'street_corner.obj'), objText);
    for (const [name, mode] of [['final', null], ['view1', 1], ['view2', 2]]) {
      if (mode !== null) {
        const ok = await demo.evaluate(m => {
          const s = document.querySelector('#viewmode');
          const o = [...s.options].find(x => Number(x.value) === m);
          if (!o) return null;
          s.value = o.value;
          s.onchange({ target: s });
          return o.textContent;
        }, mode);
        if (ok === null) continue;
        (result.demoViews ??= {})[name] = ok;
      }
      await demo.waitForTimeout(4000);
      await demo.locator('#view canvas').first().screenshot({ path: path.join(work, `demo_${name}.png`) });
    }
    result.demoStatus = await demo.evaluate(() => document.body.innerText.split('\n').find(l => l.startsWith('CUSTOM')) || null);
    await demo.close();
  } catch (e) {
    result.demo = { ok: false, error: String(e.message).slice(0, 1000) };
  }
} finally {
  await browser.close();
  server.close();
  fs.writeFileSync(path.join(work, 'render.json'), JSON.stringify(result, null, 2));
}
console.log(JSON.stringify(result, null, 2));
