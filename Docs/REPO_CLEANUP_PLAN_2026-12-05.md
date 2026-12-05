# Kế hoạch dọn dẹp kho lưu trữ SORA: After the Rain (2026-12-05)

**Ngày lập:** 2026-12-05  
**Nhánh làm việc gốc trước khi kiểm kê:** `feature/ntr-character-animation-local` (PR #44 đang mở)  
**Cấu hình dự án giữ nguyên:** Unity `6000.3.7f1`, URP `17.3.0`, Windows PC first, tài liệu thiết kế gốc `Docs/GAME_DESIGN_DOCUMENT_v0.4.md`.

---

## 1. Mục tiêu và phạm vi

- Giải phóng dung lượng ổ đĩa cục bộ từ các worktree cũ, bản clone Unity thử nghiệm, cache và evidence lỗi thời.
- Làm gọn danh sách nhánh local, nhánh remote trên GitHub và các PR đã lỗi thời.
- Dọn các file tạm/rác và trùng lặp đang bị track trong Git/Git LFS, chuẩn hóa `.gitignore` và cấu trúc `Docs/`, `Tools/`.
- **Không làm ảnh hưởng** tới phiên bản Unity `6000.3.7f1` / URP `17.3.0`, tính toàn vẹn `.meta`/GUID của `Assets/`, logic gameplay hoặc dữ liệu lưu trữ trong GDD v0.4.

---

## 2. Hiện trạng đo đạc ngày 2026-12-05 (Baseline)

### 2.1. Dung lượng thư mục trên đĩa (trước và sau Giai đoạn 1)

| Thư mục | Trước Giai đoạn 1 | Sau Giai đoạn 1 | Tracked trong Git | Ghi chú |
|---|---:|---:|---:|---|
| `Artifacts/` | 54,498.95 MB (247,232 files) | 5,732.91 MB (10,319 files) | 0 | Đã xóa 3 worktree + 2 bản clone Unity ngày 30/11 |
| `Library/` | 10,200.59 MB (48,898 files) | 10,200.59 MB | 0 | Cache Unity — giữ nguyên để mở Editor nhanh |
| `Builds/` | 3,472.70 MB (179 files) | 3,472.70 MB | 0 | Chứa `Builds/Windows/` ngày 2026-11-16 |
| `Data tham khảo/` | 2,666.75 MB (182 files) | 2,666.75 MB | 0 | Dữ liệu tham khảo local (gitignored) |
| `.git/` | 1,535.01 MB | — | — | Trong đó `.git/lfs/` chiếm 1,514.92 MB (323 LFS files) |
| `LocalReferenceAssets/` | 1,347.73 MB (2,211 files) | 1,347.73 MB | 0 | Nguồn model intake local (gitignored) |
| `Assets/` | 1,188.54 MB (1,317 files) | 1,188.54 MB | 787 | Gồm thêm `SoraCity/Private/` (131.10 MB) và `NTRMaster/` (688.83 MB) gitignored |
| `3dmodel 11-11/` | 551.27 MB (10 files) | 513.56 MB (9 files) | 0 | Đang untracked ở root, chưa có trong `.gitignore` |
| `3d model enviroment/` | 545.58 MB (12 files) | 545.58 MB | 10 | Có 2 ZIP private bị gitignore; 10 file tracked trong LFS |
| `3d model charater/` | 176.40 MB (6 files) | 176.40 MB | 6 | 6 gói ZIP nhân vật trong LFS |
| `ArtSource/` | 128.63 MB (249 files) | 128.63 MB | 249 | Nguồn CC0/SoraMart/overlay trong LFS |
| `Docs/` | 36.39 MB (128 files) | 36.39 MB | 128 | Tài liệu, báo cáo, media changelog |
| `Logs/` | 14.70 MB (106 files) | 14.70 MB | 0 | Log Unity local |
| `Tools/` | 0.51 MB (42 files) | 0.51 MB | 36 | Đã xóa các thư mục `__pycache__/` |
| `TestResults/` | 0.40 MB (22 files) | 0 MB | 0 | Đã xóa trong Giai đoạn 1 |
| `.pytest_cache/` | 0 MB (6 files) | 0 MB | 0 | Đã xóa trong Giai đoạn 1 |

### 2.2. Trạng thái Git và GitHub

- **Offline check (`python Tools/validate_project.py`):** `PASS` trên nhánh `feature/ntr-character-animation-local` (1,268 tracked files, 689 unique asset GUIDs).
- **Local branches:** Trước dọn có 24 nhánh; sau Giai đoạn 1 còn 4 nhánh: `main`, `develop`, `feature/character-animation` (1 commit `17ae39d` chưa merge), và `feature/ntr-character-animation-local` (PR #44 đang mở).
- **Remote `origin`:**
  - `origin/develop` đang tụt sau `origin/main` **203 commit**.
  - Có **30 remote branch** đã merge vào `origin/main` (ngoài `HEAD`, `main`, `develop`).
  - Có **2 nhánh remote chưa merge vào `origin/main`:** `origin/feature/unity-actual-city-asset-integration` (2 commit: `73192e9`, `4ecd41e`) và `origin/fix/unity-editor-startup` (1 merge commit `d3f5ca5`).
  - **PR đang mở:** PR #44 (`feature/ntr-character-animation-local` → `main`) đang hoạt động; PR #40 (Draft, `fix/rain-surface-and-shelter` → `feature/store-visual-style`) đã bị PR #43 (đã merge) thay thế.
- **Working tree local:** `ProjectSettings/ProjectSettings.asset` có diff local gỡ `SENTIS_ANALYTICS_ENABLED` trong `scriptingDefineSymbols`; `3dmodel 11-11/` đang untracked.

---

## 3. Lộ trình dọn dẹp theo giai đoạn

### Giai đoạn 1 — Dọn cục bộ an toàn `[ĐÃ HOÀN THÀNH 2026-12-05]`

Giải phóng **~48.8 GB (~47.66 GiB)** mà không thay đổi bất kỳ file tracked, `Library/`, `Builds/`, `Data tham khảo/` hay remote branch nào:

- [x] Gỡ 3 git worktree đã merge vào `main` (đã xác nhận 0 commit chưa merge và 0 diff nội dung):
  - `Artifacts/StorefrontFinish-20261130` (14,372.88 MB)
  - `Artifacts/RainFix-20261130` (6,792.73 MB)
  - `Artifacts/HeavyRainWorkspace` (7,073.78 MB)
- [x] Xóa 2 bản clone Unity thử nghiệm cũ ngày 2026-11-30 trong `Artifacts/`:
  - `Artifacts/DevEnv-20261130` (14,015.66 MB)
  - `Artifacts/RainEdge-20261130` (6,511 MB)
- [x] Xóa file tải trùng đã kiểm tra khớp SHA256 (`92D22A10628D722CE49ABD6C8851DD5EA5327EEF92002696E1B02572395528D4`):
  - `3dmodel 11-11/convenience_store_2 (1).glb` (37.71 MB)
- [x] Xóa các cache sinh lại được: `.pytest_cache/`, `Tools/__pycache__/`, `Tools/Blender/__pycache__/`, `Tools/StreetExterior/__pycache__/`, `TestResults/`.
- [x] Xóa 20 local branch đã merge vào `main` bằng `git branch -d` và chạy `git fetch --prune`.
- [x] Chạy `python Tools/validate_project.py` kiểm tra toàn vẹn offline (`PASS`).

---

### Giai đoạn 2A — Dọn ổ đĩa cục bộ còn lại `[CHỜ CHỐT]`

Mục tiêu: dọn thêm ~5.6 GB dung lượng cũ/tạm cục bộ sau khi chủ dự án xác nhận.

- [ ] **Dọn phần evidence tháng 11 trong `Artifacts/` (~2,167.77 MB):**
  - Các thư mục lớn nhất: `CharacterSelection` (1,010.66 MB), `SaltlineWeather` (322.94 MB), `RainFixEvidence-20261130` (183.86 MB), `UserModels11-11` (176.30 MB), `VisualStyleAcceptance` (104.48 MB), `StorefrontFinishEvidence-20261130` (93.66 MB), `CharacterIntake` (88.30 MB), `StoreReadiness_2026-11-16` (31.32 MB), `UmbrellaMotion` (27.23 MB), `CharacterMotion` (24.74 MB), `Character` (24.21 MB), `SweaterGirlBuild` (22.08 MB), `HeavyRainVisuals` (18.16 MB), `SoraMartFinish` (13.66 MB) và các ảnh/log lẻ ở root `Artifacts/`.
  - **Bắt buộc giữ lại:** `Artifacts/NTR-Master-Extraction/` (3,565.14 MB) cho tới khi hoàn tất PR #44.
- [ ] **Xóa `Builds/Windows/` (3,472.70 MB, build ngày 2026-11-16) và `Logs/` (14.70 MB)** nếu không cần giữ bản build cũ để kiểm tra hồi quy.
- [ ] **Xử lý thư mục `3dmodel 11-11/` (513.56 MB, 9 file untracked):**
  - Rà soát 9 file (`downtown-toronto-yonge-and-dundas.zip`, `vr-store.zip`, `convenience_store_2.glb`, `food_collection_-_game_ready.glb`, `asian_shop_pack_free_gameready.glb`, `psxps1-food-props-lowpoly.zip`, `marlboro_cigarettes_-_4096px2.glb`, `free_simple_storefront_interior_pack.glb`, `free_store_props_asset_pack.glb`): xóa các bản đã trích xuất xong vào `LocalReferenceAssets/UserModels_2026-11-11/` hoặc `ArtSource/ThirdParty/SoraMart/`, chuyển phần còn cần lưu vào `LocalReferenceAssets/`.
- [ ] **Chốt diff local trên `ProjectSettings/ProjectSettings.asset`:**
  - Quyết định revert hay đưa thay đổi gỡ `SENTIS_ANALYTICS_ENABLED` vào PR #44 (`feature/ntr-character-animation-local`).
- [ ] **Danh sách giữ nguyên mặc định (chỉ xóa khi có yêu cầu riêng):** `Library/` (10,200.59 MB), `Data tham khảo/` (2,666.75 MB), `LocalReferenceAssets/` (1,347.73 MB).

---

### Giai đoạn 2B — Dọn GitHub Remote và PRs `[CHỜ CHỐT]`

Mục tiêu: đồng bộ nhánh trên GitHub để chỉ giữ lại nhánh đang phát triển thực tế.

- [ ] **Đóng PR #40 (Draft)** (`fix/rain-surface-and-shelter` → `feature/store-visual-style`), vì nội dung đã được thay thế và merge qua PR #43.
- [ ] **Xóa 30 remote branch trên `origin` đã merge vào `origin/main`:**
  - `docs/changelog-visual-history-2026-11`
  - `docs/real-city-unity-integrated-status`
  - `feature/character-model-library`
  - `feature/character-motion-polish`
  - `feature/environment-source-sync`
  - `feature/environment-unity-local-integration`
  - `feature/gameci-automated-build`
  - `feature/heavy-rain-storefront`
  - `feature/neighborhood-v02-grid-blockout`
  - `feature/neighborhood-v03-cc0-integration`
  - `feature/neighborhood-v04-dense-nine-blocks`
  - `feature/neighborhood-v05-connected-district`
  - `feature/neighborhood-v05-kenney-car-upgrade`
  - `feature/neighborhood-v06-facade-detail`
  - `feature/protagonist-model-selection`
  - `feature/saltline-weather`
  - `feature/sora-mart-finish`
  - `feature/sora-mart-free-models`
  - `feature/sora-mart-model-shopping-list`
  - `feature/sora-mart-retail-finish`
  - `feature/store-visual-style`
  - `feature/storefront-surface-finish`
  - `feature/street-exterior-g0-audit`
  - `feature/street-exterior-rebuild-plan`
  - `feature/street-vslice-aafx-kitbash-v01`
  - `feature/tei-akiko-animation`
  - `feature/tei-akiko-model`
  - `fix/playtest-startup`
  - `fix/rain-surface-and-shelter`
  - `fix/unity-graphics-settings-bootstrap`
- [ ] **Xử lý nhánh `develop` / `origin/develop` (đang chậm 203 commit so với `main`):**
  - Chọn 1 trong 2 hướng: (a) fast-forward `develop` theo `main` nếu muốn tiếp tục dùng `develop` làm base theo `AGENTS.md`, hoặc (b) xóa `develop` và cập nhật `AGENTS.md` để chuẩn hóa quy trình branch từ `main`.
- [ ] **Quyết định giữ hay bỏ 3 nhánh chưa merge vào `main`:**
  - `feature/character-animation` (local, commit `17ae39d`: `feat(animation): add full locomotion tier to playable characters`).
  - `origin/feature/unity-actual-city-asset-integration` (commits `73192e9`, `4ecd41e` về docs/V06).
  - `origin/fix/unity-editor-startup` (merge commit `d3f5ca5`).

---

### Giai đoạn 3 — Dọn Tracked Repo và Cấu trúc (qua PR `chore/repo-cleanup`) `[KẾ HOẠCH]`

Thực hiện sau khi PR #44 được chốt/merge để tránh xung đột. Mọi thay đổi ở giai đoạn này đi qua PR riêng nhắm vào `main`.

- [ ] **Cập nhật `.gitignore`:**
  - Thêm `.pytest_cache/` (và quy tắc ignore cho thư mục staging tải về nếu cần).
- [ ] **Gỡ file tạm/rác bị track nhầm khỏi Git (giữ bản local nếu chủ dự án cần):**
  - `.claude/handoffs/2026-11-04-sora-character-next-steps-handoff.md` (ghi chú session AI cũ).
  - Xác nhận với chủ dự án về `Assets/_Recovery/` (`0.unity`, `Before_Playtest_20261109.unity` và file `.meta` từng bị commit ở `7c4191f`): nếu không còn dùng để khôi phục, gỡ khỏi Git (hoặc gitignore); nếu giữ local thì chỉ dùng `git rm --cached`.
- [ ] **Sắp xếp lại tài liệu & script staging:**
  - Chuyển `D1report.md` từ root vào `Docs/Reports/` (hoặc `Docs/`), cập nhật liên kết trong `Docs/ROADMAP_GITHUB.md` và `Docs/STREET_EXTERIOR_REBUILD_PLAN.md`.
  - Gom ~30 file plan/report đang nằm phẳng ở `Docs/` vào thư mục con hợp lý (`Docs/Reports/`, `Docs/Plans/`), **giữ nguyên đường dẫn** các file lõi mà `Tools/validate_project.py`, `README.md` và `AGENTS.md` tham chiếu (`Docs/GAME_DESIGN_DOCUMENT_v0.4.md`, `Docs/TECHNICAL_NOTES.md`, `Docs/CONTRIBUTING_AND_AI.md`, `Docs/ROADMAP_GITHUB.md`, `Docs/NEIGHBORHOOD_V05_DESIGN.md`, `Docs/ASSET_REGISTER.csv`, `Docs/ARCHITECTURE.md`).
  - Rà soát 5 file staging V03–V05 trong `Tools/Unity/` (`SoraNeighborhoodV03SceneBuilder.cs`, `SoraNeighborhoodV04BoundaryGuard.cs`, `SoraNeighborhoodV04Staging.cs`, `SoraNeighborhoodV05Staging.cs`, `SoraStreetVSliceSceneBuilder.cs`) để lưu trữ hoặc đánh dấu rõ trạng thái lịch sử.

---

### Giai đoạn 4 — Giảm trùng lặp Git LFS và Rà soát IP/Bản quyền (PR riêng) `[CẦN CHỦ DỰ ÁN PHÊ DUYỆT]`

Mục tiêu: giảm phình dung lượng checkout/clone (`.git/lfs` hiện **1,514.92 MB**) và giảm rủi ro bản quyền trên repo public.

- [ ] **Xử lý các bản sao trùng lặp trong `HEAD`:**
  - `3d model enviroment/japanese_street_at_night.glb` (106.98 MB) và `3d model enviroment/japanese_street_at_night.zip` (103.18 MB): giữ một nguồn chuẩn (ưu tiên bản nén `.zip` hoặc bản đang tham chiếu trong `Docs/ASSET_REGISTER.csv`), bỏ bản còn lại (~103–107 MB).
  - `ArtSource/Generated/V03_CC0/SORA_V03_CC0_Overlay.glb` (19.82 MB) và `ArtSource/Generated/V05_CC0/SORA_V05_Kenney_9Block_Overlay.glb` (19.70 MB) trùng SHA256 với các file cùng chức năng trong `Assets/Resources/SoraCity/Models/` (~39.52 MB trùng); `ArtSource/Generated/V04_CC0/SORA_V04_CC0_Dense_Overlay.glb` (19.32 MB) đã bị V05 thay thế. Đánh giá giữ bản `Assets/Resources/` và loại bỏ bản dư ở `ArtSource/Generated/` nếu không cần giữ snapshot trung gian.
  - `Assets/SORA/Characters/LocalImported/Citlali/Textures/Base_*.png`: có 18 file chia thành 3 nhóm trùng hệt hash (15 bản dư ≈ **29.26 MB**). Việc gộp/xóa texture trong `Assets/` **bắt buộc thực hiện bên trong Unity Editor** hoặc ánh xạ lại material để bảo toàn `.meta` và hiển thị prefab.
  - Đưa `Assets/SORA/Characters/LocalImported/MaleRover/PlayableMesh_19.asset` (1.25 MB) và `PlayableMesh_10.asset` (1.05 MB) sang LFS hoặc giữ ổn định sau khi đánh giá chi phí rewrite.
- [ ] **Rà soát tên thư mục gốc & quyền phân phối public:**
  - `3d model charater/` (176.40 MB, sai chính tả `charater`, chứa 6 gói ZIP Wuthering Waves / Genshin Impact chưa xác minh quyền phân phối công khai) và `3d model enviroment/` (sai chính tả `enviroment`).
  - Xác định rõ trên repo public chỉ nên giữ asset CC0 / CC-BY hợp lệ hoặc asset tự dựng; các gói tham khảo chưa đủ quyền phân phối nên chuyển sang local-only (`.gitignore`) và cập nhật `Docs/ASSET_REGISTER.csv`.
- [ ] **Lưu ý giới hạn lịch sử Git/LFS:**
  - Việc xóa file ở commit mới (`HEAD`) giúp **bản clone/checkout mới nhẹ hơn**, nhưng blob/LFS pointer cũ vẫn nằm trong lịch sử Git.
  - Nếu muốn thu nhỏ `.git/` hoặc dung lượng LFS trên GitHub về sau, cần một bước rewrite history riêng (`git filter-repo`) có phối hợp force-push và re-clone — chỉ thực hiện khi chủ dự án phê duyệt riêng.

---

## 4. Nguyên tắc an toàn và tiêu chí nghiệm thu

1. **Giữ nguyên toolchain:** không thay đổi Unity `6000.3.7f1`, URP `17.3.0`, không thêm package ngoài nếu không thật sự cần.
2. **Bảo toàn GUID và `.meta`:** mọi thao tác di chuyển/xóa asset trong `Assets/` phải đi kèm `.meta` tương ứng và cập nhật `Docs/ASSET_REGISTER.csv`.
3. **Kiểm tra bắt buộc trước mỗi PR:**
   - Chạy `python Tools/validate_project.py` và ghi rõ kết quả thực tế.
   - Mọi PR sửa `Assets/` hoặc `ProjectSettings/` phải chạy kiểm thử trong Unity Editor `6000.3.7f1` (compile + EditMode/Play Mode liên quan) và đính kèm log/ảnh chụp thật trước khi merge.
4. **Quy trình Git:** làm việc trên nhánh riêng, mở PR về `main` để chủ dự án duyệt và merge; không tự động merge vào `main`; không chạy các workflow Unity cần license/self-hosted runner khi chưa được cấu hình.
