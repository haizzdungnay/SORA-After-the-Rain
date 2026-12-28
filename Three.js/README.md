# Three.js tham khảo

![Đầu hẻm Tokyo sau mưa, chụp từ Chrome](views/dusk.jpg)

Đi dọc 56 m đường dân sinh ở Tokyo lúc 18:42. Dừng cạnh cột điện đầu tiên, nhìn xuống vũng nước rồi ngẩng lên để đối chiếu dây điện và mây trong ảnh phản chiếu. Qua hai xe đạp, đi bên trái xe kei rồi quay lại nhìn dãy nhà phía sau.

## Chạy từ thư mục gốc SORA

Cần Node.js với npm, Python 3 và trình duyệt hỗ trợ WebGL2 với `EXT_color_buffer_float`. Bật tăng tốc đồ họa trong trình duyệt.

```powershell
Set-Location Three.js
npm ci
npm start
```

Mở [127.0.0.1:4173](http://127.0.0.1:4173/). Lần đầu cần vài giây để dựng hình và tính ánh sáng. Sau khi cài Three.js, cảnh chạy cục bộ. Nhấn Ctrl+C ở cửa sổ lệnh để dừng máy chủ.

| Thao tác | Điều khiển |
|---|---|
| Đi bộ | W A S D |
| Nhìn quanh | Kéo chuột hoặc phím mũi tên |
| Về điểm xuất phát | R |
| Ẩn hoặc hiện hướng dẫn | H |
| Toàn màn hình | Nút góc trên bên phải |
| Cảm ứng | Kéo nửa trái để đi, nửa phải để nhìn |

Máy quay cao 1,61 m. Tùy chọn giảm chuyển động của hệ điều hành tắt độ rung theo bước chân. Hẻm có giới hạn hai đầu. Người chơi đi ngoài đường, nhà chỉ dựng ngoại thất.

## Hình ảnh và ánh sáng

| Mặt đường | Xe đạp và dây điện | Đèn pha |
|---|---|---|
| [![Bóng mây và dây điện trên nhựa đường](views/puddle.jpg)](views/puddle.jpg) | [![Khúc cua với xe đạp bên phải](views/walk.jpg)](views/walk.jpg) | [![Xe kei và cửa sổ gần cuối hẻm](views/headlights.jpg)](views/headlights.jpg) |

- `houses.js`, `gardens.js` và `street.js` dựng hình theo mét. Các hoa văn, lá, biển tên và vết ẩm được tạo bằng mã. `kit.js` gom các vật cùng hình học và vật liệu để vẽ theo nhóm.
- `sky.js` lấy mẫu thể tích mây theo tia nhìn khi khởi tạo. `light.js` tính ánh sáng gián tiếp trên lưới cách nhau 40 cm, ước lượng phần trời nhìn thấy và một lần phản xạ khuếch tán từ các bề mặt lớn. Mây, bóng đổ và ánh sáng hắt cố định trong lượt đi. Lưới thưa có thể để lọt sáng ở vách mỏng.
- `road.js` cập nhật ảnh phản chiếu phẳng theo máy quay. Độ nhám, vết nứt và gợn nước làm thay đổi độ rõ của ảnh. Kính xe và gương cầu dùng bản đồ phản chiếu tĩnh của hẻm.
- `camera.js` xử lý đi bộ, va chạm, đổ bóng tiếp xúc, quầng sáng, phơi sáng theo độ chói, méo ống kính và hạt phim. Khung hình trung gian dùng HDR 16 bit dấu phẩy động mỗi kênh, sau đó chuyển về dải sáng màn hình thông thường.

## Kiểm tra

Ảnh trên chụp trực tiếp từ Chrome 158 trên Windows ở 1600 × 900. Bốn đoạn đi bộ đo được khoảng 75 khung hình/giây trên RTX 3050 Laptop. Tốc độ tùy máy. Đã thử với bàn phím, chuột, toàn màn hình, đổi kích thước, va chạm xe và cảm ứng mô phỏng trong Chrome. Chưa thử trên điện thoại thật.

Trong thư mục `Three.js`, chạy `python check.py` nếu có Chrome và thư viện Python Playwright. Phép thử mở máy chủ tạm trên loopback, kiểm tra khung hình WebGL, đi, đổi góc nhìn và trở về điểm đầu. Unity dùng quy trình kiểm tra riêng của SORA.

## Tham chiếu thị giác

Ảnh dùng để quan sát tỷ lệ và ánh sáng. Cảnh không tải hay đóng gói ảnh tham chiếu.

- [Đường dân cư Ikenohata, Tokyo](https://commons.wikimedia.org/wiki/File:Residential_street_in_Ikenohata_2,_Tait%C5%8D,_Tokyo,_Japan,_2024_May.jpg) và [hẻm nhà gỗ ở Obama](https://commons.wikimedia.org/wiki/File:Narrow_street_of_old_wooden_houses,_Obama,_September_2017.jpg)
- [Cây thông và mái nhà ở Tsuruga](https://commons.wikimedia.org/wiki/File:Street_of_old_wooden_houses_with_pine_tree,_Matsushima,_Tsuruga,_June_2017.jpg) và [cột điện Nhật Bản](https://ja.wikipedia.org/wiki/電柱)
- [Mây giông lúc hoàng hôn ở Albury](https://commons.wikimedia.org/wiki/File:Cumulonimbus_sunset_detail,_Albury_NSW_Australia.jpg) và [đèn phản chiếu trên đường ướt ở Carrickfergus](https://commons.wikimedia.org/wiki/File:Carrickfergus_at_twilight_%283%29_-_geograph.org.uk_-_968637.jpg)

Thư viện chạy duy nhất là [Three.js r187](https://github.com/mrdoob/three.js/tree/r187), theo [giấy phép MIT](https://github.com/mrdoob/three.js/blob/r187/LICENSE). Cảnh chạy độc lập với Unity, không truy cập dữ liệu lưu của game.
