# NTR environment audit and SORA mapping

**Date:** 2026-12-07  
**Status:** Design approved by owner; implementation not started.  
**Scope:** classify NTR Master environment assets, compare them with the current SORA 3D neighborhood, and deliver a staged completion path.

## Problem

NTR Master extraction contains a usable neighborhood, props, textures, baked lighting and render dependencies. SORA already has a separate V03/V05/V06 neighborhood with its own collision, rain, POS and gameplay bootstrap. Copying the source scenes wholesale would duplicate geometry, import Unity `2022.3.33f1c1` scripts/plugins into Unity `6000.3.7f1`, and risk resetting the playable world.

The work therefore needs two outputs:

1. an evidence-backed catalog that says what each NTR asset is and whether SORA already covers it;
2. a gradual integration path that improves SORA's streets, props, materials and lighting without replacing working gameplay systems.

## Goals

- Classify source assets into street surface, architecture, street furniture, vegetation, retail/cafe props, vehicles and lighting/render.
- Pair environment assets with scene usage, source GUID, SHA-256, texture role and license/provenance.
- Compare semantic coverage against current SORA V03/V05/V06 GLBs, `SoraCityRuntimeWorld`, `SoraCityStreetProps` and SORA MART.
- Keep complete source scenes, scripts and plugins available for a separate local QA mirror. They must not enter SORA runtime assemblies or public distribution.
- Produce three source-reference QA views for `level0`, `level1` and `level2`, then promote only reviewed assets/materials into SORA staging.
- Preserve current world fallback, collision manifest, POS, twin state, save schema, asset GUIDs and manually authored data.

## Non-goals

- Do not replace SORA V03/V05/V06 with NTR `level2`.
- Do not stack V04 and V05 overlays.
- Do not import source `Scripts`, `Plugins`, `MonoBehaviour`, source gameplay audio or source scene controllers into SORA runtime.
- Do not copy NTR baked lightmaps or terrain blindly onto SORA geometry.
- Do not claim Unity compatibility, visual parity or redistribution rights before editor and license checks.

## Current evidence baseline

NTR extraction manifest reports 2,488 entries. Environment entries contain 59 scene/lightmap files, 149 meshes, 48 materials, 178 textures, one 462,827,868-byte terrain asset and one 771,745-byte NavMesh asset. Relevant render dependencies include 15 cubemaps, seven terrain layers, two render textures, eight compute shaders and source shader/post-processing files.

Source scenes have different roles:

| Scene | Source evidence | SORA use |
|---|---|---|
| `level0` | character/gameplay scene; no scene light objects; source scripts and plugins | reference only |
| `level1` | night interior; 11 lights, 7 reflection probes, light probe group, baked lightmaps | lighting/material QA reference |
| `level2` | neighborhood; 10 lights, 6 reflection probes, terrain, NavMesh, skybox, day lighting settings | street/prop/lighting QA reference |

SORA baseline already contains 23 V03 storefronts, 24 prop zones, 8 infill shells, 15 asphalt sections, a V05 replacement overlay with 60 detailed building shells and 42 Kenney vehicles, and a V06 additive facade-detail layer. SORA spawns street lamps, signals, stop signs, cones and trees through `SoraCityStreetProps`; `SoraCityRuntimeWorld` owns the V03/V05/V06 load order and 122 collision proxies.

## Taxonomy and crosswalk

The catalog uses classifier version `1`. Ordered primary rules are: `lighting_render` (scene/lightmap/probe/terrain support), `street_surface`, `architecture_shell`, `street_furniture`, `vegetation`, `retail_cafe_props`, `vehicles`, then `other_visual`. Rules match normalized manifest path and Unity type in that order. A row may have secondary tags when one source asset serves multiple roles, but it has one primary integration decision. Dependency rows are not mixed into the Environment counts; they are selected separately by scene GUID closure and recorded with their source scope.

| Primary group | NTR baseline | SORA comparison | First decision |
|---|---|---|---|
| Street surface | 62 environment rows, including road/curb/parking/floor/terrain assets | V03 already supplies asphalt and SORA owns collision | material pilot; terrain reference-only |
| Architecture shell | 208 rows covering house, wall, roof, door, window and glass | V03/V05/V06 already cover shells/facades | extract only missing detail families |
| Street furniture | 38 environment rows plus selected dependency meshes | SORA currently has Kenney lamps/signals/trees and limited utility detail | highest priority prop batch |
| Retail/cafe props | 33 rows | SORA MART owns POS and store state | promote independent visual props only |
| Vegetation | 8 environment rows plus selected dependency meshes | V03 has limited vegetation variants | add after utility props |
| Vehicles | four environment texture rows plus vehicle dependencies | V05 already has 42 vehicles | reference-only unless a specific delivery vehicle is needed |
| Lighting/render | 61 environment rows: 59 scene/lightmap files plus one terrain and one NavMesh support row; cubemap/probe/shader dependencies are separate | SORA uses URP 17.3, weather volume and dynamic city/store lights | convert settings into SORA presets; no blind lightmap copy |
| Other environment reference | 22 environment rows not assigned to an earlier group | Coverage is not assumed | keep cataloged until a scene or SORA gap gives them a target |

Texture roles are recorded as `A` albedo, `AO` ambient occlusion, `MS` metallic/smoothness, `N` normal, `E` emission, `MM` mask/mixed map, and `other`. Normal maps require Unity import verification; emission maps require an URP material test. Source material and texture bytes remain unchanged in the local mirror.

## Proposed artifacts

The first implementation phase creates local-only artifacts under `Assets/SORA/Environment/LocalImported/NTRMaster/` and `Artifacts/NTREnvironmentAudit/`:

- `NTR_ENVIRONMENT_MANIFEST.csv`: source path, destination/reference path, primary/secondary tags, Unity type, GUID, byte count, SHA-256, scene usage, SORA coverage, decision, license status and QA state.
- `NTR_TEXTURE_CROSSWALK.csv`: texture family, role, source material references, URP mapping candidate, normal/alpha/emission flags and verification state.
- `NTR_SORA_MAP_CROSSWALK.csv`: NTR group, SORA V03/V05/V06 node family, current implementation owner, gap, target staging segment and collision/render risk.
- `NTR_RENDER_BASELINE.json`: source scene counts, fog/ambient/skybox/light/probe settings, lightmap inventory, camera notes and explicit unverified fields.
- `NTR_ENVIRONMENT_OMITTED_REFERENCES.csv`: every source script/plugin/component excluded from SORA runtime and the reason.

These are five catalog files: four CSV files and one JSON file. The manifest carries license/provenance status and feeds the required `Docs/ASSET_REGISTER.csv` update; no second rights database is implied. The repository already ignores `/Artifacts/`, so all catalogs and the full extracted source under `Artifacts/NTR-Master-Extraction/` remain local-only. The source is never copied into tracked SORA `Assets`. Generated local-only staging at `Assets/SORA/Environment/LocalImported/NTRMaster/` must receive an explicit `.gitignore` rule and preserve `.meta` sidecars when Unity creates them. Only reviewed documentation, provenance rows and approved redistributable derivatives may be tracked; raw NTR source, scripts, plugins and local staging remain untracked.

## QA and data flow

1. Read extraction and source manifests; hash source files; classify rows.
2. Resolve source GUID references and scene membership without mutating source files.
3. Build three QA views inside a disposable source QA project rooted at `Artifacts/NTREnvironmentAudit/QAProject/` (source Unity `2022.3.33f1c1`), or inspect the existing extracted source project in that same isolated boundary. Source `.cs`, `.dll`, plugin and source package files never cross into SORA `Assets`, asmdefs or `Packages`; SORA staging contains derived visual assets only. Record a file-inventory proof that no source script/plugin exists under the SORA staging path and separate compile logs for source QA and SORA.
4. Capture baseline renders and record Unity version, resolution, camera, pipeline and missing-reference results.
5. Select a small SORA staging batch. Convert materials to URP Lit only in derived assets; keep source material files immutable.
6. Compare staging against the current SORA map using the crosswalk. Add visual assets through the existing world/street-prop owners and keep collision proxies explicit.
7. Promote one reviewed segment at a time. Keep the old world fallback until movement, camera, rain, Tab switch, POS, stock and save/load regression pass.

## Completion roadmap

1. **Inventory lock:** produce five catalog files (four CSV + one JSON) and update the provenance register from their license fields.
2. **Source QA:** inspect the three source scenes and capture day/night material and lighting baselines.
3. **Street prop vertical slice:** integrate 10–15 high-value items: wires, utility poles/meters, air conditioners, downpipes, lamps, signs, bicycles, dumpsters, cafe tables and vegetation.
4. **Material pilot:** test road/sidewalk, house wall/roof and lamp/sign families with URP normal, mask and emission handling.
5. **Lighting presets:** derive day (`level2`) and night/interior (`level1`) presets for existing SORA weather/volume systems.
6. **Segment promotion:** add reviewed props/materials to one SORA street segment, preserve current collision and do not duplicate V04/V05 geometry.
7. **Gameplay integration:** only after visual QA, update the existing city/street-prop owners; no second POS, world bootstrap or save state.
8. **Windows verification:** run project validator, then import/compile in Unity `6000.3.7f1` with URP `17.3.0`, record shader/plugin incompatibilities, run EditMode, Play Mode and a Windows build/profile when the owner supplies the licensed editor/build environment.

## Acceptance and rollback

Each promoted asset needs a source ID, provenance, GUID/hash, target segment, scale check, material QA image, collision decision and rollback path. Captures use `Artifacts/NTREnvironmentAudit/Captures/<scene>/<camera>_<resolution>_<editor>.png` and record scene, camera/FOV, resolution, editor, pipeline, commit and QA state. A promoted asset needs before/after Unity captures plus fallback regression evidence. A visual change is accepted only when it has a genuine Unity capture and does not break the existing fallback or gameplay regression set. If import, shader, scale, rights or performance checks fail, mark the row `REFERENCE_ONLY` or `BLOCKED` and remove only the derived staging copy; never overwrite source data or manually entered SORA data.

## Risks and limits

- NTR and SORA use different origins, scales and Unity versions.
- Baked lightmaps are tied to source geometry and are not portable by default.
- Source shader/plugin behavior may not exist in URP 17.3.
- Environment manifest names can mix visual assets with gameplay dependencies; GUID and scene-reference checks are required.
- The classifier must reconcile all 436 `Environment` rows exactly: 414 rows in the named groups above (including 61 lighting/render rows) plus 22 `other environment reference` rows. The separate 1,826-row `Dependency` scope is reported independently; selected dependency rows carry their original scope and are never silently counted as Environment rows.
- Source QA and SORA QA must have separate compile logs. A source plugin or script under SORA staging is a hard failure, even when the scene looks correct.
- Asset ownership is owner-stated and not independently verified; public redistribution remains prohibited until reviewed.
- Current catalog numbers are offline evidence, not proof of Unity import, rendering, collision or Windows performance.

