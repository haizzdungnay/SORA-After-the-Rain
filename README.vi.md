<p align="center">
  <img src="Docs/Media/GameUI/title.jpg" alt="SORA: After the Rain — màn hình tiêu đề bản Windows standalone (1600×900)" width="100%">
</p>

<h1 align="center">SORA: After the Rain</h1>

<p align="center"><strong>Hai cuộc sống. Một cửa hàng tiện lợi. Một khởi đầu mới giữa Tokyo trong mưa.</strong></p>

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
  <a href="#video--hình-ảnh-thực-tế">Video &amp; Ảnh</a> ·
  <a href="#những-gì-đã-xây-dựng">Tính năng</a> ·
  <a href="#phím-điều-khiển">Điều khiển</a> ·
  <a href="#khởi-chạy-trên-máy-cá-nhân">Cài đặt</a> ·
  <a href="#công-nghệ--kiến-trúc">Kiến trúc</a> ·
  <a href="#lộ-trình">Lộ trình</a>
</p>

---

## Video & Hình ảnh thực tế

<p align="center">
  <a href="Docs/Media/Readme/sora-gameplay-camera.mp4">
    <img src="Docs/Media/Readme/sora-gameplay-camera.webp" alt="SORA: After the Rain — Unity Play Mode xoay camera tự do 360° và chuyển góc nhìn thứ nhất phím V trước SORA MART" width="100%">
  </a>
</p>

<p align="center">
  <em>Quay trực tiếp từ Unity <code>6000.3.7f1</code> / URP <code>17.3</code> Play Mode — SORA MART trên phố hoàng hôn sau mưa, xoay camera tự do 360°, chuyển mượt góc nhìn thứ nhất bằng <strong>V</strong> và quay lại góc thứ ba.</em><br>
  <a href="Docs/Media/Readme/sora-gameplay-camera.mp4"><strong>▶ Xem / tải video gốc 720p 30fps MP4</strong></a>
  <sub>· Bản quay có sử dụng ngoại hình cục bộ <a href="Docs/CHARACTER_MODEL_LIBRARY.md">NTR Master</a> (file nhị phân nhân vật nằm ngoài Git).</sub>
</p>

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="Docs/Media/Readme/sora-heavy-rain.webp" alt="Mưa lớn và phản chiếu mặt đường ướt trước SORA MART trong Unity Play Mode" width="100%"><br>
      <strong>Mưa lớn &amp; Phản chiếu mặt đường (Unity)</strong><br>
      <sub>Thời tiết động, ánh sáng mặt đường ướt và vũng nước trước SORA MART.</sub><br>
      <a href="Docs/Media/Changelog/sora-umbrella-motion-demo.mp4">▶ Video cầm ô &amp; chuyển động MP4</a>
    </td>
    <td width="50%" align="center" valign="top">
      <a href="Docs/Media/Readme/sora-threejs-alley.mp4">
        <img src="Docs/Media/Readme/sora-threejs-alley.webp" alt="Bản nghiên cứu hẻm Tokyo sau mưa bằng Three.js quay trực tiếp từ Chrome" width="100%">
      </a><br>
      <strong>Hẻm Tokyo sau mưa (Bản nghiên cứu Three.js)</strong><br>
      <sub>Cảnh WebGL2 / Three.js <code>r187</code> độc lập quay trực tiếp từ Chrome.</sub><br>
      <a href="Docs/Media/Readme/sora-threejs-alley.mp4">▶ Xem video gốc 720p MP4</a> · <a href="Three.js/README.md">Hướng dẫn Three.js</a>
    </td>
  </tr>
</table>

### Bộ ảnh chụp thực tế trong game

<table>
  <tr>
    <td width="50%" align="center">
      <a href="Docs/Media/Alley/east.jpg"><img src="Docs/Media/Alley/east.jpg" alt="Phố hoàng hôn sau mưa và SORA MART trong Unity Play Mode 1080p" width="100%"></a><br>
      <sub><strong>Hoàng hôn sau mưa · Bộ hẻm di động</strong> — Unity Play Mode 1080p</sub>
    </td>
    <td width="50%" align="center">
      <a href="Docs/Media/Alley/storm.jpg"><img src="Docs/Media/Alley/storm.jpg" alt="Mưa lớn ban đêm trên phố Tokyo trong Unity Play Mode 1080p" width="100%"></a><br>
      <sub><strong>Mưa lớn ban đêm</strong> — Cùng góc phố ở chế độ F8 (1080p)</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center">
      <a href="Docs/Media/Alley/corner.jpg"><img src="Docs/Media/Alley/corner.jpg" alt="Hẻm dân cư Tokyo với phản chiếu phẳng trên vũng nước trong Unity Play Mode 1080p" width="100%"></a><br>
      <sub><strong>Hẻm dân cư &amp; Phản chiếu vũng nước</strong> — Unity Play Mode 1080p</sub>
    </td>
    <td width="50%" align="center">
      <a href="Docs/Media/Changelog/sora-visual-phase1-after-checkout.png"><img src="Docs/Media/Changelog/sora-visual-phase1-after-checkout.png" alt="Bên trong SORA MART khu quầy thu ngân và kệ hàng" width="100%"></a><br>
      <sub><strong>Nội thất &amp; Quầy thu ngân SORA MART</strong> — 147 nguồn model có giấy phép</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center">
      <a href="Docs/Media/Changelog/sora-visual-phase1-after-front.png"><img src="Docs/Media/Changelog/sora-visual-phase1-after-front.png" alt="Mặt tiền SORA MART với ánh sáng Trilight và giá ô ngoài cửa" width="100%"></a><br>
      <sub><strong>Mặt tiền &amp; Giá để ô ngoài cửa</strong> — Tinh chỉnh ánh sáng Trilight pha 1</sub>
    </td>
    <td width="50%" align="center">
      <a href="Docs/Media/GameUI/guide.jpg"><img src="Docs/Media/GameUI/guide.jpg" alt="Bảng hướng dẫn phím điều khiển UI Toolkit bản Windows standalone 1600x900" width="100%"></a><br>
      <sub><strong>Bảng hướng dẫn trong game (UI Toolkit)</strong> — Windows standalone 1600×900</sub>
    </td>
  </tr>
</table>

---

## Giới thiệu

**SORA: After the Rain** là dự án game indie góc nhìn thứ ba, kết hợp quản lý cửa hàng tiện lợi và mô phỏng đời sống tại một khu phố Tokyo trong mưa. **Tei Toshiharu (丁俊陽)** và **Tei Akiko (明子)** là hai anh em sinh đôi 18 tuổi, vừa rời quê lên Tokyo học năm nhất đại học. Công việc làm thêm chung tại **SORA MART** mở ra những ca làm đời thường, các mối quan hệ với khách hàng và drama phát triển dần.

Nguyên tắc thiết kế cốt lõi:

- **Dùng chung kinh tế cửa hàng:** Tiền, hàng tồn, đợt giao hàng và tiến trình nhiệm vụ giữ nguyên khi đổi nhân vật.
- **Ranh giới POS an toàn:** Hóa đơn nháp không trừ tiền/kho trước khi xác nhận; đổi nhân vật hoặc hủy sẽ xóa nháp, tuyệt đối không tính tiền hai lần.
- **Quan hệ tách biệt:** Độ quen biết và tin cậy với khách hàng được lưu riêng cho từng anh em.
- **Phát triển dựa trên bằng chứng:** Phân biệt rõ kết quả kiểm tra tĩnh CI, EditMode test, Play Mode và bản build Windows.

**Chủ dự án:** [Đinh Tuấn Dương / haizzdungnay](https://github.com/haizzdungnay) · Phát triển có AI hỗ trợ · Windows PC trước, mobile sau.

[Tài liệu thiết kế (GDD v0.4)](Docs/GAME_DESIGN_DOCUMENT_v0.4.md) · [Kiến trúc](Docs/ARCHITECTURE.md) · [Lộ trình](Docs/ROADMAP_GITHUB.md) · [Changelog](CHANGELOG.md) · [Hướng dẫn phố sau mưa](Docs/StreetExterior/ThreeJS-Alley.md) · [Portfolio](Docs/PORTFOLIO.md)

---

## Những gì đã xây dựng

| Hệ thống | Triển khai hiện tại | Trạng thái nghiệm thu |
|---|---|---|
| **Hai nhân vật chính** | Hai controller; `Tab` đổi điều khiển không tạo lại nhân vật; người kia tự di chuyển giữa các điểm làm việc; `M` / `1–4` chọn ngoại hình cục bộ [NTR Master](Docs/CHARACTER_MODEL_LIBRARY.md) (Ren, Kevin, Shinano Cloth, Shinano Servant) | Đã xác minh 100 lần đổi bằng kịch bản trong Play Mode; gói NTR cục bộ nằm ngoài Git |
| **Camera tự do & góc nhìn thứ nhất** | Xoay tự do 360°, lăn chuột thu phóng, tránh vật cản, nhấn `V` đổi mượt góc thứ ba / thứ nhất (giữ hướng nhìn & zoom), giữ `Alt` để hiện con trỏ | Đã kiểm chứng chuyển góc bằng kịch bản ở Play Mode và Windows player; chờ đánh giá cảm giác chuột thật |
| **Nghiệp vụ cửa hàng & POS** | POS nháp/xác nhận/hủy an toàn, nhận hàng, xếp kệ, kiểm kê, tổng kết cuối ca | Đạt EditMode & Play Mode kịch bản; sổ cái hóa đơn bền vững đang lên kế hoạch |
| **Hoàn thiện bán lẻ SORA MART** | 147 nguồn model có giấy phép (104 mặt hàng đóng gói có texture), bố trí 6 dãy kệ, ánh sáng Trilight, tách vật liệu sàn/tường, sửa bóng tiếp xúc & viền kệ | [Báo cáo hoàn thiện bán lẻ](Docs/StreetExterior/Reports/2026-11-12-SORA-MART-RETAIL-FINISH.md) · [Visual phase 1](Docs/StreetExterior/Reports/2026-11-16-VISUAL-PHASE1.md) |
| **Phố Tokyo & thời tiết động** | Bộ hẻm di động chuyển thể từ Three.js (35 prefab, 62 texture, bầu trời hoàng hôn HDR, phản chiếu phẳng); tùy chọn khu phố 9 block H2; thời tiết `F8` Saltline, vũng nước, tia nước bắn theo bước chân & giá ô ngoài cửa (`E`) | [Hướng dẫn Alley](Docs/StreetExterior/ThreeJS-Alley.md) (~67–70 FPS đo ở 1080p Play Mode trên RTX 3050 Laptop) · [Thời tiết](Docs/StreetExterior/Reports/2026-11-12-SALTLINE-WEATHER.md) · [Ô tùy chọn](Docs/UMBRELLA_OPTIONAL_REPORT_2026-11-16.md) · [Chuyển động](Docs/CHARACTER_WEATHER_MOTION_REPORT_2026-11-13.md) |
| **Giao diện UI Toolkit** | Màn hình tiêu đề nền hẻm Tokyo, HUD trực tiếp, bảng phím (`F1`), bảng thời tiết (`F8`), menu ngoại hình (`M`) | Đã chụp xác minh trên bản Windows standalone (`1600×900`) |
| **Quan hệ & Save/Load** | 3 khách trưởng thành placeholder tách riêng familiarity/trust cho mỗi nhân vật; JSON schema 1 (`F5`/`F9`) lưu cửa hàng, vị trí, ngoại hình, thời tiết và ô | Đạt EditMode & Play Mode kịch bản; ghi nguyên tử & migration đang lên kế hoạch |

> **Còn trong lộ trình:** AI thực sự làm việc cửa hàng cho nhân vật còn lại, hàng đợi khách, quest/hội thoại phân nhánh, cốt truyện đầy đủ, đo hiệu năng đa cấu hình và rà soát giấy phép thương mại.

---

## Phím điều khiển

| Phím | Tác dụng |
|---|---|
| `Enter` / `M` / `1–4` | Vào ca / tiếp tục · mở menu ngoại hình · chọn ngoại hình |
| `WASD` / `Ctrl` / `Shift` | Di chuyển · bật/tắt đi chậm · giữ để chạy nhanh |
| `Space` / `Q` / `R` | Nhảy · xoay trái / phải tại chỗ |
| `Di chuột` / `Con lăn` | Xoay tự do 360° · thu phóng ở góc thứ ba |
| `V` | Chuyển đổi góc nhìn thứ ba và thứ nhất (giữ hướng & zoom) |
| `Giữ Alt` | Hiện con trỏ để bấm nút trên HUD (kể cả đổi góc nhìn) |
| `C` / `Nhấn con lăn` | Căn camera về hướng nhân vật |
| `Tab` | Đổi nhân vật điều khiển (hủy hóa đơn POS nháp) |
| `E` | Tương tác; quét hàng / xác nhận POS; lấy / trả ô ngoài giá |
| `1` / `2` / `3` | Chọn câu thoại |
| `F1` / `H` / `F8` | Bảng phím · ẩn/hiện HUD · thời tiết & hoàng hôn sau mưa |
| `F5` / `F9` / `Esc` | Lưu nhanh · tải nhanh · mở menu, quay lại hoặc hủy |

---

## Công nghệ & Kiến trúc

| Lớp | Công nghệ |
|---|---|
| Engine | Unity 6.3 LTS · `6000.3.7f1` |
| Ngôn ngữ / Đồ họa | C# · Universal Render Pipeline `17.3.0` · glTFast `6.20.0` |
| Nền tảng đầu tiên | Windows x64 |
| Điều khiển / UI | `CharacterController` · Input Manager cũ · UI Toolkit |
| Lưu trữ | JSON schema 1 với `JsonUtility` |
| Kiểm thử & CI | Kiểm tra tĩnh Python · 9 bộ EditMode tests (Unity Test Framework `1.6.0`) · GitHub Actions |
| Nghiên cứu Web | Three.js `0.187.0` / WebGL2 độc lập |
| Pipeline asset | Git LFS · Blender `5.2.3 LTS` |

```mermaid
flowchart TD
    Editor["Editor Scene Generator"] --> Core["SoraDemoCore"]
    Core --> UI["SoraGameUI (UI Toolkit)"]
    Core --> World["SoraDemoWorld"]
    Core --> State["SoraSaveData (Schema-1 JSON)"]
    World --> Twins["SoraDemoCharacter (Hai anh em)"]
    World --> Camera["SoraThirdPersonCamera (Góc 3 / Góc 1)"]
    World --> Env["SORA MART + Alley / Khu phố tùy chọn"]
    World --> Weather["SoraWeather & SoraWetSurfaces"]
    World --> Interact["Vật tương tác & Khách hàng"]
    Core -->|"chọn nhân vật đang điều khiển"| Twins
    Core -->|"chuyển mục tiêu khi Tab"| Camera
    State -->|"F5 / F9 lưu & tải nhanh"| Disk["File Save cục bộ"]
```

*`SoraDemoCore` hiện còn đảm nhiệm nhiều vai trò prototype; việc tách service được ghi trong [Docs/ARCHITECTURE.md](Docs/ARCHITECTURE.md).*

---

## Khởi chạy trên máy cá nhân

Cài Git, **Git LFS**, Python 3, Unity Hub và **Unity Editor `6000.3.7f1`** (cài thêm Windows Build Support nếu muốn build).

```powershell
git clone https://github.com/haizzdungnay/SORA-After-the-Rain.git
cd SORA-After-the-Rain
git lfs pull
python Tools/validate_project.py
```

1. Trong Unity Hub, chọn **Add project from disk** và trỏ tới thư mục vừa clone.
2. Mở bằng **`6000.3.7f1`** và đợi import package.
3. Chạy **SORA → 0. Configure Prototype Project**, sau đó **SORA → 1. Generate Demo Scene**.
4. Đảm bảo gói nhân vật cục bộ [NTR Master](Docs/CHARACTER_MODEL_LIBRARY.md) đã đặt tại `Assets/SORA/Characters/LocalImported/NTRMaster/` (bắt buộc để chơi).
5. *(Tùy chọn)* Với các file ZIP bản đồ riêng của chủ dự án, chạy `python Tools/StreetExterior/install_private_city.py`.
6. Chọn **SORA → 6. Play Demo** (hoặc nhấn **F6**) để mở `Assets/SORA/Scenes/SORA_Prototype.unity` và vào Play Mode.
7. Nhấn **V** để đổi góc nhìn, mở **F8 → Sau mưa · Hoàng hôn** để xem cảnh phố sau mưa.

> Nếu không nhận phím, chỉnh **Active Input Handling** sang **Input Manager (Old)** hoặc **Both**. Xem thêm xử lý lỗi tại [README_START_HERE.md](README_START_HERE.md).

<details>
<summary><strong>Chạy bản hẻm Three.js độc lập trên trình duyệt</strong></summary>

Cần Node.js (npm), Python 3 và trình duyệt hỗ trợ WebGL2 (`EXT_color_buffer_float`).

```powershell
Set-Location Three.js
npm ci
npm start
```

Mở `http://127.0.0.1:4173/`. Chạy độc lập với Unity. Xem [Three.js/README.md](Three.js/README.md).

</details>

<details>
<summary><strong>Chạy Test batch, Build Windows &amp; Cấu trúc thư mục</strong></summary>

Đóng cửa sổ Unity Editor trước khi chạy lệnh batch:

```powershell
./Tools/Test-SORA.ps1
./Tools/Build-SORA.ps1 -SmokeOnly
./Tools/Build-SORA.ps1
```

Dùng `-UnityExe` nếu Unity cài ở đường dẫn khác. File xuất ra nằm tại `Builds/Windows/SORA_After_the_Rain.exe`.

| Hạng mục | Trạng thái |
|---|---|
| Cấu trúc, manifest, GUID & vệ sinh repo (`Tools/validate_project.py`) | **ĐẠT** (local & GitHub Actions) |
| Các bộ EditMode tests (9 file test, Unity Test Framework `1.6.0`) | Lần chạy Editor gần nhất được ghi nhận (15/12/2026, [báo cáo Alley](Docs/StreetExterior/ThreeJS-Alley.md)): **91 đạt, 0 lỗi, 9 bỏ qua** (thiếu asset tùy chọn) |
| Play Mode & bản build Windows x64 | Đã kiểm chứng cục bộ theo kịch bản ([Alley](Docs/StreetExterior/ThreeJS-Alley.md), [Mưa lớn](Docs/StreetExterior/Reports/2026-11-13-HEAVY-RAIN-STOREFRONT.md), [Bán lẻ](Docs/StreetExterior/Reports/2026-11-12-SORA-MART-RETAIL-FINISH.md)); chờ QA thủ công & đo đa máy |
| CI Unity có bản quyền | Thủ công, opt-in trên `main` tin cậy; chưa kích hoạt ([CI_SETUP.md](Docs/CI_SETUP.md)) |

| Đường dẫn | Vai trò |
|---|---|
| `Assets/SORA/Scripts/` | Mã runtime prototype (`Sora.Demo`) |
| `Assets/SORA/Scripts/Editor/` | Cấu hình URP, sinh scene, review & build (`Sora.Demo.Editor`) |
| `Assets/SORA/Tests/Editor/` | 9 bộ EditMode tests (`Sora.Demo.EditModeTests`) |
| `Assets/SORA/Alley/` & `Assets/SORA/Resources/` | Bộ GLB Alley di động, 35 prefab, 62 texture, UI & thời tiết |
| `Three.js/` | Bản nghiên cứu hẻm Tokyo Three.js `r187` độc lập |
| `Tools/`, `.github/` | Script kiểm tra, cài đặt, build, CI tĩnh & template PR |
| `Docs/` | GDD, kiến trúc, lộ trình, báo cáo hình ảnh & sổ nguồn asset |

Danh sách kiểm tra thủ công: [Docs/TEST_CHECKLIST.md](Docs/TEST_CHECKLIST.md).

</details>

---

## Lộ trình

1. **QA thủ công & cảm giác camera** — đi thử toàn bộ bằng bàn phím/chuột thật, kiểm va chạm trong cửa hàng và đo hiệu năng trên nhiều máy.
2. **Độ tin cậy nghiệp vụ & Save** — mã hóa đơn POS bền vững, chống ghi trùng, ghi file nguyên tử và migration schema.
3. **Cửa hàng sống động** — AI làm việc thật cho nhân vật phụ, hàng đợi khách, nhiệm vụ phân nhánh và vòng lặp ca làm trọn vẹn.
4. **Đồ họa & Cốt truyện hoàn chỉnh** — dàn nhân vật anime có bản quyền gốc, diễn xuất riêng, dãy phố Tokyo hoàn thiện và kịch bản đầy đủ.

Xem chi tiết tại [Docs/ROADMAP_GITHUB.md](Docs/ROADMAP_GITHUB.md).

---

## Đóng góp, Ghi nhận & Quyền sử dụng

Đọc [CONTRIBUTING.md](CONTRIBUTING.md) và [AGENTS.md](AGENTS.md) trước khi chỉnh sửa. Tuyệt đối không commit thông tin đăng nhập, license Unity, thư mục cache hoặc asset bên thứ ba chưa có quyền phân phối.

Chủ dự án định hướng và cung cấp baseline; AI hỗ trợ triển khai, tài liệu và tự động hóa quy trình. Review của con người và nghiệm thu Unity thực tế luôn bắt buộc. Nguồn gốc và thông báo bên thứ ba được ghi tại [Docs/ASSET_REGISTER.csv](Docs/ASSET_REGISTER.csv). Các gói riêng tư cục bộ (gồm NTR Master và hình học thành phố dẫn xuất từ AFX) không đưa lên Git công khai.

**Chưa chọn giấy phép phân phối chung cho toàn bộ dự án.** Repo công khai không đồng nghĩa cấp giấy phép mã nguồn mở. Các thư viện và asset bên thứ ba giữ giấy phép riêng của chúng.
