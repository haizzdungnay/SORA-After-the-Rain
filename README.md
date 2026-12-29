<p align="center">
  <img src="Docs/Media/GameUI/title.jpg" alt="SORA: After the Rain — Windows standalone title screen (1600×900)" width="100%">
</p>

<h1 align="center">SORA: After the Rain</h1>

<p align="center"><strong>Two lives. One convenience store. A new beginning in rainy Tokyo.</strong></p>

<p align="center">
  <a href="README.md">English</a> ·
  <a href="README.vi.md">Tiếng Việt</a> ·
  <a href="README.ja.md">日本語</a>
</p>

<p align="center">
  <a href="https://github.com/haizzdungnay/SORA-After-the-Rain/actions/workflows/sora-static-check.yml">
    <img src="https://github.com/haizzdungnay/SORA-After-the-Rain/actions/workflows/sora-static-check.yml/badge.svg?branch=main" alt="Offline CI">
  </a>
  <img src="https://img.shields.io/badge/Unity-6000.3.7f1-191c27?style=flat-square&logo=unity&logoColor=white" alt="Unity 6000.3.7f1">
  <img src="https://img.shields.io/badge/URP-17.3.0-526e9b?style=flat-square" alt="URP 17.3.0">
  <img src="https://img.shields.io/badge/Platform-Windows%20x64-0078d4?style=flat-square&logo=windows&logoColor=white" alt="Windows x64">
  <img src="https://img.shields.io/badge/Stage-Playable%20Prototype-cf9a68?style=flat-square" alt="Playable Prototype">
</p>

<p align="center">
  <a href="#gameplay-showcase">Showcase</a> ·
  <a href="#whats-built">Features</a> ·
  <a href="#controls">Controls</a> ·
  <a href="#run-locally">Quick Start</a> ·
  <a href="#tech-stack--architecture">Architecture</a> ·
  <a href="#roadmap">Roadmap</a>
</p>

---

## Gameplay Showcase

<p align="center">
  <a href="Docs/Media/Readme/sora-gameplay-camera.mp4">
    <img src="Docs/Media/Readme/sora-gameplay-camera.webp" alt="SORA: After the Rain — Unity Play Mode free-look 360° orbit and first-person V switch outside SORA MART" width="100%">
  </a>
</p>

<p align="center">
  <em>Genuine Unity <code>6000.3.7f1</code> / URP <code>17.3</code> Play Mode capture — SORA MART on the after-rain twilight street, 360° free-look orbit, seamless <strong>V</strong> first-person switch, and return to third-person.</em><br>
  <a href="Docs/Media/Readme/sora-gameplay-camera.mp4"><strong>▶ Watch / download full 720p 30fps MP4</strong></a>
  <sub>· Preview includes local <a href="Docs/CHARACTER_MODEL_LIBRARY.md">NTR Master</a> character appearances (binaries kept out of Git).</sub>
</p>

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="Docs/Media/Readme/sora-heavy-rain.webp" alt="Heavy rain and wet asphalt reflections outside SORA MART in Unity Play Mode" width="100%"><br>
      <strong>Heavy Rain &amp; Wet Reflections (Unity)</strong><br>
      <sub>Dynamic weather, wet film lighting, and puddle reflections outside SORA MART.</sub><br>
      <a href="Docs/Media/Changelog/sora-umbrella-motion-demo.mp4">▶ Umbrella &amp; Locomotion MP4</a>
    </td>
    <td width="50%" align="center" valign="top">
      <a href="Docs/Media/Readme/sora-threejs-alley.mp4">
        <img src="Docs/Media/Readme/sora-threejs-alley.webp" alt="Standalone Three.js Tokyo alley after rain walkthrough captured in Chrome" width="100%">
      </a><br>
      <strong>Tokyo Alley After Rain (Three.js Study)</strong><br>
      <sub>Original standalone WebGL2 / Three.js <code>r187</code> alley study captured in Chrome.</sub><br>
      <a href="Docs/Media/Readme/sora-threejs-alley.mp4">▶ Watch full 720p MP4</a> · <a href="Three.js/README.md">Three.js Guide</a>
    </td>
  </tr>
</table>

### Real In-Game Screenshots

<table>
  <tr>
    <td width="50%" align="center">
      <a href="Docs/Media/Alley/east.jpg"><img src="Docs/Media/Alley/east.jpg" alt="After-rain dusk street and SORA MART in Unity Play Mode 1080p" width="100%"></a><br>
      <sub><strong>After-Rain Dusk · Portable Alley Kit</strong> — Unity Play Mode 1080p</sub>
    </td>
    <td width="50%" align="center">
      <a href="Docs/Media/Alley/storm.jpg"><img src="Docs/Media/Alley/storm.jpg" alt="Heavy rain at night on the SORA Tokyo street in Unity Play Mode 1080p" width="100%"></a><br>
      <sub><strong>Heavy Rain at Night</strong> — Same street under F8 storm preset (1080p)</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center">
      <a href="Docs/Media/Alley/corner.jpg"><img src="Docs/Media/Alley/corner.jpg" alt="Tokyo residential alley with planar puddle reflections in Unity Play Mode 1080p" width="100%"></a><br>
      <sub><strong>Residential Alley &amp; Planar Reflections</strong> — Unity Play Mode 1080p</sub>
    </td>
    <td width="50%" align="center">
      <a href="Docs/Media/Changelog/sora-visual-phase1-after-checkout.png"><img src="Docs/Media/Changelog/sora-visual-phase1-after-checkout.png" alt="SORA MART interior checkout and retail shelves" width="100%"></a><br>
      <sub><strong>SORA MART Interior &amp; Checkout</strong> — 147 active licensed model sources</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center">
      <a href="Docs/Media/Changelog/sora-visual-phase1-after-front.png"><img src="Docs/Media/Changelog/sora-visual-phase1-after-front.png" alt="SORA MART storefront Trilight lighting and outdoor umbrella rack" width="100%"></a><br>
      <sub><strong>Storefront Lighting &amp; Umbrella Rack</strong> — Trilight phase 1 pass</sub>
    </td>
    <td width="50%" align="center">
      <a href="Docs/Media/GameUI/guide.jpg"><img src="Docs/Media/GameUI/guide.jpg" alt="UI Toolkit in-game controls overlay on Windows standalone 1600x900" width="100%"></a><br>
      <sub><strong>In-Game Controls Guide (UI Toolkit)</strong> — Windows standalone 1600×900</sub>
    </td>
  </tr>
</table>

---

## About

**SORA: After the Rain** is an independent third-person convenience-store and life-simulation project set in a rainy Tokyo neighborhood. **Tei Toshiharu (丁俊陽)** and **Tei Akiko (明子)** are 18-year-old university freshman twins newly arrived from the countryside. A shared part-time job at **SORA MART** becomes the stage for everyday shifts, customer relationships, and gradually unfolding drama.

Core design principles:

- **One shared economy:** Cash, inventory, deliveries, and shift/quest progress survive every character swap.
- **Safe POS boundaries:** Draft sales never charge customers prematurely; switching characters or cancelling discards pending drafts and prevents double-charging.
- **Independent social lives:** Customer familiarity and trust are stored separately for each twin.
- **Evidence-first engineering:** Static CI, EditMode tests, Play Mode reviews, and Windows builds are tracked transparently without blurring source code and runtime acceptance.

**Project owner:** [Đinh Tuấn Dương / haizzdungnay](https://github.com/haizzdungnay) · AI-assisted development · Windows PC first, mobile later.

[Game Design Document (v0.4)](Docs/GAME_DESIGN_DOCUMENT_v0.4.md) · [Architecture](Docs/ARCHITECTURE.md) · [Roadmap](Docs/ROADMAP_GITHUB.md) · [Changelog](CHANGELOG.md) · [Alley Kit Guide](Docs/StreetExterior/ThreeJS-Alley.md) · [Portfolio Notes](Docs/PORTFOLIO.md)

---

## What's Built

| System | Implementation | Verification Status |
|---|---|---|
| **Dual protagonists** | Two controllers; `Tab` swaps without respawning; inactive twin wanders between work points; `M` / `1–4` selects local [NTR Master](Docs/CHARACTER_MODEL_LIBRARY.md) appearances (Ren, Kevin, Shinano Cloth, Shinano Servant) | 100 scripted switches verified in Play Mode; local NTR package required outside Git |
| **Free-look & 1st-person camera** | 360° free orbit, wheel zoom, obstacle cast, smooth `V` third/first-person toggle keeping heading & zoom distance, `Alt` cursor release | Scripted view switching verified in Play Mode & Windows player; physical mouse feel QA pending |
| **Store operations & POS** | Draft/confirm/cancel POS, delivery intake, shelf restocking, stock count, shift summary | EditMode & scripted Play Mode verified; persistent invoice ledger planned |
| **SORA MART retail finish** | 147 active licensed model sources (104 textured packaged goods), six-gondola layout, Trilight lighting, satin/matte material split, contact-shadow & shelf-edge occlusion fix | [Retail finish report](Docs/StreetExterior/Reports/2026-11-12-SORA-MART-RETAIL-FINISH.md) · [Visual phase 1](Docs/StreetExterior/Reports/2026-11-16-VISUAL-PHASE1.md) |
| **Tokyo street & weather** | Portable Three.js-derived Alley kit (35 prefabs, 62 textures, HDR dusk sky, planar puddle reflections); optional local 9-block H2 zoning city; Saltline `F8` weather presets, puddles, footstep splash droplets & outdoor umbrella rack (`E`) | [Alley guide](Docs/StreetExterior/ThreeJS-Alley.md) (~67–70 FPS measured at 1080p Play Mode on RTX 3050 Laptop) · [Weather](Docs/StreetExterior/Reports/2026-11-12-SALTLINE-WEATHER.md) · [Umbrellas](Docs/UMBRELLA_OPTIONAL_REPORT_2026-11-16.md) · [Motion](Docs/CHARACTER_WEATHER_MOTION_REPORT_2026-11-13.md) |
| **UI Toolkit menus & HUD** | Title screen with Tokyo alley backdrop, live HUD, controls guide (`F1`), weather panel (`F8`), appearance menu (`M`) | Verified in Windows standalone captures (`1600×900`) |
| **Social state & Save/Load** | 3 adult placeholder customers with separate familiarity/trust per twin; Schema-1 JSON (`F5`/`F9`) saving store state, positions, appearances, weather & umbrellas | Prototype verified in EditMode & scripted Play Mode; atomic writes & schema migration planned |

> **Still planned:** Actual background store-work AI for the inactive twin, customer queues, branching quest/dialogue graph, full narrative, multi-machine performance profiling, and commercial asset licensing review.

---

## Controls

| Input | Action |
|---|---|
| `Enter` / `M` / `1–4` | Start or resume the shift / open appearance menu / pick a look |
| `WASD` / `Ctrl` / `Shift` | Jog / toggle walk / hold sprint |
| `Space` / `Q` / `R` | Jump / stationary left turn / stationary right turn |
| `Mouse move` / `Wheel` | Free 360° look / zoom in third person |
| `V` | Switch between third-person and first-person (keeps heading & zoom) |
| `Hold Alt` | Release cursor to click HUD controls, including view switching |
| `C` / `Middle click` | Recenter camera behind the active character |
| `Tab` | Switch controlled twin (cancels any draft POS sale) |
| `E` | Interact; scan / confirm POS; take / return umbrella at the outdoor rack |
| `1` / `2` / `3` | Dialogue choices |
| `F1` / `H` / `F8` | Controls guide / toggle HUD / weather & after-rain sunset panel |
| `F5` / `F9` / `Esc` | Quicksave / quickload / menu, back, or cancel |

---

## Tech Stack & Architecture

| Layer | Technology |
|---|---|
| Engine | Unity 6.3 LTS · `6000.3.7f1` |
| Language / Rendering | C# · Universal Render Pipeline `17.3.0` · glTFast `6.20.0` |
| Target Platform | Windows x64 |
| Controls / UI | `CharacterController` · legacy Input Manager · UI Toolkit |
| Persistence | Schema-1 JSON via `JsonUtility` |
| Testing & CI | Python offline checks · 9 EditMode test suites (Unity Test Framework `1.6.0`) · GitHub Actions |
| Web Study | Standalone Three.js `0.187.0` / WebGL2 Tokyo alley |
| Asset Pipeline | Git LFS · Blender `5.2.3 LTS` |

```mermaid
flowchart TD
    Editor["Editor Scene Generator"] --> Core["SoraDemoCore"]
    Core --> UI["SoraGameUI (UI Toolkit)"]
    Core --> World["SoraDemoWorld"]
    Core --> State["SoraSaveData (Schema-1 JSON)"]
    World --> Twins["SoraDemoCharacter (Twins)"]
    World --> Camera["SoraThirdPersonCamera (3rd / 1st Person)"]
    World --> Env["SORA MART + Alley / Optional City"]
    World --> Weather["SoraWeather & SoraWetSurfaces"]
    World --> Interact["Store Objects & Customer Markers"]
    Core -->|"select active twin"| Twins
    Core -->|"retarget on swap"| Camera
    State -->|"F5 / F9 quicksave & load"| Disk["Local Save File"]
```

*`SoraDemoCore` currently coordinates several prototype responsibilities; extracting modular store/social/save services is on the roadmap. See [Docs/ARCHITECTURE.md](Docs/ARCHITECTURE.md).*

---

## Run Locally

Install Git, **Git LFS**, Python 3, Unity Hub, and **Unity Editor `6000.3.7f1`** (with Windows Build Support if building).

```powershell
git clone https://github.com/haizzdungnay/SORA-After-the-Rain.git
cd SORA-After-the-Rain
git lfs pull
python Tools/validate_project.py
```

1. In Unity Hub, choose **Add project from disk** and select the cloned root.
2. Open with **`6000.3.7f1`** and wait for package import.
3. Run **SORA → 0. Configure Prototype Project**, then **SORA → 1. Generate Demo Scene**.
4. Ensure the private local [NTR Master character package](Docs/CHARACTER_MODEL_LIBRARY.md) is installed under `Assets/SORA/Characters/LocalImported/NTRMaster/` (required for gameplay).
5. *(Optional)* For the owner-held private city ZIPs, run `python Tools/StreetExterior/install_private_city.py`.
6. Choose **SORA → 6. Play Demo** (or press **F6**) to open `Assets/SORA/Scenes/SORA_Prototype.unity` and enter Play Mode.
7. Press **V** to toggle first/third-person, and open **F8 → Sau mưa · Hoàng hôn** for the after-rain twilight street.

> If input does not respond, set **Active Input Handling** to **Input Manager (Old)** or **Both**. Full setup & troubleshooting: [README_START_HERE.md](README_START_HERE.md).

<details>
<summary><strong>Run the Standalone Three.js Browser Alley</strong></summary>

Requires Node.js (npm), Python 3, and a WebGL2 browser with `EXT_color_buffer_float`.

```powershell
Set-Location Three.js
npm ci
npm start
```

Open `http://127.0.0.1:4173/`. Runs independently of Unity. See [Three.js/README.md](Three.js/README.md).

</details>

<details>
<summary><strong>Batch Tests, Windows Build &amp; Repository Map</strong></summary>

Close the Unity Editor GUI before running local batch commands:

```powershell
./Tools/Test-SORA.ps1
./Tools/Build-SORA.ps1 -SmokeOnly
./Tools/Build-SORA.ps1
```

Pass `-UnityExe` if Unity is installed in a non-default location. Builds output to `Builds/Windows/SORA_After_the_Rain.exe`.

| Check | Status |
|---|---|
| Offline structure, manifest, GUIDs & repo hygiene (`Tools/validate_project.py`) | **PASS** (local & GitHub Actions) |
| EditMode test suites (9 test files, Unity Test Framework `1.6.0`) | Latest recorded Editor run (2026-12-15, [Alley report](Docs/StreetExterior/ThreeJS-Alley.md)): **91 passed, 0 failed, 9 skipped** (optional local assets) |
| Play Mode & Windows x64 standalone builds | Verified locally on scripted routes ([Alley](Docs/StreetExterior/ThreeJS-Alley.md), [Heavy Rain](Docs/StreetExterior/Reports/2026-11-13-HEAVY-RAIN-STOREFRONT.md), [Retail Finish](Docs/StreetExterior/Reports/2026-11-12-SORA-MART-RETAIL-FINISH.md)); full manual QA & multi-PC profiling pending |
| Licensed Unity CI workflow | Manual, opt-in on trusted `main`; not dispatched ([CI_SETUP.md](Docs/CI_SETUP.md)) |

| Path | Purpose |
|---|---|
| `Assets/SORA/Scripts/` | Runtime prototype (`Sora.Demo`) |
| `Assets/SORA/Scripts/Editor/` | URP setup, scene generation, reviews & build tools (`Sora.Demo.Editor`) |
| `Assets/SORA/Tests/Editor/` | 9 EditMode test suites (`Sora.Demo.EditModeTests`) |
| `Assets/SORA/Alley/` & `Assets/SORA/Resources/` | Portable Alley GLBs, 35 prefabs, 62 textures, UI & weather assets |
| `Three.js/` | Standalone Three.js `r187` Tokyo alley browser study |
| `Tools/`, `.github/` | Validation, setup, build scripts, static CI & PR templates |
| `Docs/` | GDD, architecture, roadmaps, visual reports & asset register |

Manual QA checklist: [Docs/TEST_CHECKLIST.md](Docs/TEST_CHECKLIST.md).

</details>

---

## Roadmap

1. **Manual QA & Camera Feel** — full keyboard/physical-mouse walkthrough, store collision sweep, and multi-PC frame-time profiling.
2. **Store & Save Reliability** — persistent POS invoice IDs, idempotency ledger, atomic writes, and schema migrations.
3. **A Living Convenience Store** — real inactive-twin store-work AI, customer queues, branching quests, and full shift loop.
4. **Production Art & Narrative** — licensed original anime cast, bespoke acting, finished Tokyo storefronts, and complete storyline.

Full plan: [Docs/ROADMAP_GITHUB.md](Docs/ROADMAP_GITHUB.md).

---

## Contributing, Credits & Rights

Read [CONTRIBUTING.md](CONTRIBUTING.md) and [AGENTS.md](AGENTS.md) before making changes. Never commit credentials, Unity licenses, caches, or third-party assets without redistribution rights.

The owner provides project direction and baseline assets; AI assists with implementation, documentation, and workflow automation. Human review and real Unity verification remain mandatory. Asset provenance and third-party notices are recorded in [Docs/ASSET_REGISTER.csv](Docs/ASSET_REGISTER.csv). Private local packs (including NTR Master and AFX-derived city geometry) remain outside public Git.

**No project-wide redistribution license has been selected.** Public repository visibility is not an open-source license grant. Third-party dependencies and assets retain their own licenses.
