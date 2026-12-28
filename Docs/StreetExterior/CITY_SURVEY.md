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

Kho gồm **17 prompt cho 60 mã**, liên kết với 64 vị trí trong [CITY_WORK.csv](CITY_WORK.csv). Mỗi mã thuộc đúng một nhóm, có thể dùng thử ở nhiều nơi. [Danh mục](CITY_ASSETS.csv) ghi kích thước đề xuất và phân biệt mẫu mới, biến thể và ảnh định hướng. Xem thêm [kho hiện có](ThreeJS-Alley.md).

| Nhóm | Nội dung | Số mã |
|---|---|---:|
| P01–P03 | Nhà tại bốn mặt phố ưu tiên, nhà hẹp, cửa hàng | 10 |
| P04 | Tường, cổng, sân và giàn phơi | 5 |
| P05–P06 | Cây sân vườn, hàng rào và cây lớn | 6 |
| P07–P08 | Ô tô, xe tải, xe đạp và xe tay ga | 5 |
| P09–P10 | Đồ gia đình, quầy nhỏ và tiện ích ven đường | 6 |
| P11–P12 | Hạ tầng và cụm nhà hậu cảnh | 8 |
| P13–P14 | Vật liệu PBR, sáu kênh mỗi mẫu | 10 |
| P15 | Decal vệt nước, rêu, vết nứt và gỉ | 4 |
| P16–P17 | Ảnh phối cảnh và hình in | 6 |

### Cách dùng

Từ gốc dự án có [city_assets.py](../../Tools/StreetExterior/city_assets.py), chạy PowerShell với Python 3.9 trở lên khi cần tạo lại kho.

```powershell
python Tools/StreetExterior/city_assets.py
Start-Process .\LocalReferenceAssets\CityInbox\index.html
```

1. Mở kho trong Edge hoặc Chrome. Chọn **P01** và bấm **Sao chép P01 · 4 mã**. Dán một lần vào công cụ tạo tài nguyên. Phần mô tả, nơi lưu, kiểm tra và cập nhật bảng nằm chung trong prompt. Bộ lọc và nút chọn mã chỉ thay nội dung tra cứu. Nút sao chép luôn lấy cả nhóm.
2. Với công cụ có quyền ghi file và chạy Python, prompt yêu cầu lưu riêng từng mã rồi chạy lệnh cập nhật. Nếu công cụ chỉ cho tải về, lưu đúng tên dưới `LocalReferenceAssets/CityInbox/Files/<mã>/`, sau đó chạy lệnh dưới prompt. Ví dụ cho nhóm đầu là `python Tools/StreetExterior/city_assets.py --update P01`. Tải lại trang để xem kết quả. Có thể dùng `--update ALL` để kiểm kê toàn bộ.
3. Mỗi model cần một GLB và một ảnh xem trước, ví dụ `Files/NHA-01/NHA-01.glb` và `Files/NHA-01/NHA-01_Ref.png`. Mỗi vật liệu cần sáu PNG với hậu tố `_BaseColor`, `_NormalGL`, `_Roughness`, `_AO`, `_Height`, `_Metallic`. Mỗi ảnh, hình in hoặc decal dùng một PNG tên theo mã. Bản thử đặt trong thư mục con để tránh trộn kênh với bản chính.
4. Mở `THEO_DOI.csv` để xem `nhom_prompt`, `tep_da_nhan` và `tinh_trang_tep`. Lệnh cập nhật ba cột này cho nhóm đã chọn, lưu bản trước thay đổi vào `Backups/` và giữ các trường nhập tay. Ghi nguồn, quyền sử dụng, bản chọn và quyết định duyệt vào các cột riêng. Đóng bảng nếu Excel đang khóa file.

**Kiểm kê** chỉ xét tên, vị trí và phần đầu file GLB hoặc PNG. Nút **Kiểm tra thư mục Files** chỉ cho xem nhanh và tải báo cáo riêng. Các file `index.html`, `PROMPTS.md`, `THEO_PHO.csv` được tạo lại từ danh mục. Khi bổ sung mã mới, thêm cả dòng tương ứng vào bảng theo dõi cũ. Ảnh tham chiếu Unity hiển thị khi có dữ liệu `survey03` trên máy.

**Tích hợp sau khi duyệt.** Thư mục nhận nằm ngoài `Assets` và đã được Git bỏ qua. Giữ ảnh riêng tại máy. Đối chiếu nguồn và quyền sử dụng, ghi tài nguyên bên thứ ba vào [sổ tài nguyên](../ASSET_REGISTER.csv). Đo kích thước và hướng sau import, kiểm tra UV, chuyển roughness sang smoothness theo shader URP, thử va chạm và lối đi. Chỉ cập nhật CITY_WORK khi đã chọn phương án cụ thể.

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

Công cụ dùng lưới V04, 75 lô gốc và sàn MART. Với mỗi hộp va chạm `House` thực sự có trong lần đo, công cụ đối chiếu tâm và kích thước XZ với `CityFrontages.json` để lấy mã nhà và hướng mặt tiền. Xuất bản đồ trước khi chỉnh bố trí. Nhà mới tô màu đỏ mận, để trống kích thước mesh chưa đo. Diện tích chỉ tính hộp thân nhà, không gồm mái, cổng hay sân. Dải ngoài vẫn đánh dấu RIM kể cả khi đã có hậu cảnh sau rào. Giữ các lần đo cũ để so sánh.

## Ngoại cảnh cục bộ ngày 17/12

Trong Unity, chọn **SORA / Alley / Prepare local city surfaces** trước lần Play đầu. Mục này tạo bản sao 10 bộ PBR, 4 decal và 2 hình in. Tệp đã có được giữ nguyên. Thư mục `Assets/SORA/Environment/LocalImported/City/` nằm ngoài Git. Unity có thể đóng gói tài nguyên trong Resources vào bản build, vì vậy chỉ dùng bản có gói riêng để đánh giá tại máy. MAT-01, MAT-10, DEC-01 và hai hình in được dùng trực tiếp. Các bản khác để đối chiếu trước khi thay bề mặt nhúng.

[CityFrontages.json](../../Assets/SORA/Resources/Alley/CityFrontages.json) ghi vị trí thế giới Unity theo mét, góc Y theo độ và hộp va chạm riêng. Mỗi lần chơi, glTFast đọc `LocalReferenceAssets/CityInbox/Files/<ID>/<ID>.glb` từ gốc dự án hoặc cạnh tệp thực thi. Mỗi mã tạo một mẫu dùng lại trong bộ nhớ. Chỉ dùng GLB tĩnh tự chứa từ nguồn tin cậy. Khi thay GLB, giữ gốc và hướng, kiểm lại kích thước, vật liệu, hộp va chạm và mái che trước khi duyệt. Thiếu model thì bỏ qua cụm liên quan. Thiếu vật liệu cục bộ thì dùng bề mặt nhúng.

Mười nhà mới bổ sung vào các ô thưa. Quán góc B02 dùng V3-2-E, chừa đường từ H2. Dải nam V2-2-E dành 1,5 m đi xuyên sân. B09 đổi thứ tự nhà. Ba mẫu xe dùng chỗ đỗ cũ. Bốn hướng hậu cảnh nằm sau các dải đỗ. Khi đủ gói, bản đồ đếm 86 công trình kể cả MART. Giữ bản đồ `survey03` với 76 công trình để đối chiếu.

Chạy như lệnh khảo sát với tên mới. Thay `-citySurvey` bằng `-cityFull -alleyProfile -alleyFilm` để so 35 cặp ảnh Play Mode 1080p, thử lối vào từ H2, sân B05, mái hiên và cửa MART, đo hai tuyến rồi ghi 360 khung JPEG ở 30 khung/giây. Vị trí và hướng của các mẫu được ghi vào `frontages.tsv`. Ảnh `night-test` dùng ánh sáng thử trong Editor. Game chưa có đồng hồ ngày đêm. Ảnh tắt lớp GLB vẫn giữ nhịp nhà B09, nhà cuối đường và chỉnh sửa tán cây. Đối chiếu 121 góc `-citySurvey` với `survey03` để xem cả ba thay đổi này. Dùng `-cityB05` thay `-cityFull` để chỉ bật tắt riêng V2-2-E. Dùng `-alleyPortable` độc lập để tắt gói ngoại cảnh riêng. Không chạy công cụ tạo atlas trên thư mục ảnh đối chiếu.

Để kiểm tra Windows riêng, dùng `-batchmode -quit -executeMethod Sora.AfterTheRain.Demo.Editor.SoraDevAutomation.BuildCityReview` cùng `-projectPath` và `-logFile`. Lệnh giữ scene hiện tại, xuất vào thư mục có dấu thời gian dưới `Builds/`. Chỉ sao chép 40 GLB đã kiểm tra vào `LocalReferenceAssets/CityInbox/Files/<ID>/<ID>.glb` cạnh EXE để chạy cục bộ. Mở EXE bình thường để chơi.

Khi đo, đặt thư mục làm việc là thư mục EXE và chạy với `-batchmode -force-gfx-mt -force-d3d11 -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -cityProfile -logFile <đường-dẫn-mới>`. Kiểm tra log có `kGfxThreadingModeThreaded`. Nếu thiếu `-force-gfx-mt`, chế độ batch có thể dùng một luồng. Bản kiểm tra dùng camera vẽ vào RenderTexture 1080p, bỏ qua 75 khung đầu rồi chụp ảnh trước khi đo mỗi tuyến trong 14 giây. Bộ đo tạm ngưng đầu vào và điều khiển tự động của nhân vật. Số đo không bao gồm bước hiển thị cửa sổ. So cả FPS trung bình và thời gian khung hình P95 với mốc 41,67 ms cho 24 FPS.
