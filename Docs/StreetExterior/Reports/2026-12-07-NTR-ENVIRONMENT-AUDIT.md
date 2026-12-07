# NTR Environment Audit & SORA Map Comparison

- **Date:** 2026-12-07
- **Commit Baseline:** `f8c35ac`
- **Scope:** Offline environment classification (`436` Environment rows, `1,826` Dependency rows kept separate) vs current SORA `V03`/`V05`/`V06` neighborhood.

## 1. Current SORA Neighborhood Baseline

- **Target Engine:** Unity `6000.3.7f1`, URP `17.3.0`
- **GLB Layers:** `V03_CC0_Overlay.glb` (`1,362` nodes), `V05_Kenney_9Block_Overlay.glb` (`2,199` nodes), `V06_Facade_Details.glb` (`3,302` nodes)
- **Invariants:** `122` V05 collision proxies, `16` V02 parcel shops; **NEVER** instantiate V04 and V05 together (`v04_v05_stacking_prohibited: True`).
- **Runtime Owners:** `SoraCityRuntimeWorld`, `SoraCityStreetProps`, `SoraMartVisuals`, `SoraWeather`

![NTR vs SORA Offline Comparison Matrix](assets/2026-12-07-ntr-sora-comparison-matrix.png)

> **Note:** The chart above is an offline catalog/node-count comparison, not a Unity render.

## 2. NTR Primary Group Crosswalk

| Primary Group | Env Rows | SORA Coverage | Priority | Target Owner | Gap / Action | Collision & Render Risk |
|---|---:|---|---|---|---|---|
| `lighting_render` | 61 | `partial` | P2 - Preset Only | `SoraWeather/SORA URP volume and city lights` | `convert_render_preset` | portable settings; baked data stays source-reference-only |
| `street_surface` | 62 | `partial` | P2 - Material Pilot | `V03 asphalt/sidewalk + SORA collision owner` | `material_pilot` | terrain/lightmap coupling |
| `architecture_shell` | 208 | `partial` | P3 - Missing Detail | `V03/V05/V06 facade layers` | `extract_missing_detail` | V03/V05/V06 already cover core shells |
| `street_furniture` | 38 | `gap` | P1 - High | `SoraCityStreetProps` | `priority_prop_batch` | utility detail mostly absent from SORA |
| `vegetation` | 8 | `partial` | P3 - Selective | `V03 vegetation + SoraCityStreetProps tree placement` | `selective_variants` | avoid duplicating existing tree placements |
| `retail_cafe_props` | 33 | `partial` | P2 - Selective | `SORA MART visual owner` | `visual_only_props` | do not replace SORA MART POS/state |
| `vehicles` | 4 | `covered` | P4 - Deferred | `V05 Kenney vehicle replacement` | `reference_only` | V05 already owns 42 vehicles |
| `other_visual` | 22 | `reference_only` | P5 - Hold | `catalog owner pending` | `catalog_only` | no target until scene/SORA gap is confirmed |

## 3. Source Scene Baseline (`NTR_RENDER_BASELINE.json`)

| Scene | GameObjects | Lights | Reflection Probes | Light Probe Groups | Fog / Skybox |
|---|---:|---:|---:|---:|---|
| `level0` | 647 | 0 | 0 | 0 | Fog `0`, None |
| `level1` | 364 | 11 | 7 | 1 | Fog `0`, None |
| `level2` | 6,187 | 10 | 6 | 0 | Fog `1`, Skybox GUID `c146178e...` |

## 4. Curated Vertical-Slice Shortlist (Task 4 Candidates)

Selected `12` high-value `Environment` prop entries (zero source `.cs`/`.dll` scripts) for URP Lit pilot staging:

| ID | Group | Unity Type | Source Asset | GUID | Scene | PBR Maps | Target SORA Owner |
|---|---|---|---|---|---|---|---|
| `NTR-VS-01` | `street_furniture` | `Mesh` | `Mesh/Lamp_01_LOD0.asset` | `66ba0cb7d7891a943aba430e8b9493f5` | `level2` | albedo, ao, emission, mask_or_metallic_smoothness, normal | `SoraCityStreetProps` |
| `NTR-VS-02` | `street_furniture` | `Mesh` | `Mesh/Lamp_03_LOD0.asset` | `d7ecf1a46af3eb64db8d961c81d4b66a` | `level2` | albedo, ao, emission, mask_or_metallic_smoothness, normal | `SoraCityStreetProps` |
| `NTR-VS-03` | `street_furniture` | `Mesh` | `Mesh/Lamp_LED_02.asset` | `371301f356269d640becf0d6b147c3b0` | `level2` | albedo, ao, emission, mask_or_metallic_smoothness, normal | `SoraCityStreetProps` |
| `NTR-VS-04` | `street_furniture` | `Mesh` | `Mesh/Lamp_Square.asset` | `60f355335ea99e54289615f2f432fcfb` | `level2` | albedo, ao, emission, mask_or_metallic_smoothness, normal | `SoraCityStreetProps` |
| `NTR-VS-05` | `street_furniture` | `Mesh` | `Mesh/Signboard_06_LOD0.asset` | `6b66a5a648819ce48be51555f22c9f77` | `level2` | albedo, ao, emission, mask_or_metallic_smoothness, normal | `SoraCityStreetProps` |
| `NTR-VS-06` | `street_furniture` | `Material` | `Material/Signboard_01.mat` | `0eece1b0a870b6b4da03a44d7d6db970` | `level2` | albedo, ao, emission, mask_or_metallic_smoothness, normal | `SoraCityStreetProps` |
| `NTR-VS-07` | `street_furniture` | `Material` | `Material/Signboard_02.mat` | `c889ffee78af7d14e97a330b4604c3b5` | `level2` | albedo, ao, emission, mask_or_metallic_smoothness, normal | `SoraCityStreetProps` |
| `NTR-VS-08` | `street_furniture` | `Material` | `Material/Bicycle.mat` | `b03288b8be6ca0a428a8b417c1035d13` | `level2` | albedo, ao, mask_or_metallic_smoothness, normal | `SoraCityStreetProps` |
| `NTR-VS-09` | `street_furniture` | `Material` | `Material/Dumpster.mat` | `3cf39d1ae34dbab4f80ff40a4d3ccb69` | `level2` | albedo, ao, mask_or_metallic_smoothness, normal | `SoraCityStreetProps` |
| `NTR-VS-10` | `retail_cafe_props` | `Material` | `Material/Cafe_Table.mat` | `cd2018f0fc54cd648953c6bd7945f897` | `level2` | albedo, ao, mask_or_metallic_smoothness, normal | `SoraMartVisuals / SoraCityStreetProps` |
| `NTR-VS-11` | `retail_cafe_props` | `Material` | `Material/Showcase_Cafe_01.mat` | `72f5f5c40144f1b4886c2ff1269b2754` | `level2` | albedo, ao, emission, mask_or_metallic_smoothness, normal | `SoraMartVisuals / SoraCityStreetProps` |
| `NTR-VS-12` | `vegetation` | `Mesh` | `Mesh/Plant 01.asset` | `0a52a524d610e5c4fae92ff43a74b030` | `level1` | opacity | `SoraCityStreetProps` |

### Companion Utility Props (`Dependency` Scope — Not Counted as Environment)

| ID | Scope | Source Asset | GUID | Scene | PBR Maps | Notes |
|---|---|---|---|---|---|---|
| `NTR-DEP-01` | `Dependency` | `Mesh/Post_01_LOD0.asset` | `f3bb64a0cc3c3f244b086a42057e867c` | `level2` | albedo, ao, mask_or_metallic_smoothness, normal | SoraCityStreetProps (after Dependency closure check) |
| `NTR-DEP-02` | `Dependency` | `Mesh/Wires_01_LOD0.asset` | `0d595c8a72597e748bbeb45b8cc02661` | `level2` | albedo, ao, mask_or_metallic_smoothness, normal | SoraCityStreetProps (after Dependency closure check) |
| `NTR-DEP-03` | `Dependency` | `Mesh/Flowers_01_LOD0.asset` | `24c09c055a3883f4fa037db0bd7becaa` | `level2` | albedo, normal, other | SoraCityStreetProps (after Dependency closure check) |

## 5. Verification & Gate Status

| Check | Status | Details |
|---|---|---|
| Source Unity Capture (`2022.3.33f1c1`) | `BLOCKED_MISSING_SOURCE_EDITOR` | Unity `2022.3.33f1c1` not installed locally; see `Artifacts/NTREnvironmentAudit/Logs/source-qa-2022.3.33f1c1.log` |
| SORA Unity Import (`6000.3.7f1` / URP `17.3.0`) | `PASS` | Staged `14` vertical-slice prefabs (`staging-manifest.json`) + `40` de-batched `level2.unity` kit prefabs (`8` houses `House_01..08`, `6` `BG_House_01..06`, `Japan_Minivan`, utility poles/wires, street lamps, `Vending_Machine_01/02`, bicycles, dumpster, signboards, fences, road markings; `54` URP Lit materials, `201` textures, `0` source scripts/plugins); logs `sora-6000.3.7f1-urp17.3.0.log`, `sora-6000.3.7f1-level2-kit.log` |
| Before/After Street QA Captures | `PASS (local-only PNGs)` | `1920x1080` genuine Unity `6000.3.7f1` / `SoraPipeline` renders: catalog showcases (`extracted_houses_catalog`, `extracted_street_kit_catalog`), 3-angle neighborhood transformation (`before/after_frontage`, `before/after_corridor`, `before/after_aerial`), plus composite `ntr-level2-neighborhood-transformation-6000.3.7f1.png`; `122` collision proxies preserved |
| Unity EditMode Tests (`6000.3.7f1`) | `PASS` | `87 passed, 0 failed, 9 skipped` (`96` total; all `4` `NtrEnvironmentAuditTests` passed; `9` skipped are `NtrMasterIntegrationTests` `Assert.Ignore` for optional local character prefabs absent in the clean worktree); XML `Artifacts/NTREnvironmentAudit/Logs/sora-6000.3.7f1-editmode.xml` |
| Unity Play Mode Regression | `NOT RUN` | Pending decision to wire `ExtractedKit` into `SoraCityRuntimeWorld` |
| Windows x64 Build | `NOT RUN` | Pending runtime integration & profiling |

## 6. Local-Only Artifacts (Ignored, Not Tracked in Git)

- `Artifacts/NTREnvironmentAudit/NTR_ENVIRONMENT_MANIFEST.csv`
- `Artifacts/NTREnvironmentAudit/NTR_TEXTURE_CROSSWALK.csv`
- `Artifacts/NTREnvironmentAudit/NTR_SORA_MAP_CROSSWALK.csv`
- `Artifacts/NTREnvironmentAudit/NTR_RENDER_BASELINE.json`
- `Artifacts/NTREnvironmentAudit/NTR_ENVIRONMENT_OMITTED_REFERENCES.csv`
- `Artifacts/NTREnvironmentAudit/source-qa-report.md`
- `Artifacts/NTREnvironmentAudit/staging-manifest.json`
- `Artifacts/NTREnvironmentAudit/extracted-kit-manifest.json`
- `Artifacts/NTREnvironmentAudit/Comparison/ntr-pbr-texture-samples.png`
- `Artifacts/NTREnvironmentAudit/Comparison/ntr-sora-evidence-board.png`
- `Artifacts/NTREnvironmentAudit/Comparison/ntr-sora-comparison.json`
- `Artifacts/NTREnvironmentAudit/Comparison/sora-seg01-before-after-unity-6000.3.7f1.png`
- `Artifacts/NTREnvironmentAudit/Comparison/ntr-level2-neighborhood-transformation-6000.3.7f1.png`
- `Artifacts/NTREnvironmentAudit/Captures/ntr_kit/{extracted_houses_catalog,extracted_street_kit_catalog}_1920x1080_6000.3.7f1.{png,json}`
- `Artifacts/NTREnvironmentAudit/Captures/sora_seg01_v2/{before,after}_{frontage,corridor,aerial}_1920x1080_6000.3.7f1.{png,json}`
- `Artifacts/NTREnvironmentAudit/Logs/sora-6000.3.7f1-urp17.3.0.log`
- `Artifacts/NTREnvironmentAudit/Logs/sora-6000.3.7f1-level2-kit.log`
- `Artifacts/NTREnvironmentAudit/Logs/sora-6000.3.7f1-editmode.{xml,log}`
