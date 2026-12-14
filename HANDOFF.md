# SORA MART night render · 2026-12-14

Local changes on `feature/ntr-environment-audit` based on `ff1e7b5`. Open the project containing this file. The neighborhood captures use the optional local environment kit.

## Footsteps in standing water

- `SoraWetSurfaces` uses the grounded contact position for water audio, a burst of gravity-driven droplets and a ripple on the wet film. `Puddle.shader` distorts reflections at up to four recent contacts. `RainSplash.shader` draws separate highlights on the droplets. The covered apron and indoor floor stay quiet.
- `SoraStoreVisualReview` checks the first eight seconds of `-soraRainWalk` against the animation contact count and rejects new splashes on the way to the counter. Unity Play Mode recorded 14 splashes for 14 road contacts, up from 7. The next 11 contacts produced none. The final follow-camera capture has 420 distinct frames at 30 fps.
- A separate local capture at 5 m/s recorded 7 splashes for 7 steps during rain, 7 for 7 after rain and 0 for 7 on dry pavement. This diagnostic camera and sprint sequence were removed after recording. Comparison with the reference around 00:26 and 00:31 shows a visible spreading ring and droplets. Framing, pace and reflection brightness differ.
- Rechecked on Unity 6000.3.7f1 with Direct3D 11. EditMode passed 90 tests with 0 failures and 9 skips for missing optional NTR assets. Offline validation and `git diff --check` passed. The Editor Search exception recurred. Windows player and performance remain unverified.

## Street lighting and earlier weather captures

- `SoraDemoWorld` clears the camera to deep blue. `SoraCityRuntimeWorld` and `SoraNtrRuntimeDistrict` light the street. `SoraMartVisuals` lights the shop and entrance. `SoraWeatherSetup` generates `NightVolume`. Exposure stayed at +0.72 for the second comparison.
- `SoraNtrRuntimeDistrict` draws the transparent asphalt repairs below the wet film. `Puddle.shader` lifts bright reflections with one texture lookup to avoid square halos around street lamps. `RainSplash.shader` fades distant rain. `Umbrella.shader` animates drops on the folding canopy built by `SoraUmbrellaBuilder`.
- Unity 6000.3.7f1 on Direct3D 11 produced eight 1080p views. Play Mode verified four district walks, eight store walks, nine rain probes, POS, shelter, switching and save/load. The motion review recorded 372 checks and zero errors. EditMode passed 90, failed 0 and skipped 9 tests requiring optional local character prefabs.
- Run `-soraVisualReview -soraRainWalk -soraVisualOutput "<fresh folder>"` in batch mode with Direct3D 11. After C01–C04, scripted input drives the normal character controller and follow camera. The 14-second recording contains 420 frames at 1280 × 720. The review checks the umbrella opens on the street and folds by the till. The fixed-view weather review remains separate.
- Median 8-bit luma in the sampled sky changed from 39 to 27, compared with 26 in the reference at 00:00. At 00:06, window luma rose from 167 to 200 versus 220, and wet foreground luma rose from 124 to 195 versus 240. Unity camera positions and exposure stayed fixed. The reference has different framing and paving. Its reflected highlights spread further. Some characters are still placeholders.
- The district review is in `Artifacts/NTREnvironmentAudit/Captures/playmode_runtime-reviewed-20261214-final-street`. The weather review produced 90 distinct frames in `Artifacts/SaltlineWeather-reviewed-20261214-final-rain`. The motion run in `Artifacts/UmbrellaMotion/PlayMode-reviewed-20261214-motion` preceded the final puddle shader adjustment.
- Editor Search logged an indexing exception. The visual and motion logs also recorded TLS certificate errors. Both issues remain unresolved. The walk uses a fixed time step. A Windows player build, manual input check and frame-time measurements remain pending. Keep private renders and reference frames local.
