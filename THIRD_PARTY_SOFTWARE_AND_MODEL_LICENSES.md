# Third-party software and model licences (asset pipeline)

Date: 2026-12-09. This is an engineering audit, **not legal advice**. Pinned commits and status definitions:
[WRONG_NEBULA_ECOSYSTEM_AUDIT.md](WRONG_NEBULA_ECOSYSTEM_AUDIT.md).

Rule: none of the tools below is bundled in the game. Only produced assets (FBX, PNG) ship.

## 1. Flags (read first)

| Flag | Item | Action |
|---|---|---|
| **GPL** | sculta (GPL-3.0-or-later), including its bundled goal planner | Dev-only. Never copy its code or binaries into the game or an installer |
| **GPL output risk** | sculta `text3d` copies its built-in 5x7 glyph bitmaps into the mesh. Used by `street/modules/building_shop`, `bus_stop_sign`, `road_sign` recipes | **Recommended before release:** replace that lettering (own glyphs, an OFL font, or Unity text), or get a legal opinion |
| **Noncommercial** | sillage (PolyForm Noncommercial 1.0.0) | RESEARCH-ONLY; do not install; no code or output in production |
| **Noncommercial** | FLUX.1 [dev], FLUX.1 Kontext [dev], FLUX.2 [klein] 9B | BLOCKED |
| **Territory** | Hunyuan3D 2.0 / 2.1 licences exclude EU, UK, South Korea, outputs included | BLOCKED |
| **CC BY-SA + AI media** | potemkin3D sample textures and scenes (AI-generated; CC BY-SA 4.0) | Must not ship |
| **LGPL** | potemkin3D npm: `@img/sharp-*` / libvips (via Transformers.js) | Dev-only; would need review if ever redistributed |
| **MPL-2.0** | `lightningcss` (build-time, loverocks, potemkin3D, sillage lockfiles) | Dev-only, unmodified |
| **GPL tools** | Blender; the local ffmpeg build (`--enable-gpl`) | Dev-only, never bundled |
| **Missing file** | bonedry declares `MIT OR Apache-2.0` but has only `LICENSE-MIT` | Rely on MIT |

## 2. Output-asset rights with Sculta (careful reading, not certainty)

- GPL-3.0 section 2 covers a program's output only if the output itself constitutes a covered work. The GNU GPL FAQ says the same, with an exception where the program copies parts of itself into the output.
- Meshes computed from our own `.sculta` scripts are therefore generally understood to be ours, not GPL.
- What was found copied into outputs:
  - `text3d` glyph shapes (from `crates/sculta-core/src/primitives.rs`): see the flag above. Whether a tiny bitmap font is protectable varies by jurisdiction; this is unresolved.
  - GLB metadata string `generator: "sculta-core ..."`: a name and version, no code.
  - SVG drawings contain program-generated markup and name font families; no font file is embedded. Drawings do not ship.
- No `include_bytes!`/`include_str!` of fonts or textures was found in sculta (only its grammar file). This was a targeted search, not a full source review.

## 3. Wrong-Nebula tools and bundled components

| Tool | Licence read from file | Bundled third-party material |
|---|---|---|
| sculta | `LICENSE`: GPL v3 (or later per `Cargo.toml`/README) | crates, section 4 |
| hullyeah | `LICENSE`: MIT or Apache-2.0 | none external. Has compiled-in int8 micro-models; their training-data provenance was not checked |
| bonedry | `LICENSE-MIT` | crates |
| jolteon | `LICENSE`: MIT | small denoiser weights (GPU build only, not built here); README art uses OpenMono (OFL) |
| loverocks | `LICENSE`: MIT; `licenses/` | LibreTerrain (MIT and Apache-2.0 texts; erosion maps), Takram three-geospatial (MIT; sky), three.js, three-mesh-bvh, meshoptimizer, fflate, xatlas / xatlasjs / xatlas-three (MIT), comlink (Apache-2.0), MCP SDK (MIT), zod (MIT) |
| potemkin3D | `LICENSE`: Apache-2.0; `NOTICE`, `PROVENANCE.md`, `ASSET_LICENSES.md`, `THIRD_PARTY_NOTICES.md` | derived from Patch Trompe (Apache-2.0; Patch branding excluded); three.js, three-mesh-bvh, xatlas (MIT); comlink (Apache-2.0); Fast-SDF-AO and a three.js upsampler (MIT); OFL fonts; CC BY-SA 3.0/4.0 photos |
| Fast-SDF-AO | `LICENSE`: MIT | peer dependency three.js; demo SDF assets not used |
| sillage | `LICENSE.md`: PolyForm NC; `NOTICE.md` | CC0 / CC BY / swisstopo / AI-made media (`docs/third-party-notices.md`) |
| planner | `LICENSE-MIT`, `LICENSE-APACHE` | no Python dependencies |
| caulker | `LICENSE`: MIT or Apache-2.0 | no external crates |
| skills | `LICENSE`: MIT | none seen |
| procgen-kit | `LICENSE`: MIT | `geogram_psm` BSD-3-Clause (Inria), per its README |

## 4. Dependency licences from lockfiles

**Rust (`Cargo.lock`)**. No GPL/AGPL/NC found.

| Lockfile | External crates | Licences | How verified |
|---|---:|---|---|
| sculta | 14 | MIT/Apache-2.0, Unlicense/MIT, MIT, Unicode-3.0 (as AND) | crate manifests in local cargo cache |
| bonedry | 13 | MIT/Apache-2.0, 0BSD, Zlib, Unlicense, MIT, Unicode-3.0 | local cargo cache |
| hullyeah, caulker | 0 | n/a | lockfile |
| jolteon (GPU feature only, not fetched) | 4 | `ash` MIT OR Apache-2.0, `libloading` ISC (crates.io). `cfg-if`, `windows-link`: **unverified** | crates.io |
| loverocks `engine/` (not built; prebuilt WASM used) | 20 | 11 cached: MIT/Apache-2.0, Unlicense/MIT, MIT, Unicode-3.0. `wasm-bindgen` MIT OR Apache-2.0 (crates.io). **Unverified:** bumpalo, cfg-if, once_cell, rustversion, syn 2.0.119, wasm-bindgen-macro, -macro-support, -shared | cache + crates.io |

**npm (`package-lock.json`, transitive)**. Installed packages read from `node_modules/*/package.json`; platform packages not installed on this PC use the lockfile field. No GPL, AGPL, NC or unknown licence field.

| Project | Packages (runtime) | Licences found |
|---|---:|---|
| loverocks | 152 (102) | MIT 122, MPL-2.0 12 (dev), ISC 8, Apache-2.0 5, BSD-3 3, BSD-2 1, 0BSD 1 |
| potemkin3D | 186 (85) | MIT 88, Apache-2.0 51, LGPL-3.0-or-later alone or combined 14, MPL-2.0 12 (dev), BSD-3 12, ISC 6, BSD-2 1, 0BSD 1, MIT OR CC0 1 |
| sillage (not installed; lockfile only) | 52 (2) | MIT 31, MPL-2.0 12, Apache-2.0 5, OFL-1.1, Unlicense, ISC, BSD-3 |

Packages that declare a licence but ship no licence file: `@rolldown/binding-win32-x64-msvc`; in potemkin3D also `guid-typescript`, `onnxruntime-common`, `onnxruntime-node`, `onnxruntime-web`, `robot3`.
The `sculta`, `hullyeah`, `caulker` npm wrappers declare no dependencies; Fast-SDF-AO has no lockfile.

## 5. AI models (none downloaded or used by this audit; none approved)

| Model | Licence | Commercial / EU | Verified from | Status |
|---|---|---|---|---|
| Hunyuan3D 2.0, 2.1 (incl. Paint) | Tencent Hunyuan 3D Community | Territory excludes EU, UK, South Korea, for outputs too; >1M MAU needs permission | Hugging Face `LICENSE` files | **BLOCKED** |
| FLUX.1 [dev] | FLUX.1 [dev] Non-Commercial v1.1.1 | Model not for commercial or production use; outputs clause is more permissive | official model `LICENSE.md` | **BLOCKED** |
| FLUX.1 Kontext [dev] | same family | same | model card | **BLOCKED** |
| FLUX.1 [schnell] | Apache-2.0 | Commercial allowed | model card | BLOCKED (not adopted) |
| FLUX.2 [klein] 4B | Apache-2.0 | Commercial allowed | model card | BLOCKED (not adopted) |
| FLUX.2 [klein] 9B | FLUX Non-Commercial | Not commercial | model card | **BLOCKED** |
| FLUX 3 / FLUX 3 Klein (hosted), `flux1-klein-edit` weights name in potemkin3D | **unverified** | unverified | not checked | **BLOCKED** |
| SDXL base 1.0 | CreativeML Open RAIL++-M | No commercial ban or EU exclusion in text; use restrictions apply | official `LICENSE.md` | BLOCKED (not adopted) |
| SAM 2 | Apache-2.0 | Commercial allowed | `facebookresearch/sam2` `LICENSE`. The ONNX conversion potemkin3D fetches: **unverified** | BLOCKED (not adopted) |
| SAM 3 | SAM License (2025-11-19) | No commercial ban seen; trade-control and military/weapons restrictions | `facebookresearch/sam3` `LICENSE` | BLOCKED (not adopted) |
| MoGe-2 (`vitl-normal`) | MIT (model card); code repo `LICENSE` has MIT and Apache-2.0 | Commercial allowed per those texts | model card, repo | BLOCKED (not adopted) |
| Other hosted services in potemkin3D (Seedream, MiniMax, Ideogram, Nano Banana, Fibo, Gemini, Meshy, PATINA) | **unverified** | paid | not checked | **BLOCKED** |
| procgen-kit helper weights (DepthPro, DINOv2) | **unverified** | unverified | not checked | **BLOCKED** |

potemkin3D's in-page SAM 2.1 blockout check downloads weights on first use: do not trigger it.

## 6. Developer toolchain (dev-only)

| Tool | Version | Licence | Notes |
|---|---|---|---|
| Rust toolchain | 1.92.0 `x86_64-pc-windows-gnu`, project-local | MIT OR Apache-2.0 (bundled components have their own) | GNU-target binaries link MinGW runtime code; matters only if binaries are redistributed |
| Blender | 5.3.0 | GPL-3.0-or-later (installed `license/license.md`) | Never bundled; `Tools/AssetPipeline` scripts only run inside it. Output is covered only if it is itself a covered work (GPL section 2). blender.org licence page not retrieved (HTTP 403) |
| Playwright | 1.65.1 (loverocks), 1.64.1 (potemkin3D) | Apache-2.0 | |
| Chromium (Playwright build 1248) | | BSD-3-Clause plus many third-party notices (not audited) | Browsers kept in the toolchain folder |
| w64devkit | 2.12.0 | Mix: GCC (GPL with Runtime Library Exception), MinGW-w64 runtime notices | Present in the toolchain folder. See `COPYING.MinGW-w64-runtime.txt` if any compiled binary is ever distributed |
| ffmpeg | 9.1 gyan.dev full build | GPL build | Previews only |
| Python, Node | 3.14, 24 | PSF; MIT | Not audited further |

## 7. If any third-party code ever ships

Re-audit first. Include required notices (MIT, BSD, Apache `NOTICE`, OFL). Never ship sculta, Blender, sillage, LGPL libraries or potemkin3D sample media on the basis of this document.
