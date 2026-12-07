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

The catalog uses a deterministic first-match classifier over manifest path and Unity type. A row may have a secondary tag when one source asset serves multiple roles, but it has one primary integration decision.

| Primary group | NTR baseline | SORA comparison | First decision |
|---|---|---|---|
| Street surface | 62 environment rows, including road/curb/parking/floor/terrain assets | V03 already supplies asphalt and SORA owns collision | material pilot; terrain reference-only |
| Architecture shell | 208 rows covering house, wall, roof, door, window and glass | V03/V05/V06 already cover shells/facades | extract only missing detail families |
| Street furniture | 38 environment rows plus selected dependency meshes | SORA currently has Kenney lamps/signals/trees and limited utility detail | highest priority prop batch |
| Retail/cafe props | 33 rows | SORA MART owns POS and store state | promote independent visual props only |
| Vegetation | 8 environment rows plus selected dependency meshes | V03 has limited vegetation variants | add after utility props |
| Vehicles | four environment texture rows plus vehicle dependencies | V05 already has 42 vehicles | reference-only unless a specific delivery vehicle is needed |
| Lighting/render | 61 environment scene/lightmap rows plus cubemap/probe/shader dependencies | SORA uses URP 17.3, weather volume and dynamic city/store lights | convert settings into SORA presets; no blind lightmap copy |

Texture roles are recorded as `A` albedo, `AO` ambient occlusion, `MS` metallic/smoothness, `N` normal, `E` emission, `MM` mask/mixed map, and `other`. Normal maps require Unity import verification; emission maps require an URP material test. Source material and texture bytes remain unchanged in the local mirror.

## Proposed artifacts

The first implementation phase creates local-only artifacts under `Assets/SORA/Environment/LocalImported/NTRMaster/` and `Artifacts/NTREnvironmentAudit/`:

- `NTR_ENVIRONMENT_MANIFEST.csv`: source path, destination/reference path, primary/secondary tags, Unity type, GUID, byte count, SHA-256, scene usage, SORA coverage, decision, license status and QA state.
- `NTR_TEXTURE_CROSSWALK.csv`: texture family, role, source material references, URP mapping candidate, normal/alpha/emission flags and verification state.
- `NTR_SORA_MAP_CROSSWALK.csv`: NTR group, SORA V03/V05/V06 node family, current implementation owner, gap, target staging segment and collision/render risk.
- `NTR_RENDER_BASELINE.json`: source scene counts, fog/ambient/skybox/light/probe settings, lightmap inventory, camera notes and explicit unverified fields.
- `NTR_ENVIRONMENT_OMITTED_REFERENCES.csv`: every source script/plugin/component excluded from SORA runtime and the reason.

The full extracted source remains under `Artifacts/NTR-Master-Extraction/` and is never tracked by Git. Generated local-only staging must have a `.gitignore` rule and preserve `.meta` sidecars when Unity creates them.

## QA and data flow

1. Read extraction and source manifests; hash source files; classify rows.
2. Resolve source GUID references and scene membership without mutating source files.
3. Build three QA scenes or a separate local QA project from `level0`, `level1` and `level2`. Source scripts/plugins stay isolated there so source rendering can be inspected without compiling into SORA.
4. Capture baseline renders and record Unity version, resolution, camera, pipeline and missing-reference results.
5. Select a small SORA staging batch. Convert materials to URP Lit only in derived assets; keep source material files immutable.
6. Compare staging against the current SORA map using the crosswalk. Add visual assets through the existing world/street-prop owners and keep collision proxies explicit.
7. Promote one reviewed segment at a time. Keep the old world fallback until movement, camera, rain, Tab switch, POS, stock and save/load regression pass.

## Completion roadmap

1. **Inventory lock:** produce the four CSV/JSON catalogs and license/provenance report.
2. **Source QA:** inspect the three source scenes and capture day/night material and lighting baselines.
3. **Street prop vertical slice:** integrate 10–15 high-value items: wires, utility poles/meters, air conditioners, downpipes, lamps, signs, bicycles, dumpsters, cafe tables and vegetation.
4. **Material pilot:** test road/sidewalk, house wall/roof and lamp/sign families with URP normal, mask and emission handling.
5. **Lighting presets:** derive day (`level2`) and night/interior (`level1`) presets for existing SORA weather/volume systems.
6. **Segment promotion:** add reviewed props/materials to one SORA street segment, preserve current collision and do not duplicate V04/V05 geometry.
7. **Gameplay integration:** only after visual QA, update the existing city/street-prop owners; no second POS, world bootstrap or save state.
8. **Windows verification:** run project validator, Unity import/compile, EditMode, Play Mode and a Windows build/profile when the owner supplies the licensed editor/build environment.

## Acceptance and rollback

Each promoted asset needs a source ID, provenance, GUID/hash, target segment, scale check, material QA image, collision decision and rollback path. A visual change is accepted only when it has a genuine Unity capture and does not break the existing fallback or gameplay regression set. If import, shader, scale, rights or performance checks fail, mark the row `REFERENCE_ONLY` or `BLOCKED` and remove only the derived staging copy; never overwrite source data or manually entered SORA data.

## Risks and limits

- NTR and SORA use different origins, scales and Unity versions.
- Baked lightmaps are tied to source geometry and are not portable by default.
- Source shader/plugin behavior may not exist in URP 17.3.
- Environment manifest names can mix visual assets with gameplay dependencies; GUID and scene-reference checks are required.
- Asset ownership is owner-stated and not independently verified; public redistribution remains prohibited until reviewed.
- Current catalog numbers are offline evidence, not proof of Unity import, rendering, collision or Windows performance.

