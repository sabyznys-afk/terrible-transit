// Run one workflow in the foreground through Potemkin's own executeJob (which aborts fal/OpenRouter requests when
// allowPaid is false). Used instead of `job-start`, whose background worker crawled and lost its page on this machine.
//   node drive.mjs <potemkin root> <workflow.json> <output dir>
import fs from 'node:fs';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const [root, file, out] = process.argv.slice(2);
const load = name => import(pathToFileURL(path.join(root, 'automation', name)));
const { executeJob } = await load('runtime.mjs');
const { workflow, paidSteps } = await load('schema.mjs');
const input = workflow.parse(JSON.parse(fs.readFileSync(file, 'utf8')));
if (input.allowPaid || paidSteps(input).length) throw new Error('refusing: workflow could call a paid model');

fs.mkdirSync(out, { recursive: true });
const t0 = Date.now();
const log = entry => fs.appendFileSync(path.join(out, 'events.ndjson'), JSON.stringify({ t: (Date.now() - t0) / 1000, ...entry }) + '\n');
fs.writeFileSync(path.join(out, 'events.ndjson'), '');
let code = 0;
try {
  const results = await executeJob('workflow', input, {
    signal: AbortSignal.timeout(input.timeoutSeconds * 1000),
    event: log,
    artifact: (name, data, mimeType) => { fs.writeFileSync(path.join(out, name), data); return { name, mimeType, bytes: data.length }; },
    progress: (step, op) => log({ type: 'step-start', step: step + 1, op }),
    result: value => log({ type: 'step-done', step: value.step, op: value.op }),
  });
  fs.writeFileSync(path.join(out, 'results.json'), JSON.stringify(results, null, 1) + '\n');
} catch (error) {
  log({ type: 'failed', message: String(error.message).slice(0, 600) });
  console.error(String(error.message).slice(0, 600));
  code = 1;
}
process.exit(code);
