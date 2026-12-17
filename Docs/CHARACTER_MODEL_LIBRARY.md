# Thư viện model nhân vật

## Nhân vật đang dùng từ 18/12/2026

Bản chơi chỉ nạp nhân vật NTR Master trong `Assets/SORA/Characters/LocalImported/NTRMaster/Resources/SoraCharacters/`.
Gói riêng nằm ngoài Git. Cần ít nhất một ngoại hình hợp lệ cho mỗi người và cả hai controller để chơi.
Nếu thiếu, game báo ngay khi mở cảnh. Không dùng prefab lưu trữ để thay thế.

| Phím trong menu M | Nhân vật | Ngoại hình | Chiều cao |
|---|---|---|---:|
| 1 | Tei Toshiharu | Ren (mặc định) | 178 cm |
| 2 | Tei Toshiharu | Kevin | 182 cm |
| 3 | Tei Akiko | Shinano Cloth (mặc định) | 165 cm |
| 4 | Tei Akiko | Shinano Servant | 165 cm |

Nhấn **Enter** hoặc **Esc** để chơi, **Tab** để đổi nhân vật. **F9** nạp save schema 1.
Nếu save dùng ngoại hình cũ đúng vai hoặc chưa có mã, game chọn ngoại hình NTR mặc định còn khả dụng.
Mã NTR hợp lệ vẫn được giữ. Mã lạ hoặc sai vai bị từ chối. Nạp save chỉ đổi dữ liệu trong bộ nhớ.
Nhấn **F5** để lưu ngoại hình cùng tiền, tồn kho, quan hệ, vị trí, thời tiết và trạng thái ô.

`SoraNtrMaleGameplay` và `SoraNtrGameplay` điều khiển chuyển động theo từng vai.
Hai controller dùng clip trung tính của NTR Master cùng các động tác do SORA tạo cho nhảy, dừng, cầm ô, thao tác tại quầy và cử chỉ.
`sweater_girl.fbx` vẫn là nguồn clip dùng chung. Prefab thử nghiệm TeiAkiko và `PlayableLocomotion` đã ngừng dùng trong game.

`SoraDemoCharacter` giữ vật lý; `SoraCharacterMotion` điều khiển Animator và chân:

| Tham số | Kiểu | Ý nghĩa |
|---|---|---|
| `Speed` | Float | Tốc độ ngang thực tế (m/s): **0** đứng, **1.25** đi, **3.05** nhanh, **5** chạy Shift |
| `IsGrounded` | Bool | Sau Move; có grace 0.1 s cho bước/bậc nhỏ, nhảy luôn báo airborne |
| `VerticalSpeed` | Float | Vận tốc vật lý theo Y; chuyển Fall khi nhỏ hơn -0.8 và không grounded |
| `Jump` | Trigger | Vật lý duyệt một lần; buffer/coyote 0.1 s, không nhảy lần hai trên không |
| `Turn` | Float | Vận tốc yaw có dấu (độ/s), dương là quay sang phải nhân vật |
| `GaitRate` | Float | Điều chỉnh cadence theo tỷ lệ Humanoid so với rig nguồn |
| `IdleAction` | Trigger | Bắt đầu idle dài khi đủ thời gian rảnh |
| `IdleVariant` | Int | 0 hủy; 1 nhìn quanh; 2 duỗi vai |

Quay tại chỗ bằng **Q/R**. Đi bộ và chạy dùng các sự kiện `Footstep` tại thời điểm tiếp đất riêng của từng clip.

## Kho lưu trữ trong Editor

Sáu prefab cũ cùng file `.meta` nằm trong `Assets/SORA/Characters/LocalImported/ArchivedPrefabs/SoraCharacters/`.
Prefab TeiAkiko nằm trong `Assets/SORA/Characters/ArchivedPrefabs/`.
Những công cụ ở **SORA / Characters / Archive** chỉ thao tác trên thư viện cũ.
Các mục dưới đây ghi lại nguồn, quy trình và giới hạn của bộ model lưu trữ.

## Thư viện nguồn để nghiên cứu trong Unity

1. Mở project bằng Unity **6000.3.7f1** và đợi import hoàn tất.
2. Trong cửa sổ **Project**, mở `Assets/SORA/Characters/LocalImported`.
3. Mở thư mục nhân vật, kéo **file `.prefab`** vào Scene/Hierarchy.
4. Đặt Position/Rotation theo scene; giữ Scale của prefab root là **1, 1, 1**.
5. Dùng **SORA > Characters > Archive > 2. Validate Local Model Library** để kiểm tra mesh,
   material URP, texture, vị trí chân và chiều cao.

| Nhân vật | Prefab | Định dạng nguồn |
|---|---|---|
| Chisa | `Assets/SORA/Characters/LocalImported/Chisa/Chisa.prefab` | USDZ, chuyển FBX bằng Blender |
| Citlali | `Assets/SORA/Characters/LocalImported/Citlali/Citlali.prefab` | glTF trong ZIP lồng, chuyển FBX |
| Denia | `Assets/SORA/Characters/LocalImported/Denia/Denia.prefab` | FBX binary gốc |
| Lynae | `Assets/SORA/Characters/LocalImported/Lynae/Lynae.prefab` | FBX binary trong ZIP lồng |
| Male Rover | `Assets/SORA/Characters/LocalImported/MaleRover/MaleRover.prefab` | FBX ASCII trong RAR lồng |
| Zhongli | `Assets/SORA/Characters/LocalImported/Zhongli/Zhongli.prefab` | glTF trong ZIP lồng, chuyển FBX |

Các prefab trong bảng là bản nghiên cứu nguồn, chân tại Y = 0 và chưa có controller.
Bản có chuyển động nằm trong kho lưu trữ của Editor.

## Rig, chuyển động và biểu cảm

- **Không gói nguồn nào có animation clip.** Năm model có rig Generic; FBX nguồn
  **Male Rover là 28 mesh tĩnh, không có skin/bone**. Pipeline playable tạo thêm
  rig 21 bone và skin theo vùng cho Rover; FBX/ZIP gốc không bị sửa.
- Bản playable map Humanoid cho cả sáu, chỉnh tay/chân về tư thế chuẩn rồi dùng
  clip của dự án. Chisa dùng bone `n*`; Citlali dùng chuỗi chân D/EX có skin và
  nối lại nhánh spine/hips kiểu MMD. Giữ rig phụ và blendshape gốc.
- Mở rộng file `.fbx` trong Project để xem các sub-asset mesh, Avatar và clip thực
  sự được Unity nhập. Danh sách chính xác được ghi trong báo cáo bên dưới.
- Với Denia: chọn model con có **Skinned Mesh Renderer**, mở **BlendShapes** rồi
  thử từng weight từ 0 đến 100. Blendshape là biến dạng biểu cảm, không phải clip
  chuyển động toàn thân.
- `PlayableAvatar.asset` nằm cạnh FBX; Avatar Humanoid tạo bằng API Unity, không
  cần sửa Rig của FBX nguồn. Mesh có skin mới của Rover là `PlayableMesh_*.asset`.
- Chạy lại menu Build sẽ ghi lại asset do importer quản lý nhưng giữ GUID. Giữ
  chỉnh sửa art riêng trong prefab variant/material riêng.
- Controller playable bật **Foot IK** có sẵn của Unity khi retarget. Chưa dò nền
  dốc/bậc bằng raycast hoặc khóa chân hoàn chỉnh; vẫn còn trượt/chìm chân nhẹ khi
  chạy. Skin Rover phục vụ locomotion cơ bản, chưa rig ngón tay. Chưa có cloth/tóc
  vật lý, chuyển động tương tác POS hoặc facial animation tự động.

Số liệu nguồn ở lần nhập ban đầu (cột Clip không tính clip dùng lại ở bản playable):

| Model | Mesh | Tam giác | Bone được skin tham chiếu | Blendshape | Clip |
|---|---:|---:|---:|---:|---:|
| Chisa | 7 | 95.786 | 373 | 0 | 0 |
| Citlali | 22 | 43.187 | 330 | 0 | 0 |
| Denia | 1 | 101.834 | 403 | 187 | 0 |
| Lynae | 8 | 103.474 | 405 | 0 | 0 |
| Male Rover | 28 | 34.574 | 0 | 0 | 0 |
| Zhongli | 4 | 16.884 | 185 | 0 | 0 |

Bone được skin tham chiếu không phải tổng node hierarchy. Ví dụ Blender đọc
skeleton Denia có 483 bone; Unity skin sử dụng 403 bone. Chưa đo hiệu năng runtime;
các model nhiều bone/tam giác cần đánh giá trước khi dùng nhiều NPC đồng thời.

## Material và texture

- Material **URP/Lit** nằm trong `<nhân vật>/Materials/`; base color được remap
  vào FBX. Material hai mặt để giữ các mặt mỏng như tóc/phụ kiện.
- Texture nguồn và base-color trích xuất nằm trong `<nhân vật>/Textures/`.
  Lynae có cả normal và các map dữ liệu riêng như FTM, RGID, HM, ID; các map này
  được giữ để nghiên cứu, không tự coi chúng là metallic/roughness chuẩn URP.
- Citlali có hai mesh mặt trùng vị trí: lớp phủ dùng atlas biểu cảm RGB che mặt
  da mặc định. Material của lớp phủ (`material`, map `Base_00.png`) được giữ nhưng
  đặt transparent alpha = 0 mặc định; mesh và texture không bị xóa. Chỉnh lớp này
  trong material riêng nếu muốn nghiên cứu biểu cảm.
- Pipeline hiện tại phục vụ nhập/thử model bằng base color; chưa tái tạo shader
  toon, outline, vật lý tóc/váy, cloth hoặc biểu cảm tự động của game nguồn.
- Dùng **SORA > Characters > Archive > 3. Capture Local Model Preview** để tạo ảnh render
  từ Unity Editor tại `Artifacts/CharacterIntake/unity-character-library.png`.
  Thứ tự trái sang phải: Chisa, Citlali, Denia, Lynae, Male Rover, Zhongli.
  Đây là ảnh preview Editor, không phải bằng chứng Play Mode.

## Nguồn và quyền sử dụng

| Gói | Bằng chứng đi kèm | Trạng thái |
|---|---|---|
| Chisa | ZIP chủ dự án, không có license.txt | Chưa xác minh quyền phân phối |
| Citlali | `license.txt` của kimvinh040276, ghi CC BY 4.0 | Giữ attribution; cần xác minh quyền đối với IP Genshin Impact |
| Denia | ZIP chủ dự án, không có license.txt | Chưa xác minh quyền phân phối |
| Lynae | ZIP có tên `by_IcePaper`, FBX, PSKX và texture; không có license.txt | Tên gói chưa đủ để xác nhận tác giả/quyền |
| Male Rover | RAR chứa FBX và texture; không có license.txt | Chưa xác minh quyền phân phối |
| Zhongli | `license.txt` của SLDDL, ghi CC BY 4.0 | Giữ attribution; cần xác minh quyền đối với IP Genshin Impact |

Chủ dự án yêu cầu đưa cả nguồn, asset Unity và ảnh minh họa lên GitHub sau khi
được thông báo trạng thái quyền chưa xác minh. Yêu cầu này thay đổi phạm vi bản
đẩy, không xác nhận quyền của tác giả hoặc cấp giấy phép thương mại cho model.
CC BY do người tải model ghi không tự chứng minh người đó nắm quyền cấp phép IP
của game nguồn. Bảng trên vẫn ghi đúng bằng chứng hiện có; Git LFS **không thay
thế giấy phép**.

Credit nguyên văn do gói Citlali cung cấp:

> This work is based on "Genshin impact: Citlail" (https://sketchfab.com/3d-models/genshin-impact-citlail-d099ba4ebeec4366a05bed6e0a583b51) by kimvinh040276 (https://sketchfab.com/kimvinh040276) licensed under CC-BY-4.0 (http://creativecommons.org/licenses/by/4.0/)

Credit nguyên văn do gói Zhongli cung cấp:

> This work is based on "zhongli from genshin impact" (https://sketchfab.com/3d-models/zhongli-from-genshin-impact-aac0ffcadd6948b1800aa5b26360dcc2) by SLDDL (https://sketchfab.com/simon.masse200) licensed under CC-BY-4.0 (http://creativecommons.org/licenses/by/4.0/)

License gốc cũng được giữ tại `source-license.txt` trong thư mục nhân vật tương ứng.
Nguồn và SHA-256: [báo cáo nhập](CHARACTER_MODEL_IMPORT_REPORT_2026-11-09.md).
Sổ nguồn chung: [ASSET_REGISTER.csv](ASSET_REGISTER.csv).

## Tạo lại thư viện từ ZIP gốc trong repo

1. Giải nén mỗi ZIP từ `3d model charater/` vào `LocalReferenceAssets/Characters/<ID>/`, với ID đúng như
   bảng prefab. Giải nén tiếp ZIP/RAR trong thư mục `source/`; giữ texture và
   license. Mỗi `<ID>` cần đúng một FBX, glTF hoặc USDZ nguồn. Không giải nén USDZ
   thành các bản model thứ hai trong cùng cây thư mục.
2. Male Rover cần công cụ giải RAR đầy đủ, đọc được tên Unicode. `tar` trên máy
   nhập gặp lỗi hai tên texture; bản 7-Zip đầy đủ đã giải được cả 25 file.
   Bản 7-Zip rút gọn trong Unity không hỗ trợ RAR.
3. Đóng Unity trong khi chuẩn bị file. Chạy Blender có hỗ trợ USD/glTF/FBX:

   ```powershell
   & 'C:\Program Files\Blender Foundation\Blender 5.2\blender.exe' --background --python-exit-code 1 --python Tools/Blender/prepare_character_models.py -- --sources LocalReferenceAssets/Characters
   ```

4. Mở Unity, chọn **SORA > Characters > Archive > 4. Build Archived Prefabs**. Unity tự
   tạo metadata, material, Avatar và prefab. Không xóa `.meta` khi nhập lại hoặc chuyển
   máy; sao lưu/chuyển asset cùng `.meta` để giữ GUID.
5. Chạy menu Validate; kiểm tra báo cáo tại
   `Artifacts/CharacterIntake/unity-import-report.json`. Log, báo cáo và ảnh mới
   trong Artifacts được Git bỏ qua; ảnh minh họa đã chọn nằm tại
   `Docs/Media/Changelog/sora-character-*.png` và được hiển thị trong changelog.

Không cài thêm Unity package hoặc Python package. Script chuyển định dạng dùng
Python và các importer/exporter có sẵn trong Blender. Giữ `.meta` và file nguồn
cùng nhau khi chuyển máy để Unity nhận đúng GUID.

Chi tiết thay đổi lựa chọn/rig và kết quả kiểm thử:
[CHARACTER_SELECTION_REPORT_2026-11-09.md](CHARACTER_SELECTION_REPORT_2026-11-09.md).

## Weather motion follow-up - 2026-11-13

The shared controller adds starts, lead-foot stops and context-aware umbrella handling, with a right-arm mask and a native finger-grip layer. Five existing avatars map their existing right-finger chains; Rover and the procedural Akiko fallback retain their simpler rigs. See [current motion report](CHARACTER_WEATHER_MOTION_REPORT_2026-11-13.md) for actual validation and limits.

## Quy trình nhập model modular (local-only)

Với các model tách nhiều mảnh/prefab trang phục hoặc tách nhiều `SkinnedMeshRenderer` theo kiến trúc kiểu Master NTR (bao gồm ghép xương theo đường dẫn đầy đủ, xương bù góc `*_ClothOffset`, shrink blendshape, giải mã CRC blendshape biểu cảm, và kiểm định 3 tầng), xem quy trình chuẩn tại [MODULAR_CHARACTER_PIPELINE.md](MODULAR_CHARACTER_PIPELINE.md).

