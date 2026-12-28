# Phố sau mưa trong SORA

![Phố dân cư sau mưa, Unity Play Mode](../Media/Alley/corner.jpg)

Mở `Assets/SORA/Scenes/SORA_Prototype.unity` bằng Unity `6000.3.7f1`, nhấn **Play** và **Enter**. Mở **F8**, chọn **Sau mưa · Hoàng hôn** rồi đóng bảng bằng **F8**. Đi ra đường, đứng quay lưng về phía cửa hàng và rẽ trái về hướng mặt trời lặn (+X).

| Điều khiển | Tác dụng |
|---|---|
| **V** | Đổi giữa góc nhìn thứ ba mặc định và góc nhìn thứ nhất |
| **WASD** · **Ctrl** · **Shift** | Di chuyển, đổi nhịp đi chậm, giữ để chạy nhanh |
| Di chuột · con lăn | Nhìn quanh tự do, chỉnh khoảng cách ở góc thứ ba |
| Giữ **Alt** | Dùng con trỏ để chọn góc nhìn hoặc bấm các nút trên HUD |
| **Q** / **R** | Xoay nhân vật khi đứng yên, xoay hướng nhìn ở góc thứ nhất |
| **C** hoặc nhấn con lăn | Đưa camera về hướng nhân vật |
| **Tab** · **E** | Đổi nhân vật, tương tác |
| **F8** | Chọn thời tiết, cảnh sau mưa hoặc bật lại chu kỳ tự động |

Lựa chọn sau mưa dừng chu kỳ tự động như các lựa chọn thủ công khác. Mặt đường khô dần.

Khi đứng yên ở góc thứ ba, có thể xoay quanh nhân vật 360°. Camera giữ góc vừa chọn khi ngừng di chuột. Gặp tường hoặc kệ, camera thu vào rồi tự lùi về khoảng cách đã chọn khi hết vướng. Phím **V** chuyển góc trong 0,22 giây và giữ hướng ngang. Góc thứ nhất đặt mắt ở 91% chiều cao nhân vật khi đứng, 1,14 m khi ngồi, trường nhìn dọc 64°.

## Dùng lại từng tài nguyên

Chạy `git lfs pull` ở bản sao mới. Project đã có glTFast `6.20.0` và URP `17.3.0`.

| Cần chỉnh | Mở tại |
|---|---|
| Kéo thả đối tượng Unity | [35 prefab](../../Assets/SORA/Resources/Alley/Prefabs) |
| Chỉnh màu, phát sáng và độ nhám | [78 vật liệu dùng chung](../../Assets/SORA/Alley/Materials) và [9 vật liệu cho mặt đường, tường và hiệu ứng](../../Assets/SORA/Resources/Alley) |
| Chỉnh bề mặt | [62 PNG độc lập](../../Assets/SORA/Alley/Textures) gồm ảnh màu, hạt nhựa đường, vết nứt, normal, roughness, rèm, vữa, gỗ, lá và biển số |
| Sửa từng mesh | [35 GLB tự chứa](../../Assets/SORA/Alley/Models) và [thư viện Blender](../../ArtSource/Generated/ThreeJS/SORA-Alley.blend) |

Trong Blender 5.2.3, cảnh 01 trưng bày 35 collection. Cảnh 02 cho phép chọn từng **View Layer** để sửa tại gốc tọa độ. File có 364 mesh và 30 ảnh nhúng dùng trực tiếp. Các biến thể biển địa chỉ, bản đồ nhám và hiệu ứng bổ sung nằm trong thư mục PNG.

| Nhóm | Tên asset |
|---|---|
| Nhà hai tầng | `HouseA`, `HouseB`, `HouseC`, `HouseD` |
| Kiến trúc | `Roof`, `Wall`, `Siding`, `Door`, `Window`, `Balcony`, `Gutters`, `AC` |
| Cổng, sân | `Fence`, `Gate`, `Mailbox`, `Plaque`, `NoticeBoard` |
| Cây | `Pine`, `Broadleaf`, `Shrub`, `Pot`, `Planter`, `FlowerPot` |
| Điện và giao thông | `Pole`, `Streetlight`, `WireSpan`, `ServiceDrop`, `Mirror`, `Bike`, `Car` |
| Mặt đường | `Road`, `Drain`, `Grate`, `DrainRun`, `Manhole` |

Đơn vị mét. Mặt trước hướng +Z trong Unity. Đoạn đường rộng 4,5 m, dài 12 m. Mỗi rãnh dài 0,6 m, cả cụm dài 6 m. Dây dọc dài 18 m ở tỷ lệ gốc. Đèn nằm sẵn ở cao độ lắp trên cột. Prefab là phần hình ảnh. Map giữ collider và điểm tương tác riêng. Khi sửa cho một địa điểm, tạo prefab variant hoặc bản sao material để tránh đổi mọi nhà sử dụng chung.

## Tích hợp và giới hạn

Bản có tài nguyên môi trường cục bộ giữ 65 mặt nhà và cửa hàng, gắn thêm mái, ốp, cửa sổ, sân và đèn. Mười lô nền dùng nhà từ Three.js. Bản thiếu gói cục bộ đặt bốn mẫu nhà theo 75 lô có sẵn. Cửa hàng, nội thất, 42 xe Kenney và các điểm chơi vẫn dùng dữ liệu SORA. Ba xe kei dùng các vị trí và hộp va chạm của ba xe sát lề. Nhà bên kia 16 điểm chắn cuối đường chỉ tạo hậu cảnh.

Bầu trời HDR tính mây theo thể tích một lần. Thời tiết điều khiển màu trời, sương, ánh sáng và độ ướt. Game hiện có chu kỳ thời tiết, chưa có đồng hồ ngày đêm. Ánh hắt dùng ánh sáng môi trường ba hướng, nguồn sáng cục bộ và reflection probe. Đây là xấp xỉ thời gian thực của cảnh web. Mặt đường phản chiếu phẳng theo nhân vật, độ phân giải tối đa 960 px chiều ngang ở 30 Hz. Vỉa hè cao dùng probe. Các hiệu ứng theo camera và mưa cần runtime SORA.

![Phố chính, Unity Play Mode](../Media/Alley/east.jpg)
![Cùng góc khi mưa lớn](../Media/Alley/storm.jpg)

Ba ảnh trên chụp trực tiếp bằng Unity Play Mode 1920 × 1080 khi tắt gói môi trường riêng. Mặt nhà khác bản cục bộ. Mã bố trí ở [SoraAlleyDistrict.cs](../../Assets/SORA/Scripts/SoraAlleyDistrict.cs), ánh sáng ở [SoraAlleySky.cs](../../Assets/SORA/Scripts/SoraAlleySky.cs).

## Tái tạo bộ mẫu khi cần

Nguồn [Three.js tại 2e14ac0](https://github.com/haizzdungnay/SORA-After-the-Rain/tree/2e14ac0ea54f51c6357090fc6f5801d415c6e1b1/Three.js) dùng Three.js `0.187.0`. Chỉ quy trình xuất lại cần Chrome, Python Playwright và `npm ci` trong thư mục nguồn web. Truyền đường dẫn thư mục đó từ gốc project Unity.

```powershell
python Tools/StreetExterior/ThreeJS/export.py "<thu-muc-Three.js>"
```

Đầu ra ở `Artifacts/AlleyExport`. Kiểm tra khác biệt trước khi sao chép GLB và PNG sang `Assets/SORA/Alley/`. Giữ tệp `.meta` hiện có. Menu **SORA / Alley / Build missing materials and prefabs** đọc `materials.json` ở đầu ra và chỉ tạo các material, prefab còn thiếu. Khi tên phần hoặc cấu trúc mesh thay đổi, kiểm tra lại liên kết thủ công. Không cần chạy công cụ này để chơi.

## Kiểm chứng ngày 15/12/2026

| Lượt đi 1080p trong Play Mode | Khung hình | FPS trung bình | Thời gian khung hình trung vị | Phân vị 95% |
|---|---:|---:|---:|---:|
| Sau mưa | 939 trong 14,007 giây | 67,04 | 12,99 ms | 26,27 ms |
| Mưa lớn | 982 trong 14,046 giây | 69,91 | 12,10 ms | 27,51 ms |

Đo bằng RTX 3050 Laptop, Direct3D 11, sau 75 khung hình khởi động. Camera góc thứ nhất đi theo lộ trình lập trình sẵn, tắt giới hạn FPS, VSync, nhập liệu và ghi video. Chỉ số phản ánh riêng tuyến đo trong Editor. Các góc đông chi tiết còn nhiều lệnh vẽ. Chưa đo toàn bộ bản đồ trên nhiều máy.

EditMode đạt 91, lỗi 0, bỏ qua 9 do thiếu nhân vật tùy chọn. Cả hai nhân vật đi qua cửa hàng hai chiều. Tuyến mưa 420 khung hình ghi 14 lần nước bắn cho 14 lần chạm chân trên đường ướt, không phát sinh dưới mái hay trong cửa hàng. Kiểm tra ngoại cảnh đối chiếu 147 vùng va chạm ở độ chính xác 1 mm.

Để lặp lại, dùng Unity Editor ở `-batchmode` với GPU, `-projectPath`, `-logFile` và `-alleyReview <ten-moi>`. Mặc định chụp 11 góc vào `Artifacts/ThreeJS/<ten-moi>`. Chọn `-alleyPortable` để tắt môi trường riêng, `-alleyProfile` để đo FPS hoặc `-alleyFilm` để ghi 690 khung hình. Dùng thư mục mới cho mỗi lần chạy. Trình kiểm tra tự thoát sau khi hoàn tất.
