# Quy trình chuẩn nhập và lắp ráp Model 3D Modular vào SORA

Áp dụng cho Unity **6000.3.7f1**, URP **17.3.0**, nền tảng ưu tiên Windows PC.  
Tài liệu này chuẩn hóa quy trình "chưng cất" và lắp ráp các nhân vật 3D dạng **modular** (tách nhiều mảnh/prefab, như hệ thống của Master NTR) để tái sử dụng nhất quán cho các nhân vật nam/nữ bổ sung về sau.

---

## 1. Mục đích & Phân loại nguồn (IP & Git Hygiene)

Dự án tách bạch rõ 2 luồng model nhân vật:

| Luồng asset | Đường dẫn | Git / Phân phối | Điều kiện bắt buộc |
|---|---|---|---|
| **Thư viện công khai** (`All`) | `Assets/SORA/Characters/LocalImported/<ID>/` và `Assets/SORA/Characters/LocalImported/Resources/SoraCharacters/` | Track qua Git + Git LFS, ghi nhận nguồn trong `Docs/ASSET_REGISTER.csv` | Chỉ dùng asset có quyền phân phối hợp lệ; giữ `PlayableLocomotion.controller` |
| **Nguồn tham chiếu local-only** (`LocalOnly`, ví dụ NTR Master) | `Assets/SORA/Characters/LocalImported/NTRMaster/` (và trích xuất nguồn trong `Artifacts/`) | Bị `.gitignore` bỏ qua, **tuyệt đối không commit** lên GitHub | Chỉ lấy mảng/animation SFW; không copy C# script, DLL, plugin hay scene của game nguồn |

Các bất biến của SORA không được phá vỡ khi thêm model local:
- Giữ nguyên phiên bản Unity `6000.3.7f1`, URP `17.3.0`; không tự ý thêm package ngoài.
- Giữ nguyên 6 prefab và controller công khai (`PlayableLocomotion.controller`, `Chisa`, `Citlali`, `Denia`, `Lynae`, `MaleRover`, `Zhongli`) để bản clone công khai và các test hiện tại không bị hỏng.
- Khi tạo/di chuyển asset trong Unity, luôn giữ file `.meta` đi kèm để bảo toàn GUID.
- Khi bắt đầu lượt mới, SORA ưu tiên Ren và Shinano Cloth. Nếu thiếu một mẫu, SORA thử mẫu NTR còn lại của nhân vật đó rồi mới dùng Zhongli hoặc Chisa. F9 vẫn khôi phục lựa chọn đã lưu.
- Trong menu `M`, phím `3` chọn Ren, `4` chọn Kevin, `9` chọn Shinano Cloth, `0` chọn Shinano Servant. Nút đổi bộ chuyển động chỉ áp dụng cho model thử nghiệm. Hai mẫu nam dùng `SoraNtrMaleGameplay`, hai trang phục Shinano dùng `SoraNtrGameplay`.

---

## 2. Nhận diện 2 kiến trúc Model Modular

Trước khi nhập một nhân vật mới từ bản trích xuất AssetRipper hoặc nguồn bên ngoài, cần kiểm tra xem model thuộc **Mẫu A** hay **Mẫu B**.

### Mẫu A — Đa Prefab: Thân gốc + Prefab Trang phục rời (như `Shinano`)
Trong code gốc của Master NTR, nhân vật nữ chính không phải một file mesh duy nhất mà được lắp lúc runtime bởi 3 thành phần:
- `ClothControl.cs` nạp `Cloth_SuitSetting` (như `BaseAll.asset`, `NormalAll_0.asset`, `ServantAll.asset`) để quyết định các mảnh được bật và `skinMask` che da/đồ lót.
- `ClothReloadingControl.cs` và `BoneTransform.cs` duyệt từng xương trong prefab trang phục rồi gắn (`SetTargetParent`) lên xương tương ứng của thân gốc `Shinano_kisekae` trong `Scenes/level0.unity`.
- `SkinPartControl.cs` kích hoạt các `PutOnBlendShapeProps` (co thân, nâng gót, tắt bộ phận thừa) và `PutOnMaterialProps` (đổi material da/alpha clip) khi mặc từng món đồ.

Để prefab ghép tĩnh hoạt động chuẩn trong SORA mà không mang C# bên thứ 3 vào, bắt buộc áp dụng **5 quy tắc**:
1. **Nối xương đúng đường dẫn đầy đủ (`exact Armature-relative path`), tuyệt đối không fallback theo tên ngắn:**  
   Nếu tìm xương theo tên ngắn, xương phụ trùng tên sẽ bị gắn nhầm cha (ví dụ `Costume_support1.L` của `Shinano_Cloth` phải nằm dưới `Armature/Hips/Spine/Chest/Shoulder.L/Upper_arm.L/Costume_support1.L`, không phải `Shoulder.L/Costume_support1.L`).
2. **Tạo xương bù góc `*_ClothOffset` khi khác rest-pose/bindpose:**  
   Nếu xương trong trang phục trùng path với xương thân gốc nhưng có vị trí/góc xoay/tỉ lệ gốc khác (ví dụ `Butt.L` và `Butt.R` trong `Shinano_Servant` xoay lệch ~90° so với thân gốc), không nối trực tiếp mesh vào xương gốc vì sẽ bị xoắn. Thay vào đó, tạo node con `<BoneName>_ClothOffset` dưới xương gốc với local transform bù nghịch đảo đúng sai lệch (`delta_pos`, `delta_rot`, `delta_scl`) để ở tư thế nghỉ `world * bindPose == Identity` mà vẫn nhận animation từ xương cha.
3. **Áp dụng đầy đủ BlendShape co thân và gót giày (`Body_base` & cloth):**  
   Với trang phục ôm sát hoặc giày cao gót (như `NormalAll_0` / `ServantAll`), phải ghi trọng số lên `SkinnedMeshRenderer`: ví dụ trên `Body_base` gồm `Corset`, `Toe_heels`, `Breasts_big`, `Nipple_ON=0`, `Shrink_Breast3`, `Shrink_Spine_1`, `Shrink_Spine_2`, `Shrink_Hip_all`, `Shrink_Upper_leg1`, `Shrink_Upper_leg2`, `Knees`, `Lower_leg`, `Ankle`, `Foot`; và `Cloth_tights` (`Toe_heels = 100`).
4. **Loại bỏ mảng đồ lót/da bị che theo `skinMask`:**  
   Nếu trang phục ngoài che hoàn toàn hoặc shader gốc dùng cutoff ẩn lớp trong (như `Cloth_under_bra`, `Cloth_under_shorts` trong `Shinano_Cloth`, hay `skinMask = 2097148` ở `ServantAll`), loại bỏ luôn các mesh con bị che khỏi danh sách ghép để tránh xuyên lưới.
5. **Thay material thân theo trang phục:**  
   Khi bộ đồ có skin/material thân riêng (ví dụ `Shinano_Servant` thay toàn bộ 5 material slot của `Body_base` bằng `Shinano_body_LatexServant.mat`), phải ghi đè đúng GUID material đó trên `SkinnedMeshRenderer` của `Body_base`.

### Mẫu B — Một Armature chung tách nhiều `SkinnedMeshRenderer` trong Scene (như `Ren`, `Kevin`)
Các nhân vật phụ hoặc nhân vật nam trong `Scenes/level0.unity` thường đặt sẵn một bộ xương (`root` ở `BoyFriend`, `Armature` ở `Kevin_ARP`) kèm nhiều `SkinnedMeshRenderer` con trực tiếp bên dưới. Khi trích xuất:
- Bắt buộc dùng **whitelist tên mesh SFW** (ví dụ `Ren`: `{"Body", "Bottom"}`; `Kevin`: `{"Body", "BodyBase", "Hair", "T-Shirt", "Jacket", "Trousers", "Sneaker", "Chain", "NecklaceBadge"}`). Tuyệt đối loại trừ toàn bộ mesh/material nhạy cảm hoặc phần cứng/dự phòng ẩn (`ClothHandle_*`, `MCC (*`, `Xue*`, `FootAudio`).
- Kiểm tra `SkinPartControl.PutOnMaterialProps` của từng mảng: nếu phần thân trong dùng material cắt alpha để tránh xuyên áo/quần (như `M_Kevin_BodyAlpha.mat` dùng `_Cutoff = 0.5`), phải giữ nguyên chế độ Alpha Clip khi chuyển sang URP Lit.

### Sơ đồ tổng quan luồng xử lý

```mermaid
flowchart LR
    S1["1. Hồ sơ Model (Intake Spec)"] --> S2["2. Texture & URP Lit Material"]
    S2 --> S3["3. Lọc Clip & Giải mã CRC BlendShape"]
    S3 --> S4["4. Ghép Prefab & Xương Offset"]
    S4 --> S5["5. Đăng ký C# (Model, Biểu cảm, Preview)"]
    S5 --> S6["6. Kiểm định Offline (validate_project.py)"]
    S6 --> S7["7. Render Unity & EditMode Tests"]
```

---

## 3. Quy trình chuẩn 7 bước để thêm 1 Model mới

### Bước 1 — Lập Hồ sơ Model (Intake Spec)
Trước khi sửa script, điền đủ bảng thông số cho model mới từ dữ liệu nguồn (trong `Artifacts/NTR-Master-Extraction/UnityProject/ExportedProject/Assets/` hoặc nguồn trích xuất tương đương):

| Trường | Ví dụ (`ShinanoClothNTR`) | Ví dụ (`KevinNTR`) | Model mới |
|---|---|---|---|
| `ModelId` | `ShinanoClothNTR` | `KevinNTR` | `<TenModelNTR>` |
| `TwinIndex` (`0=Toshiharu`, `1=Akiko`) | `1` | `0` | `0` hoặc `1` |
| `Height` (mét) | `1.65` | `1.82` | `<chieu cao>` |
| Kiểu kiến trúc | Mẫu A (đa prefab) | Mẫu B (scene multi-mesh) | `Mẫu A` / `Mẫu B` |
| Root nguồn & Skeleton | `Shinano_kisekae` + `Shinano_Cloth.prefab` / `Armature` | `Kevin_ARP` / `Armature` | `<Root>` / `<Armature>` |
| Humanoid `Avatar` | `Avatar/Shinano_kisekaeAvatar.asset` | `Avatar/Kevin_ARPAvatar.asset` | `<Avatar>.asset` |
| `Controller` áp dụng | `SoraNtrGameplay.controller` (Nữ) | `SoraNtrMaleGameplay.controller` (Nam) | Nữ / Nam |
| Danh sách Mesh giữ / loại | Giữ base + váy/tất; loại `Cloth_under_*` | Whitelist 9 mesh SFW | `<Danh sach mesh>` |
| BlendShape thân & đồ | `Body_base` (14 shrink/heels) + `Cloth_tights[1]` | Mặc định | `<Index: Weight>` |
| Material override & AlphaClip | `Shinano_body_clip.mat` | `M_Kevin_BodyAlpha.mat` (`_Cutoff: 0.5`) | `<Material rules>` |
| Facial `SkinnedMeshRenderer` & BlendShape | `Body` (ARKit / Shinano / VRC) | `Body` (128 channels) | `<Mesh mat & ten kenh>` |

---

### Bước 2 — Chuẩn hóa vật liệu cho URP `17.3.0`
Thực hiện trong hàm `convert_ntr_materials_to_urp()` và `set_normal_map_metas()` tại `Tools/import_ntr_master_local.py`:
1. Xóa bỏ các shader giả / dummy do AssetRipper sinh ra (`cleanup_dummy_shaders()`).
2. Trình nhập dùng **URP Lit** làm bước trung gian để gắn `_BaseMap`, `_BumpMap` và thiết lập bề mặt. Sau khi Unity nhập xong, dùng **SORA / NTR Master / Prepare local character materials** để gắn shader `SORA/Character Toon`. Chỉ phụ kiện kim loại của Kevin giữ URP Lit.
3. Phân loại đúng chế độ bề mặt:
   - **Opaque:** da thân thông thường, quần áo dày, tóc đặc, da latex (`Shinano_body_LatexServant.mat`).
   - **Alpha Clip** giữ vùng da ẩn dưới quần áo của Kevin ở `_Cutoff = 0.5`. Shinano Cloth dùng `Shinano_mask`.
   - **Transparent** giữ lớp biểu cảm `Shinano_face_alpha`, `M_Kevin_HeadAlpha` và `M_Kevin_Expressions` với `ZWrite` tắt.
4. Với mọi texture normal map (`*_normal.png`, `*_Normal.png`), ép `.meta` về `textureType: 2` (Normal map) và `sRGBTexture: 0`.
5. Kiểm tra 100% GUID của `_BaseMap` trên các material được dùng phải trỏ tới texture tồn tại thực sự (không để trống hoặc mất tham chiếu gây hồng/đen).

---

### Bước 3 — Chuẩn hóa Animation & Giải mã BlendShape Hash
Animation từ game nguồn thường dùng shader/component riêng hoặc bị AssetRipper băm tên BlendShape thành CRC32:
1. Chỉ chọn animation trung tính (`Neutral`), loại bỏ hoàn toàn các `AnimationEvent` gọi hàm game nguồn (`strip_source_animation_events()`).
2. Với các `.anim` có đường cong dạng `blendShape.path_0x<CRC32>_...` (ví dụ clip `Shy_4.anim`, `Shinano_Idle19_ShyRefusal.anim`...), chạy `build_blendshape_crc_index()` và `unhash_clip_blendshapes()` để đối chiếu `zlib.crc32` tên kênh trên mesh gốc và khôi phục về `attribute: blendShape.<TenKenhThat>`.
3. Chọn đúng Animator Controller:
   - **Nhân vật nữ (`TwinIndex == 1`):** `Assets/SORA/Characters/LocalImported/NTRMaster/Resources/SoraCharacters/SoraNtrGameplay.controller` — chứa state locomotion nữ (`Shinano_Idle01_breathing`, `KA_Walk04`, `KA_Run01`, `KA_TurnLeft/Right_90`, `Shinano_Idle19_ShyRefusal`, `Shinano_Idle41_CuteShyPose`, `Ren_Sitting_*`) và **layer `Expression`** (`ExpressionWeight`, `ExpressionType`, `ExpressionIdle` ↔ `ExpressionShy`).
   - **Nhân vật nam (`TwinIndex == 0`):** `Assets/SORA/Characters/LocalImported/NTRMaster/Resources/SoraCharacters/SoraNtrMaleGameplay.controller` — chứa state locomotion từ `BoyNormal.controller` (`mixamo.com_1`, `Walking`, `Running`, `left turn 90`, `right turn 90`, `Ren_Sitting_*`).
   - Nếu cần thêm clip mới cho nam hoặc nữ, bổ sung vào `neutral_names` và hai hàm `write_ntr_gameplay_controller()` / `write_ntr_male_gameplay_controller()`.
4. Trên Animator của prefab, luôn đặt `m_ApplyRootMotion: 0` vì `SoraDemoCharacter` quản lý vận tốc và va chạm trực tiếp.

#### Tóc và vải của Shinano

`SoraCharacterMotion` khôi phục góc nghỉ trước khi Animator lấy mẫu. Sau IK, `ShinanoSecondaryMotion` đo chuyển động tại điểm gắn và truyền dao động dọc từng chuỗi xương. Hai bộ dùng chung cách xử lý tóc. Bộ Cloth dùng `BeltB1.L` và `BeltB1.R` cho hai dải, `Costume_support2/3` cho tay áo và các nhánh dưới `Skirt_root` cho gấu áo cùng lớp váy. Bộ Servant dùng `SS_LS_BackRibbon2` và `SS_LS_Apron`. Giữ nguyên các xương con khi nhập lại model.

Với áo len, 18 chuỗi xương từ eo đến gấu nhận chuyển động riêng ở từng đốt. Phần sát eo bám theo thân, phần dưới khuy lưng trễ hơn khi xoay hoặc dừng. Mỗi đốt lấy khoảng cách đến đoạn từ khuỷu tay tới cổ tay cùng bên để ép nếp vải gần nhất. Giới hạn theo hướng đùi giữ khoảng trống cho bước chân. Tay áo thu nhẹ khi khuỷu tay gần trục hông–ngực, rồi nới ra khi cánh tay gập. Hai xương quanh khuỷu tay điều khiển hai phía nếp gấp. Trước khung hình tiếp theo, hệ thống trả cả vị trí, góc và tỉ lệ xương tay áo về tư thế gốc.

Hai dải áo len giữ điểm may trên vai. Từ đốt thứ tư, mỗi đoạn có quán tính riêng và xoay nhẹ quanh trục dọc. Đuôi dải phản ứng chậm hơn phần trên. Ngoài trời có thêm gió nhẹ, giảm khi nhân vật vào chỗ có mái che. Khoảng hở được ước lượng từ hông và cánh tay, chưa mô phỏng va chạm từng tam giác vải.

Tóc sau gáy rủ vào giữa, hai lọn ngoài chừa chỗ cho quai áo. Khi chạy, hệ thống trừ một phần vận tốc di chuyển đã làm mượt để tóc còn dao động theo bước chân. Lọn ngắn ổn định trước, ngọn tóc dài theo sau. Tóc mái và tóc sau của cả hai bộ đều chịu gió ngoài trời. Shader dùng lại mặt nạ viền để phân tách các lớp tóc và giảm độ bóng ở ngọn.

Khi nạp trang phục, `ShinanoSecondaryMotion` tìm các lọn rời trong `Hair_back`, `Hair_bang` và `Hair_side`. Các đỉnh trùng vị trí ở đường nối UV vẫn thuộc cùng một lọn. Nếu nhiều lọn dùng chung chuỗi xương, mảng lớn nhất giữ chuỗi gốc, các lọn rời nhận bản sao với độ trễ riêng. Hệ thống chỉ đổi chỉ số xương trên bản sao mesh lúc chơi. Giữ nguyên trọng số, bím tóc, kẹp và mesh nguồn. Mesh cần bật Read/Write. Những nét vẽ trên cùng một mảng liền vẫn chuyển động cùng mảng đó.

Chạy `-soraNtrReview` và tìm `sprint hair travel relative to head` trong `report.json`. Ở tốc độ 5 m/s, phép kiểm tra bỏ qua 13 khung hình đầu rồi đo biên độ trước–sau của `Hair_backA4` theo trục nhìn của đầu trong 20 khung tiếp theo. Cả hai bộ phải đạt trên 9 mm và dưới 50 mm. Xem thêm góc nghiêng khi dừng và xoay để kiểm tra tóc có xuyên quai áo hay không.

Mục `7 skinned locks` dùng `BakeMesh` để đo vị trí thật của bảy ngọn tóc dưới bím. Với mỗi cặp, lấy khoảng cách lớn nhất trừ khoảng cách nhỏ nhất trong cùng 20 khung. Cả 21 cặp phải thay đổi trên 0,5 mm và dưới 50 mm, với trung vị trên 3 mm. Cách này phát hiện trường hợp cả cụm đung đưa nhưng các lọn dính nhau.

Tóc sau, gấu áo len và phần tự do của hai dải dùng tia ngang từ trục nhân vật đến gần đầu mỗi đốt để phát hiện tường. Góc xoay bị giới hạn để tránh gãy nếp. Phép dò bỏ qua vùng kích hoạt và lớp chắn mưa. Vật thể nhô ra, mặt bàn và các lớp vải vẫn có thể xuyên nhau.

Trong `-soraNtrReview`, mục `sleeve offset` đo khoảng cách ngang từ xương đỡ tay áo đến khuỷu tay lúc đứng. Mục `wall contact` kiểm tra đầu dải bên phải khi đặt rồi gỡ tường ở cùng tư thế. Hai phép đo này chỉ kiểm tra chuyển động xương. Để đánh giá xuyên vải, cần xem ảnh ở góc trước, sau và bên khi gập tay, chạy và dừng.

Chạy `-soraNtrReview` và tìm `lateral hem travel` trong báo cáo. Phép đo theo dõi hai đốt `Skirt_BackB4.L/R` trong hệ tọa độ của hông khi đi bộ, loại trừ phần chuyển động do cả người nghiêng hoặc xoay. Mục `local bend` kiểm tra góc xoay của đốt con khi chạy. Mục `midpoint offset` đo khoảng cách từ đốt 7 đến đường thẳng qua đốt 4 và 10 của dải áo lúc đứng. Khi xem trực tiếp, đặt camera sau vai, vẫy tay, đi chậm rồi dừng. Kiểm tra cả hai dải ở đoạn qua khuỷu tay và độ rủ của gấu áo dưới khuy lưng.

---

### Bước 4 — Dựng Prefab tự động trong `Tools/import_ntr_master_local.py`
1. Thêm toàn bộ mesh, material, texture, avatar và clip cần thiết của model mới vào danh sách `REQUIRED_NTR_SOURCES` để bộ copy theo dependency tự động lấy đủ file sạch.
2. Cấu hình build prefab theo đúng mẫu kiến trúc:
   - **Nếu là Mẫu A (gắn outfit lên base body):** thêm một entry vào `shinano_configs` để gọi `build_complete_shinano_prefab(...)` (truyền đúng `body_mat_guid`, `excluded_outfit_meshes`, `smr_blendshape_overrides`).
   - **Nếu là Mẫu B (trích nhân vật hoàn chỉnh từ `level0.unity`):** thêm một entry vào `male_configs` (chỉ định `scene_root_name`, `skeleton_child_name`, tập `keep_meshes` SFW, `preview_name`, `model_id`, `avatar_guid`) để gọi `build_complete_scene_character_prefab(...)`.
3. Pipeline sẽ tự gọi `make_resource_prefab()` và `strip_prohibited_components()` để sinh 2 file giữ nguyên `.meta`/GUID:
   - Prefab kiểm tra nhanh: `Assets/SORA/Characters/LocalImported/NTRMaster/Prefabs/Preview/<TenPreview>.prefab`
   - Prefab chạy gameplay (load qua `Resources.Load`): `Assets/SORA/Characters/LocalImported/NTRMaster/Resources/SoraCharacters/<ModelId>.prefab`
4. Chạy lại script dựng local:
   ```powershell
   python Tools/import_ntr_master_local.py
   ```
   Kiểm tra log kết thúc không còn missing texture/bone và kiểm tra tỷ lệ `unhashed_blendshape_curves`.

---

### Bước 5 — Đăng ký Runtime, Biểu cảm & Preview trong C#
Cập nhật tối thiểu ở các file C# trong `Sora.Demo` / `Sora.Demo.Editor` / `Sora.Demo.EditModeTests`:

1. **`Assets/SORA/Scripts/SoraCharacterModels.cs`:**
   - Thêm `new Model("<ModelId>", <TwinIndex>, <Height>f)` vào mảng `LocalOnly`.
   - Thêm `<ModelId>` vào `IsLocalNtr(string id)` và cập nhật hiển thị `Label`.
2. **`Assets/SORA/Scripts/SoraCharacterExpression.cs`:**
   - Script tự tìm `SkinnedMeshRenderer` có nhiều blendshape nhất hoặc tên `"Body"` trên prefab nhân vật.
   - Đã hỗ trợ sẵn từ điển tên kênh cho **Shinano / ARKit / MMD / VRC** (nháy mắt, cười mắt/miệng, buồn, tập trung, thư giãn, đỏ mặt, khẩu hình nói) và đồng bộ layer `Expression` trên Animator.
   - Nếu model mới dùng tên blendshape khác chuẩn trên (ví dụ `Blink_All` hay `Mouth_Happy_01`), bổ sung tên đó vào mảng `BindingSpecs` trong `SoraCharacterExpression.cs`.
3. **Tự động nhận ở Gameplay (`SoraDemoCharacter.cs`, `SoraCharacterMotion.cs`, `SoraDemoCore.cs`):**
   - `SoraDemoCharacter.BindMotion()` tự gắn `SoraCharacterExpression` và gọi `LoadLocalNtrController(twinIndex)` dựa theo `SoraCharacterModels.IsLocalNtr(...)`.
   - `SoraDemoCore` lấy mẫu hợp lệ đầu tiên của mỗi nhân vật trong `SoraCharacterModels.LocalOnly` để bắt đầu lượt mới. Giữ thứ tự menu để tránh đổi phím tắt.
4. **`Assets/SORA/Scripts/Editor/NtrMasterLocalPreviewMenu.cs`:**
   - Nạp thêm prefab `<TenPreview>.prefab` trong `OpenPreviewScene()`, `SelectPreviewPrefabs()` và `CapturePreview()` (sắp xếp vị trí X hợp lý để chụp đủ toàn thân và cận mặt).
5. **`Assets/SORA/Tests/Editor/NtrMasterIntegrationTests.cs`:**
   - Bổ sung kiểm tra `<ModelId>` trong danh sách `LocalOnly`, load được từ `Resources`, `Animator.isHuman`, không chứa shader/script cấm, và `SoraCharacterExpression` bind được kênh mặt hợp lệ.

---

### Bước 6 — Kiểm định 3 tầng (Bắt buộc trước khi xác nhận hoàn thành)

#### Tầng 1 — Kiểm tra Offline (cấu trúc, GUID & Python importer)
```powershell
python Tools/import_ntr_master_local.py
python Tools/validate_project.py
```
> **Lưu ý quan trọng:** `validate_project.py` **không** biên dịch C# và **không** kiểm tra được lỗi render hay animation trong Unity. Bắt buộc phải chạy thêm Tầng 2 và Tầng 3.

#### Kiểm tra bản cục bộ sau khi nhập hoặc đổi worktree

Git bỏ qua thư mục `Assets/SORA/Characters/LocalImported/NTRMaster` và file `.meta` đi kèm. Mỗi project Unity dùng thư mục riêng. Trước khi build, kiểm tra đúng project có bốn prefab và hai controller trong `NTRMaster/Resources/SoraCharacters`. Unity không tự nạp các tệp trích xuất dưới `Artifacts`.

Khi nhập lại vật liệu, chạy **SORA / NTR Master / Prepare local character materials**. Lệnh kiểm tra đủ ảnh trước khi sửa vật liệu dùng chung của prefab chơi và xem trước. Nếu thiếu ảnh, khôi phục đúng PNG cùng `.meta` từ `Texture2D` của nguồn riêng vào `NTRMaster/Textures`. Shader dùng mặt nạ gốc để giữ màu mắt, tóc, nếp áo và độ bóng từng vùng. Màu da được cân chỉnh cho chế độ Gamma và ánh sáng SORA. Hãy kiểm tra dưới mưa, lúc chạng vạng và trước cửa hàng sau khi thay đổi bộ lọc màu.

Sau khi tạo lại controller, chọn **SORA / NTR Master / Prepare local gameplay gaits** trong Unity. Lệnh chỉnh tốc độ đi, chạy và chạy nước rút, đồng thời đặt hai sự kiện `Footstep` theo nhịp từng clip. Đóng Editor và chạy kiểm tra từ thư mục project. Biến `$UnityExe` trỏ đến Unity 6000.3.7f1.

```powershell
Start-Process -FilePath $UnityExe -WindowStyle Hidden -Wait -PassThru -ArgumentList "-batchmode -projectPath `"$PWD`" -soraNtrReview -logFile `"$PWD/Logs/ntr-review.log`""
```

Đọc `Artifacts/NtrStreet/PlayMode/report.json` và kiểm tra mã thoát. Thiếu prefab hoặc sai nhân vật khởi động sẽ làm lượt kiểm tra này thất bại. Bản công khai có thể bỏ qua các bài EditMode phụ thuộc tài nguyên cục bộ.

#### Tầng 2 — Chụp Render kiểm chứng trực quan trong Unity (KHÔNG dùng `-nographics`)
Đóng Unity Editor nếu đang mở, hoặc chạy trực tiếp menu **`SORA -> NTR Master -> Capture complete model preview PNG`** trong Unity Editor. Nếu chạy batchmode:
```powershell
& 'E:\Unity-Editor\6000.3.7f1\Editor\Unity.exe' -batchmode -projectPath 'E:\TuanDuong\lap trinh kiem com\SORA-After-the-Rain' -executeMethod Sora.AfterTheRain.Demo.NtrMasterLocalPreviewMenu.CapturePreview -quit -logFile 'Logs\ntr-preview-capture.log'
```
Kiểm tra trực tiếp cả ảnh render lẫn báo cáo JSON trong `Artifacts/NTRMasterPreview/`:
- `ntr-models-fullbody.png` (toàn cảnh các model xếp cạnh nhau)
- `shinano-fullbody.png`, `shinano-closeup.png`, `male-closeup.png`
- `preview-report.json` ghi số blendshape, kênh chớp mắt và cười, số bản đồ màu bị thiếu và shader từng mẫu. Kiểm tra xương bằng EditMode.

#### Tầng 3 — Chạy EditMode Test Suite của Unity
```powershell
./Tools/Test-SORA.ps1 -UnityExe 'E:\Unity-Editor\6000.3.7f1\Editor\Unity.exe'
```
Đọc `TestResults/editmode.xml` và `Logs/editmode.log`: xác nhận 0 lỗi biên dịch C# và 100% test pass (bao gồm `NtrMasterIntegrationTests`, `CharacterModelTests`, `CharacterMotionTests`, `StoreIntegrityTests`, `WeatherTests`, `DemoSceneTests`).

---

### Bước 7 — Checklist Nghiệm thu & Bảng xử lý lỗi thường gặp

#### Checklist nghiệm thu nhanh cho mỗi model mới
- [ ] Hiển thị đủ **cơ thể + đầu/tóc + trang phục** đúng chiều cao, bàn chân chạm mặt đất `Y = 0`.
- [ ] Không có vùng da hay đồ lót đâm xuyên qua váy/áo/tất/giày khi đứng yên lẫn khi chạy/ngồi.
- [ ] Các xương phụ (nơ, vạt áo, tạp dề, đai lưng) di chuyển mượt theo thân, không bị xoắn 90° hay bay tách rời.
- [ ] Biểu cảm mắt nháy tự nhiên, chuyển được `Happy`/`Shy`/`Focused`, miệng/lông mày không bị biến dạng ngược.
- [ ] Không xuất hiện material hồng (thiếu shader) hoặc đen sì (thiếu map/sai normal `.meta`).
- [ ] `git status -sb` sạch các thư mục local-only (`Assets/SORA/Characters/LocalImported/NTRMaster/`, `Artifacts/`, `TestResults/`).

#### Bảng xử lý sự cố (Troubleshooting)

| Hiện tượng | Nguyên nhân gốc | Cách khắc phục chuẩn |
|---|---|---|
| Vào game chỉ thấy bộ đồ bay lơ lửng, mất người | Chỉ lấy prefab trang phục rời mà không ghép với thân gốc `Shinano_kisekae` | Dùng `build_complete_shinano_prefab()` cho Mẫu A để gộp base body + head + hair + outfit |
| Xương phụ áo/váy bị gãy, xoắn hoặc gập sai khớp | Map xương theo tên ngắn thay vì full path, hoặc outfit có rest transform khác base (ví dụ `Butt.L/R`) | Chỉ match theo đường dẫn tương đối đầy đủ từ `Armature`, và tự động sinh xương con `*_ClothOffset` bù delta |
| Da chân/ngực/đồ lót đâm xuyên qua đồ | Chưa kích hoạt `Body_base` shrink blendshape, thiếu `Toe_heels`, hoặc còn giữ mesh bị `skinMask` che | Sao chép đủ `PutOnBlendShapeProps` từ asset cấu hình (`NormalAll_0` / `ServantAll`) và loại các mesh bị cutoff che |
| Model nam/phụ lộ đồ nhạy cảm hoặc mesh thừa | Copy cả scene/prefab nguồn mà không lọc whitelist SFW | Khai báo whitelist `keep_mesh_names` nghiêm ngặt trong `male_configs` và lọc material NSFW |
| Mặt đơ hoàn toàn, không nháy mắt hoặc clip `Shy` mất tác dụng | Blendshape trong `.anim` bị AssetRipper băm thành `path_0x<CRC32>` hoặc `SoraCharacterExpression` chưa khớp tên kênh | Chạy `unhash_clip_blendshapes()` trong importer và kiểm tra alias tên kênh trong `SoraCharacterExpression.BindingSpecs` |
| Material bị hồng hoặc mất chi tiết nổi (normal bị tối/bóng sai) | Còn sót dummy shader của AssetRipper hoặc texture normal chưa đặt `textureType: 2` | Chạy `cleanup_dummy_shaders()`, ép URP Lit GUID `933532a4fcc9baf4fa0491de14d08ed7`, và gọi `set_normal_map_metas()` |
| Mở bản phố nhưng chỉ thấy model thử nghiệm | Thư mục nhân vật riêng chỉ tồn tại ở project cũ | Kiểm tra tài nguyên ở đúng worktree, chạy `-soraNtrReview` rồi build lại |

---

## 4. Minh họa kết quả Render Unity

Ảnh Play Mode dưới đây so sánh URP Lit ở bên trái với Character Toon ở bên phải. Hai mẫu Tei Akiko do dự án tạo dùng cùng nguồn sáng lạnh. Mẫu này minh họa shader mà không dùng tài nguyên NTR riêng.

![So sánh hai shader trên Tei Akiko](Media/Changelog/sora-modular-toon.png)

Các ảnh bên dưới ghi lại lần ghép ban đầu bằng URP Lit trong Unity **6000.3.7f1**. Ảnh đối chiếu nhân vật NTR mới nằm trong `Artifacts/NtrLook` trên máy của chủ dự án.

- Toàn thân cả 4 nhân vật (`KevinNTR`, `RenNTR`, `ShinanoServantNTR`, `ShinanoClothNTR`):  
  ![All four modular models](Media/Changelog/sora-modular-all-four-fullbody.png)
- Toàn thân hai mẫu nữ (`ShinanoServantNTR` & `ShinanoClothNTR`):  
  ![Shinano models fullbody](Media/Changelog/sora-modular-shinano-fullbody.png)
- Cận cảnh khuôn mặt và biểu cảm nữ:  
  ![Shinano models closeup](Media/Changelog/sora-modular-shinano-closeup.png)
- Cận cảnh khuôn mặt và biểu cảm nam (`KevinNTR` & `RenNTR`):  
  ![Male models closeup](Media/Changelog/sora-modular-male-closeup.png)

