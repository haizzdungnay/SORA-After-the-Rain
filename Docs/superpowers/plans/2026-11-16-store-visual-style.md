# SORA MART visual style — Implementation Plan

> **Dành cho agent triển khai:** dùng `source-command-executing-plans` để thực hiện từng gói và dừng tại các mốc nghiệm thu. Khi chủ dự án chọn cách chia việc, có thể dùng `source-command-subagent-driven-development`; không tự chuyển sang triển khai từ tài liệu này. Mọi ô dưới đây là công việc dự kiến.

**Goal:** đưa một tuyến SORA MART tới phong cách anime mưa đêm của video tham khảo: trong nhà sáng trắng ấm, ngoài trời xanh sâu, vật liệu gọn, mặt nước phản chiếu có hình, nhân vật chuyển động và được chiếu sáng nhất quán trong camera gameplay.

**Architecture:** giữ Unity/URP, thế giới và nghiệp vụ hiện có; tinh chỉnh trực tiếp các thành phần đang sở hữu ánh sáng, thời tiết, vật liệu, animation và camera. Dùng tính năng URP sẵn có trước; chỉ thêm thành phần phản chiếu phẳng nhỏ nếu cubemap không đáp ứng góc quay bắt buộc. Không tạo hệ thống look-dev hoặc cấu hình tổng quát mới.

**Tech Stack:** Unity `6000.3.7f1`, URP `17.3.0`, C#, Blender đang dùng, Unity Test Framework hiện có; Python/Pillow đã cài chỉ phục vụ bảng đối chứng local. Không dự kiến thêm package.

**Ngày:** 16/11/2026. **Trạng thái:** VIS-01 đã triển khai code/asset; VIS-00 đã có baseline/hash/test, còn nghiệm thu phím và camera gameplay. Ảnh mục 2 giữ nguồn lúc lập kế hoạch; ảnh trước–mẫu–sau mới nằm trong `Artifacts/VisualStyleAcceptance/phase1-comparison.jpg`. Xem [báo cáo giai đoạn 1](../../StreetExterior/Reports/2026-11-16-VISUAL-PHASE1.md). Chưa nghiệm thu chất lượng tổng thể theo video.

---

## 1. Chuẩn hình ảnh và phạm vi

Nguồn yêu cầu: báo cáo local `Artifacts/StoreReadiness_2026-11-16/report.md` và video chủ dự án đã chỉ định. Video dài 39.545 giây, 960 × 574, 30 fps; nội dung cảnh khoảng 0–35 giây. SHA-256: `5115247f6bbfc6dc1ae94ef306284c6b825b80e07a44d25d30e089f99538b3a2`. Vị trí file gốc nằm trong metadata local, không đưa đường dẫn riêng tư vào bản công khai.

Tập trung phần **cảm giác hình ảnh** nhìn thấy trong video; không suy ra video dùng engine, shader, ray tracing hoặc hệ thống gameplay nào. Không sao chép watermark, thương hiệu hay dùng khung video làm texture.

Phạm vi đầu tiên:

- Mặt tiền SORA MART, khoảng đường ngay trước cửa, một lối kệ, quầy và góc để ô hiện có.
- Một model nữ và một model nam hiện có để kiểm tra ánh sáng; tinh chỉnh animation sâu trước trên Chisa, sau đó hồi quy sáu model.
- Hai twin vẫn có vai trò và dữ liệu đúng GDD. Ô vẫn là lựa chọn **lấy/trả tại giá**; không tự trang bị khi trời mưa.
- Giữ POS, hàng tồn, tiền, quan hệ, camera/input và save tương thích. Mục tiêu là hình ảnh cùng tuyến chơi, không mở rộng thành phố hoặc thêm nhiệm vụ.

### Mức đạt cần hướng tới

| Thành phần | Dấu hiệu đạt ở camera gameplay | Mốc video |
|---|---|---|
| Ánh sáng | Cửa hàng trắng ấm; ngoài trời xanh đêm; mặt và silhouette người đọc được; quầy không chìm hoặc mất chi tiết vì trắng gắt | 04–10s, 14–20s |
| Vật liệu | Tường, kệ, hàng, nhân vật cùng ngôn ngữ stylized; kính và nhựa khác tường; vật thể có tiếp xúc với nền | 10–20s |
| Nước | Thấy hình vùng cửa/biển và bóng người ở góc đã chọn; chuyển động không để ảnh người đóng băng | 04–08s, 24–32s |
| Mưa/ô | Mưa có lớp trước/sau người; gợn nước không thành nhiễu phủ kín; tán ô trong và nan rõ | 00–08s, 24–32s |
| Chuyển động/camera | Đi, dừng, quay 90/180 độ, qua cửa và kệ tự nhiên; thấy được mặt/việc cần làm | 08–22s |

Không gán phần trăm giống bằng cảm tính hoặc dùng số model/test thay độ hoàn thiện. Mẫu có hàng hóa hình khối đơn giản; ưu tiên sự đồng nhất và cách chiếu sáng trước lượng chi tiết.

## 2. Bộ ảnh đối chứng

Tất cả ảnh nằm trong `Artifacts/VisualStylePlan_2026-11-16/`, được Git bỏ qua. Giữ local vì ảnh tham khảo chưa có quyền phân phối lại. `boards-manifest.json` ghi hash nguồn và ảnh ghép; `build_boards.py --verify` kiểm tra tính toàn vẹn. Các ảnh ghép giữ màu nguồn, chỉ bố trí/crop và thêm chú thích.

![01 — Ánh sáng: SORA bên trái, khung video bên phải](../../../Artifacts/VisualStylePlan_2026-11-16/01-lighting.jpg)

![02 — Nước, mưa và tán ô](../../../Artifacts/VisualStylePlan_2026-11-16/02-reflection-rain.jpg)

![03 — Chuyển động và camera](../../../Artifacts/VisualStylePlan_2026-11-16/03-motion-camera.jpg)

![04 — Bảng màu đề xuất, không phải giá trị đo HDR](../../../Artifacts/VisualStylePlan_2026-11-16/04-palette.jpg)

**Giới hạn ảnh:** nội thất 12/11 dùng nhận xét bố cục; ngoại thất 13/11 và ảnh qua kính 16/11 dùng nhận xét ánh sáng. Mọi cấu hình vẫn phải chụp lại ở VIS-00. Hai góc SORA/mẫu khác nhau, nên so chức năng vùng sáng và vật liệu, không so pixel 1:1. Demo motion SORA xuất 15 fps, video mẫu 30 fps; không suy FPS runtime từ hai file này.

Bảng màu là đề xuất sRGB: đêm `#111A40`, xanh mưa `#334887`, viền lạnh `#91BED4`, đèn kem `#FFF0C8`, tường ngà `#F2EEE2`, teal SORA `#298E9E`. Đây là hướng mỹ thuật, không phải giá trị HDR/light intensity đã đo. Giữ color space của project; kiểm tra chuyển đổi màu khi đưa vào shader.

## 3. Baseline đã kiểm tra và hệ quả kỹ thuật

| Nơi sở hữu | Hiện trạng quan sát | Hệ quả cho kế hoạch |
|---|---|---|
| `SoraDemoWorld.SetupEnvironment()` | Ambient phẳng; ánh sáng điểm tạo bởi `LightAt()` tắt shadow | Cần phân tầng sáng và chọn ít nguồn tạo bóng; tăng exposure toàn cảnh không giải quyết tiếp xúc |
| `SoraMartVisuals.TryBuild()` | Sáu đèn điểm intensity 7/range 8; đèn hắt cửa intensity 10/range 18, không shadow | Chỉnh đèn ở đúng owner; tránh chồng thêm một bộ đèn lên sáu đèn hiện có |
| `SoraWeatherSetup.Prepare()` | Neutral, exposure +0.35, contrast 12, saturation 8, bloom 0.25/threshold 1.1 | Sửa nguồn sinh Volume, không chỉ sửa Inspector rồi bị Prepare ghi đè |
| `SoraWeather` | Gắn global Volume và FXAA; mỗi frame chỉnh fog density từ rain | Mọi thay đổi fog phải cập nhật owner runtime, kiểm tra clear/rain và save cũ |
| `SoraPipeline.asset`, `SoraRenderer.asset` | HDR bật; additional-light shadow/soft shadow tắt; chưa có renderer feature | Thử shadow chọn lọc và SSAO native; để Unity ghi asset/metadata |
| `SoraWetSurfaces`, `Puddle.shader` | Film alpha và normal/ripple; probe 256, thời gian cập nhật tối đa giãn 15s khi điều kiện cho phép | Cubemap không đáp ứng phản chiếu người đúng vị trí; tránh để hình người đứng yên trong probe |
| `SoraLocalCharacterImporter` | Chuyển nguồn sang URP Lit, smoothness 0.1; validator yêu cầu đúng shader đó | Chỉnh material/lighting trước; nếu đổi shader phải sửa đúng validator và kiểm tra shader build, không xóa kiểm tra để qua test |
| `SoraUmbrellaBuilder` | Canopy alpha 0.58, smoothness 0.65, URP Lit trong suốt hai mặt; hình thực tế còn đục | Kiểm tra render state, blend/preserve specular, môi trường và sorting trước khi kết luận thiếu geometry |
| Runtime world | Cửa hàng sinh lúc chạy | Không thể bake GI trực tiếp cho geometry chưa có trong scene authoring; GI bake chỉ xét sau khi có staging/prefab phù hợp |
| GitHub | PR #36 mở; `origin/feature/character-motion-polish` tại `80e499e` chứa cập nhật ô tùy chọn | Khi triển khai, lấy base đầy đủ này hoặc nhánh đã tích hợp nó; không lấy develop cũ làm mất motion/weather |

Đây là snapshot lúc lập kế hoạch; không đóng băng công việc khác đang diễn ra. Trước VIS-00 kiểm tra lại ref, diff và file hash. Ảnh không chứng minh mọi lỗi camera/foot sliding đang tồn tại; các mục đó cần chạy xác nhận.

## 4. Trình tự và điểm bàn giao

| Gói | Phụ thuộc | Việc chính | Đầu ra nghiệm thu |
|---|---|---|---|
| VIS-00 | — | Khóa baseline và góc đối chứng | 4 ảnh baseline, tuyến quay, cấu hình và log thật |
| VIS-01 | VIS-00 | Ánh sáng, màu và độ sáng vật liệu | C01/C02/C03 sáng có chủ đích, không mất chi tiết người/quầy |
| VIS-02 | VIS-01 | Bóng tiếp xúc và nhân vật cùng cảnh | A/B shadow/SSAO, nhân vật đứng vững trên nền |
| VIS-03 | VIS-02 | Mặt ướt và phản chiếu | C01/C04 và clip người đi ngang không ghost/freeze |
| VIS-04 | VIS-03 | Mưa nhiều lớp, tán ô trong | Cả 4 mode thời tiết, ngoài/qua mái/trong nhà |
| VIS-05 | VIS-02; sau VIS-04 để quay tổng | Pose, chuyển tiếp và camera | Clip tại cửa hàng cho đi/dừng/quay/qua kệ |
| VIS-06 | VIS-03/04/05 | Build, đo hiệu năng và duyệt cuối | 4 triptych trước–mẫu–sau, video 45–60s và log hồi quy |

Mỗi gói có thể cần nhiều phiên. Sau VIS-02 duyệt tĩnh một lần; sau VIS-04 duyệt nước/mưa một lần; VIS-06 quyết định có chuyển sang dựng kịch bản. Chỉ tiếp tục mở rộng cả phố sau khi tuyến mẫu đạt. Đây là thứ tự công việc, không phải lời hứa xong trong một ngày.

## VIS-00 — Khóa hiện trạng và cách so sánh

**File:** mở rộng `Assets/SORA/Scripts/Editor/SoraWeatherReview.cs` và `SoraMartReview.cs` chỉ khi capture hiện có thiếu góc; giữ authoring trong `Sora.Demo.Editor`. Đầu ra local: `Artifacts/VisualStyleAcceptance/baseline/`.

- [x] Fetch refs, đọc PR #36, chụp `git status`/SHA. Khi triển khai dùng worktree `feature/store-visual-style` từ base đã chứa `80e499e`; không đổi nhánh hoặc reset checkout chủ dự án đang có việc riêng.
- [x] Lưu hash scene, prefab, controller, shader, `.meta`, GLB và các script liên quan. Kiểm tra thêm `git lfs fsck` nếu lấy checkout mới. Không sửa asset bằng YAML viết tay.
- [x] Chọn Chisa/Zhongli hiện có cho baseline; ô mặc định chưa cầm. Khóa độ phân giải, FOV, exposure, thời tiết, camera transform và vị trí nhân vật trong mỗi góc. Lưu JSON cùng ảnh; giữ byte save người dùng nếu harness có Save/Load.
- [ ] Quay baseline bằng camera gameplay thật; kiểm tra E ở quầy/giá ô, Tab, F5/F9 và ngưỡng cửa. Harness gọi `Interact` bằng reflection không thay cho kiểm tra prompt/phím.
- [x] Chạy validator và Unity EditMode tại base thực sự dùng; lưu kết quả và lỗi có sẵn. Không mặc định số test phải là 64/69 hoặc baseline luôn xanh.

### Bốn góc cần khóa

Các tọa độ/FOV dưới đây **là điểm thử**, không phải camera suy ngược từ video. Chỉnh một lần ở VIS-00 để tránh vật chắn, rồi giữ nguyên cho A/B. Camera review phục vụ chụp cố định; camera gameplay được duyệt riêng bằng video.

| ID | Đối chứng | Điểm thử camera / hướng nhìn / FOV | Nội dung bắt buộc |
|---|---|---|---|
| C01 | Video 06s | `(0,1.65,-13.5)` nhìn `(0,1.65,-5.5)`, 58° | Cửa, người, nền ướt và ánh sáng lan ra trước cửa |
| C02 | Video 10–14s | `(0.2,1.7,-4.6)` nhìn `(0.1,1.45,2.8)`, 60° | Một lối kệ, hàng hóa, nền và tường sau |
| C03 | Video 16–20s | `(0.4,1.7,1)` nhìn `(-4.85,1.3,-2.5)`, 50° | Nhân viên, khách, mặt quầy và thiết bị POS |
| C04 | Video 24–30s | `(-0.5,1,-10.5)` nhìn `(0.8,0.4,-6.3)`, 60° | Bàn chân, bóng/reflection, vũng nước, tán ô |

**Đạt VIS-00:** đủ ảnh/log và metadata so sánh; biết rõ code/asset nào là baseline. Cần chụp mới trước khi tinh chỉnh vì ảnh trong kế hoạch trải nhiều ngày.

## VIS-01 — Ánh sáng và vật liệu chính

**Sửa:** `SoraDemoWorld.cs`, `SoraMartVisuals.cs`, `SoraWeatherSetup.cs`; asset Unity sinh: `Assets/SORA/Resources/Weather/NightVolume.asset`. Khi thật sự cần tinh chỉnh hàng/kệ: `Tools/Blender/build_sora_mart.py` và GLB xuất theo pipeline hiện có, cùng `.meta` giữ GUID.

- [x] Chốt bảng màu đề xuất trên C01–C03; giữ SORA teal, trắng ngà của shop và xanh đêm ngoài phố. Giữ nhãn/texture nguồn có bản quyền, attribution và UV; không tô trắng đồng loạt mọi sản phẩm.
- [x] Điều chỉnh ambient từ màu phẳng sang phân tầng sky/equator/ground bằng native `RenderSettings` nếu A/B xác nhận tốt hơn. Tách ánh sáng môi trường nhẹ khỏi đèn trong shop để người vẫn có mặt/viền đọc được.
- [x] Tinh chỉnh sáu đèn đang có, rồi đèn hắt cửa; không tạo thêm sáu đèn trùng. Thử giảm cường độ nội thất trước khi tăng exposure. Theo dõi vùng tủ trắng, mặt quầy và mặt người trong cùng capture.
- [x] Dùng Neutral đang có; chỉnh exposure/bloom sau khi ánh sáng và albedo ổn. So từng biến, không cùng lúc tăng exposure, emission và bloom. Chỉ đèn/biển thật sự sáng mới dùng emission.
- [x] Chỉnh riêng roughness/smoothness của tường, kệ sơn, nền, nhựa, kính; giữ atlas/material share đang có. Chi tiết nguồn còn đọc được ở kích thước camera chơi.
- [x] Kiểm tra preview texture/mipmap và FXAA tại 1080p; nếu chữ/nhãn bị mờ, A/B FXAA/SMAA native nếu máy hỗ trợ, không dùng sharpen để che lỗi texture/UV.

**Điểm thử, chưa nghiệm thu:** exposure `0 / +0.2 / +0.35`; bloom intensity `0.12–0.28`, threshold `1.1–1.6`; sáu đèn thử intensity `4.5 / 6 / 7`. Mọi số này dùng so trên cùng renderer, không phải lux đo từ video. Chọn ít mẫu, không chạy tối ưu tổ hợp tự động.

**Đạt:** C01 có tách sáng ấm/lạnh, C02 thấy cạnh kệ và hàng, C03 thấy mặt/áo và thiết bị; không có mảng tường hoặc quầy mất chi tiết vì cháy trắng. Duyệt màu thường và bản xem grayscale để kiểm tra phân lớp sáng, không đòi ảnh mẫu khớp pixel.

## VIS-02 — Bóng tiếp xúc và nhân vật hòa với cảnh

**Sửa:** `SoraMartVisuals.cs`, `SoraDemoWorld.cs`, `SoraWeatherSetup.cs`; Unity ghi `SoraPipeline.asset`, `SoraRenderer.asset`; nếu cần material nhân vật, cập nhật `SoraLocalCharacterImporter.cs` và material trong `Characters/LocalImported/`. Test GPU bổ sung tại test hiện có `Assets/SORA/Tests/Editor/WeatherTests.cs` khi có thay đổi logic render cần chống hồi quy.

- [ ] Chọn một đèn chủ đạo cho vùng quay tạo bóng nhân vật. Dùng soft shadow native với khoảng cách/độ phân giải hợp tuyến mẫu; không bật shadow cho mọi đèn điểm. Trần/mái và kệ phải chắn sáng đúng, tránh ánh sáng xuyên phòng.
- [ ] A/B SSAO renderer feature URP có sẵn. Chọn intensity vừa đủ dưới chân, đáy quầy, góc tường và kệ; bỏ hoặc giảm nếu bị viền đen trên mặt anime. SSAO là chi tiết tiếp xúc, không thay bóng chiếu đúng hướng.
- [ ] Đo depth/normals prepass và AO trên GPU; kiểm tra skinned mesh, góc kính và vật liệu trong suốt. Không hứa SSAO áp đúng lên mọi transparent overlay; nước và ô cần kiểm tra riêng.
- [ ] Kiểm tra shader nước vẫn nhận đèn sau thay shadow. Nếu cần shadow của additional lights trên film, shader hiện tại phải có variant tương ứng và `InputData` hợp lệ; không chỉ bật checkbox pipeline rồi coi đạt.
- [ ] Duyệt mặt/tóc/áo nhân vật bằng material URP Lit đang có dưới bộ đèn đã chốt; giảm cảm giác tối bệt bằng ánh sáng và base color đúng trước. Không sửa rig, height hoặc Controller để sửa shading.
- [ ] Nếu Lit vẫn không đạt ngôn ngữ anime ở C03, thử một material stylized trên **một model** bằng Shader Graph hiện có. Chỉ giữ khi bản player/skin/blendshape, shadow và hiệu năng đạt; cập nhật validator đang yêu cầu tên shader Lit. Không thêm package toon hoặc shader framework ở bước đầu.

**Giới hạn GI:** cửa hàng đang sinh runtime. GI bake chỉ đưa vào gói riêng nếu cần chuyển phần tĩnh sang prefab/scene authoring rồi giữ một bootstrap/fallback duy nhất; không tuyên bố bake xong chỉ sau khi bật Baked GI. APV/light probe cũng không tự tạo ánh sáng bake từ geometry chưa author.

**Đạt:** chân và đồ không trông nổi khỏi nền; mặt vẫn đọc được ở cửa và quầy; bóng không nhấp nháy rõ khi đi. Chụp A/B bật/tắt contact pass và ghi chi phí GPU; dừng duyệt tĩnh trước VIS-03.

## VIS-03 — Bề mặt ướt và phản chiếu có hình

**Sửa:** `SoraWetSurfaces.cs`, `Assets/SORA/Resources/Weather/Puddle.shader`, `SoraWeatherSetup.cs`; tiếp tục harness `SoraWeatherReview.cs`. **Chỉ tạo nếu cần:** `Assets/SORA/Scripts/SoraPlanarReflection.cs` và `.meta` do Unity sinh; một component thuộc `Sora.Demo`, không thêm renderer framework.

- [ ] Giảm tương phản noise/normal mặt nước ở C01/C04; giữ vạch đường và màu nền. Phân biệt nhựa đường ẩm, vùng đọng nước và nền khô; kiểm tra lề đường/bậc không bị phủ film như cùng một mặt phẳng.
- [ ] Sửa phản chiếu tĩnh bằng native ReflectionProbe hiện có: vị trí, box projection, culling và mức chi tiết hợp góc. Chụp một biển/cửa cố định trước khi tăng probe resolution. Không tăng từ 256 lên 1024 để chữa sai thị sai.
- [ ] Loại hình nhân vật/particle bị lưu cũ trong probe nếu có ghost; không đổi layer của ground/collider làm hỏng `TryGround` đang dùng mask. Nếu cần layer để culling, chỉ gán visual child đã kiểm tra, giữ collider và gameplay mask.
- [ ] Cho nhân vật đi ngang C04. Nếu yêu cầu là phản chiếu người đúng vị trí, cubemap refresh nhanh vẫn không vượt mốc này. Ghi kết quả thiếu rõ ràng, không coi vệt sáng là đã có bóng người.
- [ ] Khi cubemap không đủ, làm thử một reflection plane ở nền trước cửa: camera phản xạ theo mặt phẳng ground, oblique clip tránh geometry phía sai, mask bỏ chính nước/UI/helper, material film hiện có lấy texture phản chiếu với méo nhẹ.
- [ ] Dùng SRP render-request được URP 17.3.0 đang cài hỗ trợ: `RenderPipeline.SubmitRenderRequest` với `UniversalRenderPipeline.SingleCameraRequest`, sau kiểm tra `SupportsRenderRequest`. Xác nhận chữ ký ở package đang cài khi viết code; tránh API `RenderSingleCamera` đã obsolete. Bắt đầu trong entry point không gây gọi render lồng không kiểm soát.
- [ ] Một camera/RenderTexture có owner rõ; chặn recursion, phục hồi invert culling/render target trong `finally`, giải phóng tài nguyên khi disable/reload. Texture không được trỏ vào chính output đang vẽ. Không tạo AudioListener/camera gameplay thứ hai.
- [ ] Thử render texture nửa kích thước viewport, 30 Hz khi thấy mặt nước; giảm chất lượng/nhịp nếu đo GPU thiếu ngân sách và kiểm tra ghost. Không phản chiếu toàn thành phố, không render khi mặt phẳng ngoài góc nhìn. Cubemap vẫn là fallback khi tắt pass hoặc thiết bị không hỗ trợ.
- [ ] Nếu reflection làm tăng phức tạp ngoài ngân sách, ghi `PENDING` và quyết định tiếp sau A/B; không đánh dấu đạt chuẩn video với phản chiếu người bị bỏ.

**Đạt:** C01/C04 thấy hình cửa/biển rõ và chân người phản chiếu di chuyển đúng tương quan; khi quay camera không có mặt nước thành màn hình trượt theo người, không vòng lặp/đảo mặt hoặc ghost. Clear/rain/after-rain đúng; tắt pass vẫn render an toàn. Nhánh planar phải có một kiểm tra tài nguyên/lifecycle và capture GPU thực tế; không viết test chỉ so hằng số shader.

## VIS-04 — Mưa nhiều lớp và tán ô trong

**Sửa:** `SoraWeather.cs`, `SoraWetSurfaces.cs`, `SoraUmbrellaBuilder.cs`, material `Weather/Rain`, `Weather/Splash`, `Weather/Umbrella canopy`; chỉ chỉnh shader `RainSplash.shader` hoặc `SoraCharacterUmbrella.cs` nếu A/B chứng minh cần. Giữ cơ chế mở/gập, IK, lấy/trả đã có.

- [ ] Cân lại opacity, độ dài vệt và mật độ ParticleSystem; dùng nền đêm và ánh sáng cửa để thấy lớp trước/sau người. Trước hết giữ budget hiện có 6.000 hạt; không tăng số hạt để bù ánh sáng sai.
- [ ] Tinh chỉnh ripple size/lifetime và ít splash đọc được gần chân/đèn; không phủ cùng mật độ toàn màn hình. Tách splash do bước chân với gợn mưa để giữ nhịp.
- [ ] Thử canopy alpha `0.18–0.35` và smoothness `0.65–0.9` với nền sáng/tối. Kiểm tra blend mode, preserve specular, hai mặt, sorting và nan/shaft; màu trắng đục không chỉ do alpha. Giữ tán/nan cùng blend shape, GUID và geometry gốc.
- [ ] Giữ mái shop khô, mưa dừng dưới canopy cửa; âm thanh chuyển đúng vùng. Nếu video yêu cầu ô che hạt riêng trên đầu người, xác nhận lỗi bằng clip trước; dùng phép loại hạt đơn giản theo mái ô trong vùng gần. Không thêm collider ô vào mask đi lại hoặc bật va chạm vật lý toàn bộ các ô.
- [ ] Chạy chuỗi: tay không gặp mưa, E lấy ô, mở ngoài trời, gập qua mái, trở ra mở lại, E trả ô, đổi twin và save/load. Ô tùy chọn không được biến thành mặc định luôn cầm.

**Đạt:** nhìn thấy nền và nan qua tán, ô không che hết mặt/camera, vật liệu không nhảy đục khi qua cửa; trời khô không phát mưa/splash sai. Nếu có lọc hạt theo ô, kiểm tra cả hai twin và giữ giới hạn chi phí rõ.

## VIS-05 — Chuyển động và camera trong đúng cửa hàng

**Sửa theo nguyên nhân đã quan sát:** `Tools/Blender/sweater_girl_rig.py`, `Tools/Blender/export_character_motion.py`, `SoraAnimationControllerBuilder.cs`, `SoraCharacterMotion.cs`; chỉ sửa `SoraDemoCharacter.cs` ở phần `SoraThirdPersonCamera` nếu video gameplay lộ lỗi camera. Unity ghi FBX/controller/prefab qua importer hiện có, giữ rig/rest mesh/GUID.

- [ ] Quay Walk 1.25 m/s và Jog 3.05 m/s bằng cùng camera ngang và sau lưng; dùng Ctrl để chọn Walk trong demo, không đổi WASD từ jog sang walk âm thầm. Tách nhận xét pose khỏi tốc độ phát file 15/30 fps.
- [ ] Chỉnh biên độ đùi/gối, đường cổ chân và nhịp chống chân theo dáng đi đời thường; ưu tiên chân trụ có trọng lượng, tay thả và thân ít gồng. Chỉ sửa một gait/model mỗi lượt, giữ root speed/collision như cũ.
- [ ] Đo trượt chân bằng điểm bàn chân trong world ở pha stance, kèm chuỗi ảnh; không dùng độ cao foot bone làm chứng nhận mọi đế giày. Duyệt start/stop, quay 90/180 độ và bước qua ngưỡng trên nền thật.
- [ ] Tinh chỉnh FOV gameplay thử 50–60°, khoảng cách khoảng 2–3.6 m theo khoảng trống cửa hàng; kiểm tra hai chiều cao. Chỉnh damping/recenter nếu có giật/mất bố cục, giữ RMB/C/zoom và chống xuyên đã có.
- [ ] Duyệt với/không ô; giữ tay phải tách layer, chân và tay trái không bị khóa. Không thêm clip chỉ để tăng số lượng. Sau khi Chisa đạt, chạy sáu model, hai twin và rig đơn giản Rover/fallback.
- [ ] Ở các góc kịch bản, dùng hình đại diện NPC đã có và được phép dùng local để loại primitive đang chiếm điểm nhìn; giữ ID/anchor. Nếu chưa có hình phù hợp, ghi art blocker; không coi primitive đã đạt mỹ thuật và không nhập asset mới chưa rõ nguồn.

**Đạt:** đi–dừng–quay trên tuyến cửa hàng nhìn tự nhiên ở góc ngang/sau; không có lỗi chân, ngón tay hoặc ô xuyên người thấy rõ trong đoạn duyệt. Chuyển động không vượt tốc độ/collision, không gây jump thứ hai, không phá POS hoặc tiến trình. Facial acting và đồng phục chính thức là gói sau khi bố cục/lighting đạt; không cần hoàn thiện chúng để duyệt look đầu tiên.

## VIS-06 — Nghiệm thu thật và điều kiện sang kịch bản

**Mở rộng harness hiện có:** `SoraWeatherReview.cs`, `SoraCharacterMotionReview.cs`, `SoraMartReview.cs` chỉ cho bằng chứng đang thiếu. **Cập nhật khi triển khai thực tế:** `Docs/TEST_CHECKLIST.md`, báo cáo mới và `CHANGELOG.md`; không ghi trước là đã sửa.

- [ ] Chụp C01–C04 bằng cùng metadata baseline. Mỗi góc có ba cột: **Unity trước / khung video tham khảo / Unity sau**; cột sau chỉ dùng render thật. Gắn ngày, SHA build và preset.
- [ ] Quay 45–60 giây liền mạch bằng camera gameplay ở tốc độ thời gian thực: ngoài mưa, lấy ô nếu cần, qua cửa, đi kệ, đứng quầy, dừng/quay, ra ngoài. Kiểm tra hai twin; góc cố định tĩnh không thay bài quay này.
- [ ] Chạy EditMode, Play Mode hồi quy, Windows build và actual startup. E dùng thật ở giá ô/POS/kệ/kho; Tab trong draft hủy an toàn, sale commit một lần, F5/F9 giữ state/ô/weather. Cả scene authored đang dùng lẫn fallback còn khởi động được.
- [ ] Đo trên player Windows thực: ghi GPU/CPU/RAM, driver, build SHA, resolution/render scale, VSync/frame cap và preset. Warm-up 30 giây rồi đo tuyến 60 giây, ba lượt; ghi median/p95/p99 CPU/GPU frame time và bộ nhớ.
- [ ] Khi benchmark dùng thời gian thực, không dùng `Time.captureFramerate`/`captureDeltaTime` của motion harness để tính FPS. Không lấy UnityStats của Editor/UI làm thống kê riêng thế giới.
- [ ] **Ngân sách đề xuất cần duyệt:** 1920×1080, render scale 1, mục tiêu 30 fps; tổng p95 frame time ≤33.3 ms sau warm-up. Nếu chọn 60 fps, mốc tương ứng là 16.7 ms và phải đo lại. A/B từng pass; planar thử delta GPU ≤3 ms, shadow+SSAO thử ≤3 ms; đây là ngân sách ban đầu, không phải số đo đã đạt và không cộng thay tổng frame time.
- [ ] Rà `.meta`/GUID, LFS, source attribution, không đưa ảnh private/reference vào PR công khai. PR ghi mục tiêu, file/logic, test thật/pending, rủi ro và screenshot Unity thực; không tự merge hoặc dispatch licensed CI.

### Lệnh kiểm tra dự kiến

Các lệnh Unity chỉ chạy khi Editor của đúng project đã đóng và có license local. Tạo output folder trước, dùng đường dẫn output tuyệt đối. Trong worktree mới, `$visualRoot` là root worktree, không mặc định root checkout đang bận.

```powershell
$visualRoot = (Get-Location).Path
$visualOut = Join-Path $visualRoot 'Artifacts/VisualStyleAcceptance'
$visualUnity = 'C:\Program Files\Unity\Hub\Editor\6000.3.7f1\Editor\Unity.exe'
New-Item -ItemType Directory -Force -Path $visualOut | Out-Null
python Tools/validate_project.py
```

Kỳ vọng: validator báo PASS nếu không có lỗi cấu trúc. Nó không xác nhận compile/render.

```powershell
& $visualUnity -batchmode -force-d3d11 -projectPath $visualRoot -runTests -testPlatform EditMode -testResults (Join-Path $visualOut 'editmode.xml') -logFile (Join-Path $visualOut 'editmode.log')
& $visualUnity -batchmode -force-d3d11 -projectPath $visualRoot -soraWeatherReview -logFile (Join-Path $visualOut 'weather-playmode.log')
& $visualUnity -batchmode -force-d3d11 -projectPath $visualRoot -soraMotionReview -logFile (Join-Path $visualOut 'motion-playmode.log')
& $visualUnity -batchmode -force-d3d11 -quit -projectPath $visualRoot -executeMethod Sora.AfterTheRain.Demo.Editor.SoraCharacterMotionReview.BuildWindows -logFile (Join-Path $visualOut 'windows-build.log')
```

Trên Windows, phải chờ từng tiến trình Editor thoát và kiểm tra exit code/log/XML trước lệnh tiếp theo; không dán cả khối để chạy đồng thời. Test Runner không có `-quit`; hai review tự thoát. Giữ log GPU thật, không thêm `-nographics` vào các lần cần kiểm tra visual. Nếu dùng `Start-Process` thay cách gọi trực tiếp, đặt `-WindowStyle Hidden -Wait -PassThru` và quote đúng project/output path có khoảng trắng.

Kỳ vọng: không compile/runtime/shader errors mới, XML passed/failed ghi rõ, report JSON đầy đủ và Windows build có artifact. Sau đó mở player để quay/đo/chơi phím thật; startup thành công chưa hoàn tất walkthrough.

### Quyết định cuối

**Cho chuyển sang sản xuất cảnh kịch bản khi:**

1. Chủ dự án duyệt C01–C04 về ánh sáng, style và phản chiếu, cùng clip gameplay cho hai twin; không còn mục art P0 trong vùng quay.
2. Phản chiếu có hình và người di chuyển đáp ứng góc bắt buộc; không bị bỏ âm thầm vì cubemap rẻ hơn.
3. Prompt, lối đi, ô tùy chọn và luồng POS/save không hỏng; log đúng build xác nhận.
4. Player đạt ngân sách hiệu năng được chọn hoặc giới hạn được chủ dự án chấp nhận có ghi rõ.

Nếu mới đạt ảnh tĩnh nhưng người/camera còn cứng, tiếp VIS-05. Nếu hình ảnh đạt mà chưa đo player, giữ trạng thái chờ nghiệm thu kỹ thuật. Viết nháp thoại/nhịp truyện có thể song song; chưa khóa cảnh quay cuối.

## 5. Rủi ro cần xử lý đúng nơi

- **Đổi Inspector bị reset:** sửa owner tạo Volume/Light/fog, không chỉ scene đang Play.
- **Runtime/bake:** staging authoring là gói khác; không nhân đôi world để lấy lightmap.
- **Render trong suốt:** kính, ô và nước cần A/B sorting/overdraw; shadow/SSAO không tự áp đúng mọi transparent shader.
- **Reflections tốn GPU:** giới hạn một mặt/camera, culling và RenderTexture; giữ fallback/lifecycle sạch. Nếu chưa đạt, công bố pending.
- **Model/clip đang được cập nhật:** kiểm tra refs và hash trước từng gói, không ghi đè thay đổi đồng thời. Không đổi optional umbrella về hành vi luôn cầm.
- **Chỉ duyệt một ảnh đẹp:** giữ bốn góc và tuyến gameplay; không đại diện toàn phố hoặc mọi model bằng một frame.

## 6. Đầu ra của phiên lập kế hoạch này

- Tài liệu này: kế hoạch chưa triển khai.
- Bốn ảnh minh họa có nhãn nguồn/ngày, `boards-manifest.json`, một script tạo/kiểm tra ảnh local tại `Artifacts/VisualStylePlan_2026-11-16/`.
- Đã kiểm tra: giải mã bốn bảng ảnh, hash mười nguồn/bốn output, bốn link ảnh trong tài liệu; hash 17 file code/asset/package được bảo vệ giữ nguyên. `python Tools/validate_project.py` PASS: 414 GUID duy nhất, 880 tracked files tại checkout hiện tại. Không chạy lại Unity hoặc tạo bằng chứng sau sửa.
- Review độc lập chỉ đọc: kế hoạch được duyệt, không có lỗi vật chất cần sửa. Đây là review kế hoạch, không xác nhận render hoặc hiệu năng đã đạt.

**Phiên triển khai đầu tiên được đề xuất:** VIS-00 và VIS-01. Chốt baseline mới và một lượt ánh sáng/vật liệu tại C01–C03 trước khi làm phản chiếu, thêm VFX hoặc dựng kịch bản.
