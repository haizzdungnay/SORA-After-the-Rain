# Khảo sát khu phố SORA · 16/12/2026

[Kho prompt và nơi nhận file](#kho-prompt-tạo-tài-nguyên) · [Bảng theo dõi 64 hạng mục](CITY_WORK.csv) · [Công cụ xuất bản đồ](../../Tools/StreetExterior/city_survey.py)

Mốc gameplay `ab92e67`, Unity 6000.3.7f1, D3D11, Play Mode sau mưa, V03 + V05 + V06 và mặt nhà cục bộ. Chưa dời nhà, xe, camera gameplay hoặc điểm tương tác. Dữ liệu chi tiết và ảnh Unity chỉ lưu dưới `Artifacts/ThreeJS/<lần đo>/`. Bản dùng bộ nhà công khai có thể khác.

## Nên xem gì trước

| Thứ tự đề xuất | Mặt phố | Ô | Tâm vùng thử X, Z (m) | Ngang theo phố × sâu (m) | Cần kiểm tra |
|---|---|---|---|---|---|
| 1 | V2-2-E | B05 | −17.5, 10.3 | 13 × 8 | Cùng ô SORA MART. Thử một mặt nhà hẹp giữa NE-02 và NE-04, chừa lối vào sân. |
| 2 | V2-1-E | B04 | −17.5, −34.5 | 13.4 × 8 | Tiếp nối phía nam qua H2. Giữ khoảng mở và phân biệt hai góc SE-02, SE-04. |
| 3 | V4-2-W | B02 | 51.5, 10.35 | 13.7 × 8 | Bổ sung nhịp mặt chính giữa NW-01 và NW-04. Kiểm tra cả bãi xe đối diện. |
| 4 | V4-1-W | B01 | 51.5, −34.4 | 13.4 × 8 | Kiểm tra hướng cổng giữa SW-01 và SW-04. Bốn nhà hiện chỉ dùng hai mẫu. |

Bốn mặt này có hông nhà hai đầu nhưng không có mặt chính hướng ra đường. Các kích thước trên là giới hạn khảo sát, chưa phải kích thước prefab. Giữ lối băng qua sân, kiểm tra chân tường, cửa, camera và tầm nhìn tại giao lộ trước khi duyệt. Ưu tiên dựng thử một đoạn rồi chụp lại cùng góc. Không cần lấp kín sân.

- **Mật độ chênh lệch.** B01, B02, B04 và B05 có bốn công trình mỗi ô, tính cả sàn MART. Tổng diện tích hộp lô và sàn lần lượt chiếm 25,3%, 23,9%, 25,1% và 31,4% của mỗi ô 36 × 36 m. B03, B06, B07, B08 và B09 có 12 mỗi ô, cùng đạt 77,6%. B03 và B09 trùng mẫu nhà ở cả 12 vị trí tương ứng. Xem góc trên cao trước khi thêm mật độ hoặc thay đổi nhịp mái.
- **Góc B02.** V3-2-E còn tổng cộng 26,5 m không gặp lô trong dải 10 m. Vùng thử phía này giao với H2-3-N, lại có dây nhánh. Chọn một hướng hoặc chia lại góc. Tổng cộng 11 vùng thử nội khu, gồm cả hai phương án này. Số vùng không tương đương số nhà cần thêm.
- **Biên.** Cả 12 dải đối diện các ô ngoài đều vướng xe. Ảnh dọc tuyến cho thấy nền trời lộ sau bãi xe và hai bên nhà chặn cuối đường. Thử lớp hậu cảnh, hàng rào hoặc cây theo từng đoạn trước khi tính dời xe. 16 nhà sau rào chỉ làm nền, không cộng vào 76 công trình. Mỗi đầu đường có mã riêng để rà hai góc bên.
- **Giữ lối vào.** Cửa MART ở (0, −5.25). Giữ khoảng X từ −7.2 tới 7.2, Z từ −8 tới −5, cả giá ô và ghế. Kiểm tra vào ra, AI, tầm nhìn, mái che mưa và chân người chơi. Khi đổi cảnh, đo lại FPS tại 1080p theo mốc 24 FPS.

## Đọc bản đồ và cập nhật

Mở `atlas/index.html` trên máy, không cần máy chủ. Chọn mã, bấm vùng nét đứt hoặc dùng danh sách, rồi bấm ảnh để mở PNG gốc. Giữ thư mục atlas cạnh các PNG. Mỗi ảnh là một góc phối cảnh. Riêng ảnh F- dùng mặt cắt gần 4,5 m để loại tán cây, dây và ban công ở phía máy ảnh. Dùng ảnh dọc đường để kiểm tra tầm nhìn khi chơi.

- Tọa độ thế giới Unity tính bằng mét, +X sang phải (E), +Z lên trên (N). Gốc là tâm sàn cửa hàng. Từ dữ liệu tác giả sang Unity dùng X = 17 − x, Z = z − 12. Giữ nguyên ID gốc dù chữ E/W của lô hoặc xe có thể ngược hướng trên bản đồ.
- H1…H4 chạy ngang tại Z = −57, −12, 33, 78. V1…V4 chạy dọc tại X = −73, −28, 17, 62. Đường rộng 9 m. Đoạn 1…3 tăng theo X hoặc Z, từ tim nút đến tim nút dài 45 m. Đoạn 0 và 4 tới tâm rào. V2-2-E là phía đông đoạn 2 của V2. Mặt nhà phía ấy nhìn về tây.
- `blocks.csv`, `streets.csv`, `nodes.csv` ghi 9 ô, 40 đoạn và 16 giao lộ. `lots.csv` ghi ID, mẫu, hướng, hộp lô và hộp bao khối hiển thị gốc. X, Z là tâm, dx, dz là kích thước toàn phần. MART dùng sàn 14 × 11 m làm đại diện, không đo chiều cao. Nhà khác không tính mái hay trang trí gắn riêng trong kích thước mesh. House_08 đảo hướng theo mã Dress.
- `sides.csv` ghi 48 mặt phố. Trong dải sâu 10 m, front_m cộng bề ngang lô quay ra đường, free_m cộng khoảng không gặp bất kỳ hộp lô nào, kể cả hông nhà. Hai số không nhất thiết cộng thành 36 m. P1 có 0 m mặt chính, P2 trên 0 và dưới 15 m, P3 từ 15 m. RIM là phía rìa. Ngưỡng là đề xuất sàng lọc.
- `gaps.csv` lọc hình chữ nhật rộng ít nhất 6 m, sâu 8 m, lùi 2 m từ mép đường, cách góc 3 m và chừa 0,75 m hai bên lô lân cận. conflicts ghi vùng giao nhau. objects liên kết tới `objects.csv`, gồm xe, rào, biên, điểm tương tác và hộp bao các nhóm hiển thị trực tiếp trong district. Hình chiếu XZ có thể tính cả tán cây, dây trên cao. Không kiểm tra mọi mesh con, độ cao thông thủy, điều hướng hay va chạm khi đi bộ.
- `views.csv` ghi vị trí, góc và FOV của 64 ảnh dọc đường ở cao độ 1,61 m, 48 ảnh nhìn ngang phố từ 4 m (F-) và 9 ảnh trên cao từ 42 m. `city.json` gom các bảng tại thời điểm xuất. ID D và I theo thứ tự của lần đo, mã vùng sau @ có thể đổi khi dời lô.
- **Theo dõi lâu dài bằng CITY_WORK.csv.** Bảng này khởi tạo từ work.csv của lần khảo sát đầu, công cụ đo không ghi đè. Mỗi mặt phố hoặc đầu đường một dòng. Dùng id làm khóa, điền status, asset, owner, notes, verified_at. Giữ bản đã điền riêng, đối chiếu bằng id với lần sau. CSV chỉnh tay không tự đồng bộ về JSON, HTML hay Unity. Mỗi lần xuất cần thư mục mới.

## Kho prompt tạo tài nguyên

Dùng [danh mục 60 mã](CITY_ASSETS.csv) và [công cụ tạo kho](../../Tools/StreetExterior/city_assets.py). Mỗi mã chỉ tạo một lần rồi dùng thử ở một hoặc nhiều vị trí trong [CITY_WORK.csv](CITY_WORK.csv). Đây là danh sách đề xuất. Cột `use_vi` phân biệt mẫu mới, biến thể có thể tận dụng và ảnh định hướng. Tên prefab hoặc texture hiện có đối chiếu theo [bộ phố hiện tại](ThreeJS-Alley.md). Vị trí thử là phương án lựa chọn. Không cần đặt mọi món lên tất cả mặt phố liên kết.

Chạy từ gốc dự án khi cần khởi tạo hoặc cập nhật bộ prompt, dùng Python 3.9 trở lên.

```powershell
python Tools/StreetExterior/city_assets.py
Start-Process .\LocalReferenceAssets\CityInbox\index.html
```

1. Mở `LocalReferenceAssets/CityInbox/index.html` bằng Edge hoặc Chrome. Lọc **1 · Mẫu B05**. Chọn **ANH-01** để hình dung bố cục hoặc **NHA-01** để bắt đầu dựng nhà. Bấm vào mã phố để xem ảnh hiện trạng nếu có khảo sát cục bộ `survey03`. Giữ ảnh khảo sát trên máy.
2. Chọn một prompt tiếng Anh phù hợp và bấm **Sao chép prompt**. Dùng **Ảnh cho 3D** để tạo hình đơn nền sạch. Chuyển ảnh đó kèm prompt **Model 3D** sang công cụ dựng mesh. Công cụ viết code có thể dùng riêng prompt **Three.js → GLB**. Các prompt vật liệu tách ảnh màu và bộ PBR đồng bộ. Ảnh phối cảnh chỉ dùng để duyệt bố cục.
3. Lưu file vào `Files/<mã>/` theo đường dẫn trên thẻ. Ví dụ `Files/NHA-01/NHA-01.glb` và `Files/NHA-01/NHA-01_Ref.png`. Tên file gợi ý giúp nhận dạng phiên bản. Giữ đủ file phụ của FBX, OBJ hoặc glTF. Với vật liệu, giữ các hậu tố PNG `_BaseColor`, `_NormalGL`, `_Roughness`, `_AO`, `_Height`, `_Metallic`. Dùng thư mục con riêng cho các bản thử. Nên kiểm tra từng bộ PBR cùng phiên bản vì trang chỉ đếm hậu tố trong cùng mã.
4. Bấm **Chọn thư mục Files**, chọn thư mục đó trên máy rồi **Lưu kết quả CSV** nếu cần bản đối chiếu. Trang chỉ đọc tên và dung lượng trong phiên đang mở. Quét lại khi thay đổi file. Dùng `THEO_DOI.csv` cho tên file được chọn, công cụ, tác giả, bằng chứng sử dụng, trạng thái duyệt và ghi chú. Mỗi lần xuất lại chỉ cập nhật `index.html`, `PROMPTS.md` và `THEO_PHO.csv`. Giữ nguyên thư mục nhận và bảng nhập tay, kể cả khi thêm mã mới vào danh mục. Khi có mã mới, bổ sung dòng tương ứng vào bảng nhập tay.

| Đợt đầu, cùng mặt phố V2-2-E | Kết quả cần xem |
|---|---|
| ANH-01 | Phối cảnh B05 ở góc nhìn người đi bộ |
| NHA-01 | Nhà 7,6 × 6,4 × 7,5 m. Mặt chính hướng tây khi đặt vào B05. |
| SAN-01, CAY-01 | Tường thấp và thông đen tỉa tầng. Đo lại lối sân và dây điện. |
| XE-04, DO-01 | Xe đạp và kệ chậu cây trong sân |
| MAT-01, DEC-01 | Vữa ngà lặp được và vệt nước tách nền |

Thư mục nhận nằm ngoài `Assets` và đã được Git bỏ qua. Có file mới chỉ là bước tiếp nhận. Trước khi tích hợp, kiểm tra nguồn và quyền sử dụng, ghi tài nguyên bên thứ ba vào [sổ tài nguyên](../ASSET_REGISTER.csv), đo kích thước và hướng sau import, xem UV và kênh vật liệu, thử va chạm và lối đi tại vị trí thật. Chuyển roughness thành smoothness khi đóng gói cho URP theo shader đích. Không thay mã `asset` hoặc trạng thái trong CITY_WORK cho đến khi chọn phương án cụ thể.

## Đo lại từ gốc dự án

Đóng Editor của project. Dùng tên lần đo mới, thay đường dẫn Unity theo máy. Chạy PowerShell với GPU và Python 3.

```powershell
$name = 'survey04'
$editor = 'E:\Unity-Editor\6000.3.7f1\Editor\Unity.exe'
$dir = "Artifacts/ThreeJS/$name"
New-Item -ItemType Directory -Force -Path Artifacts/ThreeJS | Out-Null
if (Test-Path $dir) { throw "Đã có $dir" }
$arguments = "-batchmode -force-d3d11 -projectPath `"$PWD`" -logFile `"$PWD/$dir.log`" -alleyReview $name -citySurvey"
$p = Start-Process -FilePath $editor -ArgumentList $arguments -PassThru -Wait -WindowStyle Hidden
if ($p.ExitCode -ne 0) { throw "Xem $dir.log" }
python Tools/StreetExterior/city_survey.py $dir
```

Công cụ dùng lưới V04 và hệ thống 75 lô hiện có. Khi thay lưới, số lô, tên collider hoặc cách bố trí, cập nhật quy tắc nhận diện cùng kiểm tra tương ứng. Đo lại sau mỗi đợt, so ảnh và đối chiếu chênh lệch bằng mã mặt phố. Giữ các lần đo cũ để so sánh.
