// Deterministic street-rock props from Loverocks (MIT). Drives the unmodified web studio in headless
// Chromium, exports one baked GLB per LOD, merges them (metres, base pivot), validates, converts to FBX,
// renders a Jolteon contact sheet and writes the Unity manifest.
//
//   node ASSET_PIPELINE_RECIPES/rocks/build.mjs
//
// Needs `npm ci` in <toolchain>/wrong-nebula/src/loverocks and Playwright Chromium in <toolchain>/playwright.
import {createHash} from 'node:crypto';
import {execFileSync} from 'node:child_process';
import {createRequire} from 'node:module';
import {copyFile, mkdir, readFile, readdir, rm, stat, writeFile} from 'node:fs/promises';
import path from 'node:path';
import {fileURLToPath} from 'node:url';

const REPO = path.resolve(fileURLToPath(new URL('../../', import.meta.url)));
const TOOLCHAIN = process.env.TT_TOOLCHAIN ?? 'D:\\TerribleTransitCo\\toolchain';
const SRC = path.join(TOOLCHAIN, 'wrong-nebula', 'src');
const LOVEROCKS = path.join(SRC, 'loverocks');
const BLENDER = process.env.BLENDER_EXE ?? 'C:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe';
const WORK = path.join(TOOLCHAIN, 'tmp', 'wn-rocks');
const UNITY = path.join(REPO, 'Game', 'Assets', 'Art', 'WN', 'Rocks');
const REPORTS = path.join(REPO, 'Reports', 'asset_pipeline', 'rocks');

process.env.PLAYWRIGHT_BROWSERS_PATH = path.join(TOOLCHAIN, 'playwright');
process.env.TEMP = process.env.TMP = path.join(TOOLCHAIN, 'tmp');
const require = createRequire(path.join(LOVEROCKS, 'package.json'));
const {chromium} = require('playwright');
const {createServer} = require('vite');
const validator = require('gltf-validator');
const {unzipSync} = require('fflate');

const SOURCE_RESOLUTION = 144;   // studio "High"
const LOD1_BUDGET = 500;         // LOD0 targets 4x, LOD2 about 1/4
const BAKE_SIZES = [512, 256, 256];
const DETERMINISM_VARIANT = 'Rock_KerbStone';
// form = studio rock type index; size = [axis (glTF, Y up), metres] used for uniform scaling of all LODs.
const VARIANTS = [
    {name: 'Rock_Boulder', role: 'boulder', form: 1, type: 'Split boulder', seed: 'tt-boulder-01', size: [0, 1.4],
        surface: {moss: 0, lichen: 0.35, wet: 0.3}},
    {name: 'Rock_KerbStone', role: 'path/kerb stone', form: 3, type: 'Path stone', seed: 'tt-kerb-01', size: [0, 0.7],
        surface: {moss: 0, lichen: 0.25, wet: 0.25}},
    {name: 'Rock_Slab', role: 'upright slab', form: 2, type: 'Upright slab', seed: 'tt-slab-01', size: [1, 1.5],
        surface: {moss: 0, lichen: 0.35, wet: 0.3}},
    {name: 'Rock_GraniteBlock', role: 'granite block', form: 8, type: 'Coarse granite', seed: 'tt-granite-01', size: [0, 0.9],
        surface: {moss: 0}},
];

const sha256 = data => createHash('sha256').update(data).digest('hex');

async function exportLevels(origin, browser, variant) {
    const page = await browser.newPage({viewport: {width: 900, height: 700}, acceptDownloads: true});
    const errors = [];
    page.on('pageerror', error => errors.push(error.message));
    await page.route('**/*', route => /^(blob|data):/.test(route.request().url()) || route.request().url().startsWith(origin + '/')
        ? route.continue() : route.abort());
    // ?quality-test exposes upstream's dev adapter (window.fjordQuality.configure) and skips the on-screen
    // preview rendering, which is far too slow under SwiftShader. The bake itself is unaffected.
    await page.goto(`${origin}/?quality-test=1&form=${variant.form}`, {timeout: 300000});
    await page.waitForFunction(() => window.fjordReady && window.fjordQuality?.configure, null, {timeout: 600000});
    const type = await page.$eval('#form', (el, form) => el.querySelector(`option[value="${form}"]`)?.textContent, variant.form);
    if (type !== variant.type) throw Error(`form ${variant.form} is "${type}", expected "${variant.type}"`);
    await page.evaluate(fixture => window.fjordQuality.configure(fixture),
        {form: variant.form, seed: variant.seed, resolution: SOURCE_RESOLUTION, surface: variant.surface});
    const sourceTriangles = await page.evaluate(() => window.fjordReady.triangles);
    await page.evaluate(budget => {
        document.querySelector('#target').value = budget;
        window.fjordReady = null;
        document.querySelector('#reduce').click();
    }, LOD1_BUDGET);
    await page.waitForFunction(() => window.fjordReady?.levels.length === 3, null, {timeout: 300000});
    // "LOD pack" bakes all three levels at one texture size, so export once per distinct size.
    const packs = new Map();
    for (const size of new Set(BAKE_SIZES)) {
        await page.selectOption('#bake-size', String(size));
        const [download] = await Promise.all([page.waitForEvent('download', {timeout: 900000}), page.click('#lod-export')]);
        packs.set(size, unzipSync(new Uint8Array(await readFile(await download.path()))));
        await page.waitForFunction(() => !document.querySelector('#lod-export').disabled, null, {timeout: 120000});
    }
    const levels = BAKE_SIZES.map((size, level) => Buffer.from(packs.get(size)[`rock_LOD${level}.glb`]));
    await page.close();
    if (errors.length) throw Error(errors.join('\n'));
    return {sourceTriangles, levels};
}

function parseGLB(data) {
    const jsonLength = data.readUInt32LE(12);
    const json = JSON.parse(data.subarray(20, 20 + jsonLength).toString('utf8'));
    const binStart = 20 + jsonLength + 8;
    return {json, bin: Buffer.from(data.subarray(binStart, binStart + data.readUInt32LE(20 + jsonLength)))};
}

function writeGLB(json, bin) {
    let text = Buffer.from(JSON.stringify(json));
    text = Buffer.concat([text, Buffer.alloc((4 - text.length % 4) % 4, 0x20)]);
    const header = (...values) => { const b = Buffer.alloc(values.length * 4); values.forEach((v, i) => b.writeUInt32LE(v, i * 4)); return b; };
    return Buffer.concat([header(0x46546c67, 2, 28 + text.length + bin.length, text.length, 0x4e4f534a), text,
        header(bin.length, 0x004e4942), bin]);
}

// One GLB with meshes <name>_LOD0..2 (Unity builds a LODGroup from these names), scaled to metres,
// pivot at the centre of the base of LOD0. Front stays +Z (glTF), which is -Y in Blender.
function mergeLevels(variant, levels) {
    const out = {asset: {version: '2.0', generator: 'loverocks + Terrible Transit rocks/build.mjs'}, scene: 0,
        scenes: [{nodes: []}], nodes: [], meshes: [], materials: [], textures: [], images: [], samplers: [], accessors: [], bufferViews: []};
    const bins = [];
    let binLength = 0, scale, offset, bounds;
    const triangles = [], vertices = [];
    levels.forEach((data, level) => {
        const {json, bin} = parseGLB(data);
        if (json.meshes.length !== 1 || json.meshes[0].primitives.length !== 1) throw Error('Unexpected GLB layout.');
        if (json.nodes[0].matrix || json.nodes[0].translation || json.nodes[0].scale || json.nodes[0].rotation) throw Error('Unexpected node transform.');
        const primitive = json.meshes[0].primitives[0];
        const position = json.accessors[primitive.attributes.POSITION];
        if (level === 0) {
            const extent = position.max.map((v, i) => v - position.min[i]);
            scale = variant.size[1] / extent[variant.size[0]];
            offset = [-(position.min[0] + position.max[0]) / 2, -position.min[1], -(position.min[2] + position.max[2]) / 2];
            bounds = extent.map(v => +(v * scale).toFixed(3));
        }
        const view = json.bufferViews[position.bufferView];
        const start = (view.byteOffset ?? 0) + (position.byteOffset ?? 0), stride = view.byteStride ?? 12;
        const min = [Infinity, Infinity, Infinity], max = [-Infinity, -Infinity, -Infinity];
        for (let i = 0; i < position.count; i++) for (let axis = 0; axis < 3; axis++) {
            const at = start + i * stride + axis * 4;
            const value = Math.fround((bin.readFloatLE(at) + offset[axis]) * scale);
            bin.writeFloatLE(value, at);
            min[axis] = Math.min(min[axis], value); max[axis] = Math.max(max[axis], value);
        }
        position.min = min; position.max = max;

        const accessorBase = out.accessors.length, viewBase = out.bufferViews.length, imageBase = out.images.length;
        const textureBase = out.textures.length, samplerBase = out.samplers.length;
        for (const v of json.bufferViews) out.bufferViews.push({...v, buffer: 0, byteOffset: (v.byteOffset ?? 0) + binLength});
        for (const a of json.accessors) out.accessors.push({...a, bufferView: a.bufferView + viewBase});
        out.samplers.push(...json.samplers ?? []);
        for (const t of json.textures) out.textures.push({...t, source: t.source + imageBase, sampler: (t.sampler ?? 0) + samplerBase});
        const material = json.materials[primitive.material], pbr = material.pbrMetallicRoughness;
        const names = new Map([[pbr.baseColorTexture.index, 'BaseColor'], [material.normalTexture.index, 'Normal'],
            [pbr.metallicRoughnessTexture.index, 'ORM']]);
        for (const [texture, kind] of names) json.images[json.textures[texture].source].name = `LOD${level}_${kind}`;
        for (const image of json.images) out.images.push({...image, bufferView: image.bufferView + viewBase});
        for (const slot of [pbr.baseColorTexture, pbr.metallicRoughnessTexture, material.normalTexture, material.occlusionTexture])
            if (slot) slot.index += textureBase;
        out.materials.push({...material, name: `M_${variant.name}_LOD${level}`});
        const attributes = Object.fromEntries(Object.entries(primitive.attributes).map(([k, v]) => [k, v + accessorBase]));
        out.meshes.push({name: `${variant.name}_LOD${level}`, primitives: [{...primitive, attributes,
            indices: primitive.indices + accessorBase, material: level}]});
        out.nodes.push({name: `${variant.name}_LOD${level}`, mesh: level});
        out.scenes[0].nodes.push(level);
        triangles.push(json.accessors[primitive.indices].count / 3);
        vertices.push(position.count);
        const padded = Buffer.concat([bin, Buffer.alloc((4 - bin.length % 4) % 4)]);
        bins.push(padded); binLength += padded.length;
    });
    out.buffers = [{byteLength: binLength}];
    return {glb: writeGLB(out, Buffer.concat(bins)), triangles, vertices, boundsGltf: bounds, scale};
}

async function main() {
    await rm(WORK, {recursive: true, force: true});
    for (const dir of [path.join(WORK, 'raw'), path.join(WORK, 'glb'), UNITY, path.join(REPORTS, 'validation')]) await mkdir(dir, {recursive: true});
    const server = await createServer({root: LOVEROCKS, configFile: false, base: './', logLevel: 'error',
        cacheDir: path.join(WORK, 'vite-cache'), server: {host: '127.0.0.1', port: 0, hmr: false, open: false, watch: null}});
    await server.listen();
    const origin = `http://127.0.0.1:${server.httpServer.address().port}`;
    const launch = () => chromium.launch({headless: true, args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader']});
    const results = [];
    let determinism, browserVersion;
    try {
        for (const variant of VARIANTS) {
            const started = Date.now();
            let browser = await launch();
            browserVersion = browser.version();
            const exported = await exportLevels(origin, browser, variant).finally(() => browser.close());
            const merged = mergeLevels(variant, exported.levels);
            const seconds = (Date.now() - started) / 1000;
            await Promise.all(exported.levels.map((data, i) => writeFile(path.join(WORK, 'raw', `${variant.name}_LOD${i}.glb`), data)));
            if (variant.name === DETERMINISM_VARIANT) {
                browser = await launch();
                const again = await exportLevels(origin, browser, variant).finally(() => browser.close());
                const first = [...exported.levels.map(sha256), sha256(merged.glb)];
                const second = [...again.levels.map(sha256), sha256(mergeLevels(variant, again.levels).glb)];
                await Promise.all(again.levels.map((data, i) => writeFile(path.join(WORK, 'raw', `${variant.name}_LOD${i}_again.glb`), data)));
                determinism = {variant: variant.name, order: ['LOD0.glb', 'LOD1.glb', 'LOD2.glb', 'merged.glb'], first, second,
                    identical: first.every((hash, i) => hash === second[i])};
            }
            results.push({variant, ...exported, ...merged, seconds});
            console.log(variant.name, exported.sourceTriangles, '->', merged.triangles.join('/'), `${seconds.toFixed(0)} s`);
        }
    } finally {
        await server.close();
    }

    const manifest = {slice: 'rocks', generator: {tool: 'loverocks 1.0.0', commit: execFileSync('git', ['-C', LOVEROCKS, 'rev-parse', 'HEAD']).toString().trim(),
        licence: 'MIT', browser: `Chromium ${browserVersion} (SwiftShader)`, sourceResolution: SOURCE_RESOLUTION, lod1Budget: LOD1_BUDGET},
        units: 'metres', pivot: 'centre of LOD0 base', front: 'Unity +Z',
        textureChannels: {baseColour: 'sRGB', normal: 'linear, tangent space, OpenGL +Y (glTF)',
            orm: 'linear; R = occlusion, G = roughness, B = metalness (0). Not the URP Lit mask layout (metallic R, smoothness A).'},
        variants: []};
    for (const result of results) {
        const {variant} = result;
        const glb = path.join(WORK, 'glb', `${variant.name}.glb`);
        await writeFile(glb, result.glb);
        const report = await validator.validateBytes(new Uint8Array(result.glb), {uri: `${variant.name}.glb`});
        delete report.validatedAt;
        await writeFile(path.join(REPORTS, 'validation', `${variant.name}.gltf.json`), JSON.stringify(report, null, 1) + '\n');
        const fbx = path.join(UNITY, `${variant.name}.fbx`);
        const fbxReport = path.join(REPORTS, 'validation', `${variant.name}.fbx.json`);
        await rm(path.join(UNITY, `${variant.name}_textures`), {recursive: true, force: true});
        execFileSync(BLENDER, ['--background', '--factory-startup', '--python-exit-code', '1', '--python',
            path.join(REPO, 'Tools', 'AssetPipeline', 'glb_to_fbx.py'), '--', glb, fbx, '--report', fbxReport], {stdio: 'pipe'});
        const converted = JSON.parse(await readFile(fbxReport, 'utf8'));
        // glb_to_fbx skips *_LOD* meshes when measuring bounds; every mesh here is one, so record ours instead.
        const [x, y, z] = result.boundsGltf;
        converted.bounds_m_zup = {size: [x, z, y], note: 'LOD0, computed by rocks/build.mjs'};
        await writeFile(fbxReport, JSON.stringify(converted, null, 1) + '\n');
        const texture = (level, kind) => `${variant.name}_textures/${variant.name}_LOD${level}_${kind}.png`;
        const lods = [];
        for (let level = 0; level < 3; level++) {
            const textures = {baseColour: texture(level, 'BaseColor'), normal: texture(level, 'Normal'), orm: texture(level, 'ORM')};
            for (const file of Object.values(textures)) await stat(path.join(UNITY, file));
            lods.push({level, mesh: `${variant.name}_LOD${level}`, material: `M_${variant.name}_LOD${level}`,
                triangles: result.triangles[level], vertices: result.vertices[level], textureSize: BAKE_SIZES[level], textures});
        }
        manifest.variants.push({name: variant.name, role: variant.role, rockType: variant.type, form: variant.form, seed: variant.seed,
            surface: variant.surface, sizeMetres: {width: x, height: y, depth: z}, sourceTriangles: result.sourceTriangles,
            fbx: `${variant.name}.fbx`, fbxBytes: (await stat(fbx)).size, lods,
            validator: {errors: report.issues.numErrors, warnings: report.issues.numWarnings, infos: report.issues.numInfos},
            glbSha256: sha256(result.glb)});
    }
    await writeFile(path.join(UNITY, 'manifest.json'), JSON.stringify(manifest, null, 1) + '\n');
    await writeFile(path.join(REPORTS, 'validation', 'determinism.json'), JSON.stringify(determinism, null, 1) + '\n');
    await writeFile(path.join(REPORTS, 'validation', 'timings.json'),
        JSON.stringify(Object.fromEntries(results.map(r => [r.variant.name, +r.seconds.toFixed(1)])), null, 1) + '\n');
    contactSheet(results);
}

// Jolteon resolves imports relative to the script, so the script is generated next to the work GLBs.
function contactSheet(results) {
    const gap = 0.35;
    const total = results.reduce((sum, r) => sum + r.boundsGltf[0], 0) + gap * (results.length - 1);
    let x = -total / 2;
    const lines = ['stage = studio_cyclorama(size=24, color=(0.20, 0.21, 0.23), rough=0.9)'];
    for (const {variant, boundsGltf} of results) {
        const name = variant.name.toLowerCase();
        lines.push(`${name} = import("${variant.name}.glb", as="${name}") | move(${(x + boundsGltf[0] / 2).toFixed(3)}, 0, 0)`);
        x += boundsGltf[0] + gap;
    }
    lines.push('rig = env("studio_3point", ev=0.0, rot=25) + sun_light("sun", az=35, el=45, power=2.5)',
        'cam = camera(pos=(0.0, -4.8, 2.0), target=(0.0, 0.0, 0.5), fov=40)',
        'render(engine="fast", res=(1600, 700), tone="agx", strict=false)');
    const script = path.join(WORK, 'glb', 'contact_sheet.jolt');
    return writeFile(script, lines.join('\n') + '\n').then(() => {
        const output = execFileSync(path.join(SRC, 'jolteon', 'target', 'release', 'jolteon.exe'),
            ['eval', script, '--out', path.join(REPORTS, 'contact_sheet.png')]);
        console.log(output.toString().trim());
    });
}

await main();
