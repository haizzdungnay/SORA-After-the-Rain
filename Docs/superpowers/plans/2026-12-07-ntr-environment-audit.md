# NTR Environment Audit Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build an evidence-backed NTR environment catalog, isolate source QA rendering, and produce image-backed comparison outputs before promoting any street asset into SORA.

**Architecture:** A stdlib Python auditor reads the immutable extraction manifest and writes five ignored catalog files under `Artifacts/NTREnvironmentAudit/`. A disposable source QA boundary uses the extracted Unity `2022.3.33f1c1` project only for source reference renders. SORA receives only derived, reviewed visual assets and keeps its existing V03/V05/V06 world, collision, weather and gameplay owners.

**Tech Stack:** Python 3 stdlib (`csv`, `json`, `hashlib`, `pathlib`, `argparse`, `unittest`), Unity `2022.3.33f1c1` for source QA, Unity `6000.3.7f1` with URP `17.3.0` for SORA staging, existing glTFast/SORA Editor tooling.

---

### Task 1: Deterministic source catalog and texture crosswalk

**Files:**
- Create: `Tools/audit_ntr_environment.py`
- Create: `Tools/test_audit_ntr_environment.py`
- Modify: `.gitignore`
- Generate (ignored): `Artifacts/NTREnvironmentAudit/NTR_ENVIRONMENT_MANIFEST.csv`
- Generate (ignored): `Artifacts/NTREnvironmentAudit/NTR_TEXTURE_CROSSWALK.csv`
- Generate (ignored): `Artifacts/NTREnvironmentAudit/NTR_SORA_MAP_CROSSWALK.csv`
- Generate (ignored): `Artifacts/NTREnvironmentAudit/NTR_RENDER_BASELINE.json`
- Generate (ignored): `Artifacts/NTREnvironmentAudit/NTR_ENVIRONMENT_OMITTED_REFERENCES.csv`

- [ ] **Step 1: Add the failing classifier tests.**

  Test a temporary manifest fixture with rows for each ordered rule and assert that classification is stable, one primary group is assigned per Environment row, and texture roles map as follows: `_A` → `albedo`, `_AO` → `ao`, `_MS`/`_MM` → `mask_or_metallic_smoothness`, `_N`/`_NormalGL`/`_NormalDX` → `normal`, `_E` → `emission`, otherwise `other`.

  Add a fixture check for the current extraction: 436 Environment rows, 414 named primary groups, 22 `other_visual` rows, and 1,826 Dependency rows kept out of the Environment total. The test must fail before the auditor exists.

- [ ] **Step 2: Run the focused tests and confirm failure.**

  Run:

  ```powershell
  python -m unittest Tools.test_audit_ntr_environment -v
  ```

  Expected: import/function failure because `audit_ntr_environment.py` is not implemented.

- [ ] **Step 3: Implement the minimum auditor.**

  Add CLI arguments `--root`, `--output`, `--manifest`, and `--check`. Read `Artifacts/NTR-Master-Extraction/EXTRACTION_MANIFEST.csv`; normalize paths; apply classifier version `1` in this exact order: lighting/render, street surface, architecture shell, street furniture, vegetation, retail/cafe props, vehicles, other visual. Build a GUID index from source `.meta` files without changing source files. Hash source bytes with SHA-256.

  Write deterministic UTF-8 CSV rows sorted by `category`, `primary_group`, `source_relative_path`. Include source scope, Unity type, GUID, bytes, SHA-256, primary/secondary tags, scene usage, SORA coverage, decision, license status and QA state. Build texture rows from Environment and selected scene-closed Dependency rows. Build the SORA crosswalk from fixed current owners: V03/V05/V06, `SoraCityRuntimeWorld`, `SoraCityStreetProps`, SORA MART, and `REFERENCE_ONLY` gaps.

  Write render baseline JSON with source Unity version, scene counts, fog/ambient/skybox fields, light/probe counts, lightmap list and explicit `not_verified` entries. Write omitted-reference rows for source `Scripts`, `Plugins`, `MonoBehaviour`, gameplay audio and other source-only dependencies. `--check` must exit non-zero on row-count drift, duplicate primary assignment, missing source file, or missing hash.

- [ ] **Step 4: Add explicit local-only ignore rules.**

  Add comments/rules for `/Assets/SORA/Environment/LocalImported/NTRMaster/` and `/Artifacts/NTREnvironmentAudit/`. Keep existing `/Artifacts/` protection. Never unignore raw NTR source or generated staging.

- [ ] **Step 5: Run focused tests and auditor check.**

  Run:

  ```powershell
  python -m unittest Tools.test_audit_ntr_environment -v
  python Tools/audit_ntr_environment.py --root . --check
  ```

  Expected: all focused tests pass; check reports `Environment=436`, `named=414`, `other=22`, `Dependency=1826` and writes five ignored catalogs. Save the terminal log under `Artifacts/NTREnvironmentAudit/audit.log`.

- [ ] **Step 6: Append the provenance register row without overwriting existing data.**

  Add one row with stable ID `SORA-NTR-MASTER-ENVIRONMENT-20261207` to `Docs/ASSET_REGISTER.csv`, pointing to the local extraction, catalog files and this audit report. Record owner-stated permission, `LOCAL ONLY`, commercial redistribution pending, and the exact Unity/source versions. The auditor must refuse to replace an existing row with that ID, and the test must prove all pre-existing register rows remain byte-for-byte unchanged.

- [ ] **Step 7: Commit only tracked code/tests/ignore/register changes.**

  ```powershell
  git add Tools/audit_ntr_environment.py Tools/test_audit_ntr_environment.py .gitignore Docs/ASSET_REGISTER.csv
  git commit -m "feat: catalog NTR environment assets"
  ```

  Do not stage `Artifacts/` or local staging assets.

### Task 2: Isolated source QA and genuine baseline captures

**Files:**
- Create: `Tools/prepare_ntr_environment_source_qa.py`
- Create: `Tools/NtrEnvironmentSourceQaCapture.cs.template`
- Generate (ignored): `Artifacts/NTREnvironmentAudit/QAProject/`
- Generate (ignored): `Artifacts/NTREnvironmentAudit/Captures/level0/`
- Generate (ignored): `Artifacts/NTREnvironmentAudit/Captures/level1/`
- Generate (ignored): `Artifacts/NTREnvironmentAudit/Captures/level2/`

- [ ] **Step 1: Add source QA boundary tests.**

  Test that the preparation script reads `ProjectVersion.txt` as `2022.3.33f1c1`, points at `Artifacts/NTR-Master-Extraction/UnityProject/ExportedProject`, writes a QA manifest outside SORA `Assets`, and rejects a destination under `Assets/SORA`.

- [ ] **Step 2: Implement preparation script.**

  Validate source project structure, record source `Packages/manifest.json`, create only ignored QA output folders, copy the capture template into a temporary source-project `Assets/Editor` location, and write a file inventory proving source `.cs`, `.dll` and plugin files never exist under SORA staging. Do not duplicate the 3.7 GB source tree unless the owner explicitly supplies a separate disposable copy.

- [ ] **Step 3: Implement capture template.**

  Add an Editor menu/execute method that opens `level0`, `level1` and `level2`, creates one deterministic camera per scene, fits visible renderers, captures PNGs with Unity `ScreenCapture.CaptureScreenshot`, and writes a JSON sidecar containing scene, camera/FOV, resolution, editor version, pipeline, commit, missing-reference count and capture status. Use names:

  ```text
  Artifacts/NTREnvironmentAudit/Captures/<scene>/<camera>_<resolution>_<editor>.png
  ```

  The capture must fail loudly if the scene does not open or if the image is not written. Source scripts/plugins stay in the source QA project only.

- [ ] **Step 4: Run source QA preparation and capture.**

  Run the pinned Unity `2022.3.33f1c1` Editor against the extracted source project with the generated execute method. Expected outputs: three genuine PNGs plus sidecar JSON files, one per scene, and `Artifacts/NTREnvironmentAudit/Logs/source-qa-2022.3.33f1c1.log`. If Unity is unavailable or capture fails, record `BLOCKED` with the exact log; do not substitute an unrelated screenshot.

- [ ] **Step 5: Inspect every image.**

  Use the image viewer on all three PNGs. Check that `level2` shows neighborhood/terrain, `level1` shows night interior lighting/probes, and `level0` is labeled gameplay/source reference. Record visual findings and limits in `Artifacts/NTREnvironmentAudit/source-qa-report.md`.

- [ ] **Step 6: Commit only reusable preparation/template code.**

  ```powershell
  git add Tools/prepare_ntr_environment_source_qa.py Tools/NtrEnvironmentSourceQaCapture.cs.template
  git commit -m "feat: add isolated NTR environment QA capture"
  ```

  Keep QA project, PNGs, logs and source copies ignored/local.

### Task 3: SORA map evidence and first comparison board

**Files:**
- Create: `Tools/build_ntr_sora_comparison.py`
- Create: `Tools/test_build_ntr_sora_comparison.py`
- Generate (ignored): `Artifacts/NTREnvironmentAudit/Comparison/`
- Generate (tracked after review): `Docs/StreetExterior/Reports/2026-12-07-NTR-ENVIRONMENT-AUDIT.md`

- [ ] **Step 1: Add comparison tests.**

  Assert that the comparison reads current V03/V05/V06 manifest metadata and current C# owner names, never proposes V04+V05 stacking, and assigns every NTR primary group one of `covered`, `partial`, `gap`, or `reference_only`.

- [ ] **Step 2: Build the comparison report.**

  Read the five catalog files and current SORA manifests/GLB node names. Produce a machine-readable JSON plus a Markdown table showing NTR group, SORA coverage, gap, priority, target owner and collision/render risk. Generate a simple SVG/PNG matrix from real counts and node families; label it as an offline comparison, not a Unity render.

- [ ] **Step 3: Create the first evidence board.**

  Combine the three source captures with the current SORA V03/V05/V06 node-count matrix and a texture-role chart. Include absolute artifact paths, source commit, capture metadata and `NOT RUN` fields for Unity import, Play Mode and Windows build. Do not call any group complete without a genuine capture.

- [ ] **Step 4: Review and commit the report.**

  Inspect the generated board and Markdown. Then stage only the reviewed report and image/diagram assets allowed by provenance rules:

  ```powershell
  git add Docs/StreetExterior/Reports/2026-12-07-NTR-ENVIRONMENT-AUDIT.md <reviewed-public-diagram-files>
  git commit -m "docs: publish NTR environment comparison audit"
  ```

### Task 4: SORA staging gate and verification

**Files:**
- Create (only after Tasks 1–3 pass): `Assets/SORA/Scripts/Editor/NtrEnvironmentLocalStagingMenu.cs`
- Create: `Assets/SORA/Tests/Editor/NtrEnvironmentAuditTests.cs`
- Modify only if required: `Assets/SORA/Scripts/SoraCityRuntimeWorld.cs`, `Assets/SORA/Scripts/SoraCityStreetProps.cs`

- [ ] **Step 1: Add EditMode guard tests before staging code.**

  Assert local staging has no source `.cs`, `.dll` or plugin paths; V05 remains the only replacement overlay; V06 remains additive; collision proxy count remains 122; SORA MART/POS anchors remain unique.

- [ ] **Step 2: Add minimal Editor menu.**

  Provide a menu to inspect catalog status and open the local staging folder. Do not instantiate NTR source scenes in gameplay. Any derived prefab/material import must carry a source ID and preserve `.meta` sidecars.

- [ ] **Step 3: Promote only the first reviewed prop/material batch.**

  Start with 10–15 street utility/cafe/vegetation candidates from the comparison report. Use derived URP Lit materials; preserve the existing collision owner. Capture before/after images with the required path and metadata.

- [ ] **Step 4: Run verification.**

  ```powershell
  python Tools/validate_project.py
  python Tools/audit_ntr_environment.py --root . --check
  python -m unittest Tools.test_audit_ntr_environment Tools.test_build_ntr_sora_comparison -v
  ```

  Then run Unity `6000.3.7f1` with URP `17.3.0` import/compile, EditMode tests, Play Mode regression and a Windows build only when the licensed editor/build environment is available. Save the SORA compile/test log separately at `Artifacts/NTREnvironmentAudit/Logs/sora-6000.3.7f1-urp17.3.0.log`; never merge it with the source QA log. Record actual logs and images; keep pending checks explicit.

- [ ] **Step 5: Stop at the first failed gate.**

  Mark the affected catalog row `REFERENCE_ONLY` or `BLOCKED`, preserve source/manual data, and do not promote more assets until the failure has a reproducible fix.

