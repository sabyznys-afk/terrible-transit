# Visual Clarity Investigation & Rendering Polish Report

**Date:** 2026-12-13  
**Branch:** `agent/G/G01-visual-renaissance`  
**Owner Request:** Stage A (diagnose and fix perceived pixelation/blurriness in showcase screenshots) & Stage B (subtle wet-surface, glass, and material polish).

---

## 1. Original Screenshot Resolution & File-Size Audit

Inspection of all 32 baseline PNGs across `docs/img/showcase/`, `docs/img/benchmarks/`, and `docs/img/weather/` confirmed they were captured directly as `1600x900` lossless RGB24 PNGs by Unity (`BenchmarkBuilder.Shot` & `ShowcaseScene.Shot`):

| Sample View | Before Resolution & Bytes | After Resolution & Bytes | 1:1 Comparison Sheet |
|---|---|---|---|
| `showcase/street_aerial.png` | `1600x900` (1,907,799 B) | `1920x1080` (2,433,535 B) | [`compare_street_aerial_crop.png`](../docs/img/clarity/compare_street_aerial_crop.png) |
| `showcase/street_road_level.png` | `1600x900` (1,466,552 B) | `1920x1080` (1,908,988 B) | [`compare_street_road_level_crop.png`](../docs/img/clarity/compare_street_road_level_crop.png) |
| `showcase/storefront_close.png` | `1600x900` (1,442,674 B) | `1920x1080` (2,226,175 B) | [`compare_storefront_close_crop.png`](../docs/img/clarity/compare_storefront_close_crop.png) |
| `showcase/materials_close.png` | `1600x900` (993,840 B) | `1920x1080` (1,922,659 B) | [`compare_materials_close_crop.png`](../docs/img/clarity/compare_materials_close_crop.png) |
| `weather/rain_street.png` | `1600x900` (1,339,660 B) | `1920x1080` (1,787,474 B) | [`compare_rain_street_crop.png`](../docs/img/clarity/compare_rain_street_crop.png) |

The issue was **not** caused by Git LFS thumbnails or model geometry; it originated from four concrete rendering and screenshot pipeline settings in the Unity project.

---

## 2. Root Causes Diagnosed

1. **Un-antialiased `1600x900` RenderTexture Captures:**  
   `BenchmarkBuilder.Shot` and `ShowcaseScene.Shot` created `1600x900` `RenderTexture` targets, while `ToyboxSetup.Grade(Camera)` left post-process anti-aliasing at `AntialiasingMode.None`. Viewing `1600x900` images scaled to full-screen 1080p/1440p displays amplified jagged roof, awning, and bus stripe edges.
2. **2x2 Pixel Quad Blockiness in `TT_Bump` (`ToyboxCommon.hlsl`):**  
   `TT_Bump` used coarse `ddx` / `ddy` screen-space derivatives, causing visible 2x2 pixel blocking on close-up stone quoins, door thresholds, wood grain planks, and paving bricks (`storefront_close_crop.png`).
3. **Unfiltered High-Frequency Procedural Noise (`TT_Noise` / `TT_Noise3`):**  
   Surface families (`asphalt`, `concrete`, `grass`, `plaster`) sampled unbandlimited `TT_Noise` / `TT_Noise3` at distant oblique angles, creating shimmering sub-pixel sparkle on streets, lawns, and roofs.
4. **Half-Resolution Downsampled SSAO (`ToyboxSetup.cs`):**  
   `AddAmbientOcclusion()` configured URP SSAO with `Downsample = true`, softening contact shadows with quarter-resolution edge haloing.

---

## 3. Fixes Applied (Preserving Toybox Transit Identity)

- **`Game/Assets/Art/WN/Editor/ToyboxSetup.cs`:**
  - Enabled camera `allowMSAA = true`, `useOcclusionCulling = true`, `AntialiasingMode.SubpixelMorphologicalAntiAliasing`, and `AntialiasingQuality.High` in `Grade(Camera)`.
  - Disabled half-res SSAO downsampling (`Downsample = false`), tuned `Intensity = 0.85f`, `Radius = 0.24f`, `DirectLightingStrength = 0.15f`, `Falloff = 60f`, `BlurQuality = 1`.
  - Tuned URP pipeline shadow configuration to `m_MainLightShadowmapResolution = 2048`, `m_ShadowDistance = 70f`, `m_ShadowCascadeCount = 3`, `m_Cascade3Split = Vector2(0.12f, 0.38f)` with `m_MSAA = 4`.
- **`Game/Assets/Art/WN/Editor/BenchmarkBuilder.cs` & `ShowcaseScene.cs` (`Shot`):**
  - Upgraded lossless PNG capture targets to native **`1920x1080`** and ensured `ToyboxSetup.Grade(camera)` + `VolumeManager.instance.Update(...)` apply cleanly before rendering.
- **`Game/Assets/Art/WN/Shaders/ToyboxCommon.hlsl` & `Toybox.shader`:**
  - Upgraded `ForwardLit` in `Toybox.shader` to `#pragma target 5.0` and upgraded `TT_Bump` to `ddx_fine` / `ddy_fine` under `#if SHADER_TARGET >= 50` (with `#else` fallback and `abs(det) < 1e-10` determinant guard) to remove 2x2 quad stair-stepping.
  - Added `TT_FilteredNoise` and `TT_FilteredNoise3` (using `fwidth` Nyquist roll-off toward mean `0.5`) to eliminate distant noise shimmer without blurring close textures.
- **Stage B Subtle Material & Wetness Polish (`Toybox.shader`, `ToyboxGlass.shader`):**
  - Added subtle paint roughness variation on `paint_vehicle` and `paint_arch`.
  - Tuned wet-weather porosity darkening (`0.50` + cool tint), 2-octave puddle masking with damp rim halo, `0.975` puddle smoothness, and distance-attenuated rain ripples (`dist < 40 m`).
  - Tuned glass grazing Fresnel reflection (`pow(..., 3.6)`) and distance-attenuated raindrop streaks (`dist < 35 m`) while preserving bus interior readability.
- **`Game/Assets/Art/WN/Editor/TownBuilder.cs`:**
  - Pooled GPU-instanced (`enableInstancing = true`) shared palettes/materials under `Assets/Art/WN/Town/SharedMaterials/` keyed by palette SHA-256 + slot + glass opacity; disabled `ShadowCastingMode` on `LOD2` and flat ground/road/sidewalk pieces; tightened building LOD thresholds (`lod1H <= 0.34`, `lod2H <= 0.11`).

---

## 4. Visual Comparison & Measured Impact

Side-by-side 1:1 `480x360` crops generated by `Tools/AssetPipeline/capture_clarity_crops.py --phase after --compare` verify clean diagonal silhouettes (SMAA + MSAA), smooth close-up stone/wood bump shading (`ddx_fine`), clean distant asphalt (`TT_FilteredNoise`), crisp puddle reflections under rain (`rain_puddles_close.png`), and clear bus interior legibility (`rain_cabin.png`).

Despite adding +52 expansion buildings, full-res SSAO, and SMAA High at `1920x1080`, shared material instancing + LOD shadow/cascade tuning + static occlusion culling reduced runtime frame times by **~48%–54%** compared to the prior baseline:
- **`1920x1080`:** `gameplay_chase` median **8.48 ms** (118 FPS), `gameplay_chase_fog` median **10.48 ms** (95 FPS).
- **`3440x1440`:** `gameplay_chase` median **10.03 ms** (down from 19.12 ms), `gameplay_chase_fog` median **12.45 ms** (down from 26.78 ms).
