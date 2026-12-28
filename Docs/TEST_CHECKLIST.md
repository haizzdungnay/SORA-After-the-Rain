# QA Smoke Checklist — SORA Unity Interaction Prototype v0.1

**Chua duoc xac nhan chay thuc te trong Unity Editor.** Danh dau lai sau khi thu tren Windows.

| ID | Thu nghiem | Ket qua mong doi | Trang thai |
|---|---|---|---|
| QA01 | Generate Scene tu menu | Luu `Assets/SORA/Scenes/SORA_Prototype.unity`; scene duoc dua vao Build Settings | [ ] |
| QA02 | Play | Co 2 anh em, 3 NPC, POS, ke, kho, duong, mua | [ ] |
| QA03 | WASD + Shift | CharacterController di chuyen, khong xuyen san | [ ] |
| QA04 | Di chuột, lăn chuột, đi sát tường rồi đi ra | Xoay tự do, giữ góc khi dừng, tránh tường rồi về mức zoom đã chọn | [ ] |
| QA05 | Switch Tab x20 | Khong reset boi canh, nguoi kia tiep tuc hoat dong | [ ] |
| QA06 | POS scan E lan 1 | Tao draft, CHUA tru hang, CHUA tang doanh thu | [ ] |
| QA07 | POS E lan 2 | Tru ke -1, cash +380, sales +1 dung 1 lan | [ ] |
| QA08 | Scan -> Tab | Draft bi huy, cash/stock khong thay doi | [ ] |
| QA09 | Nhan thung hang E x2 | Chi cong 6 hang 1 lan | [ ] |
| QA10 | Xep ke E | Truyen toi da 3 mon tu kho sang ke | [ ] |
| QA11 | Kiem ke | Tong ke + kho chinh xac | [ ] |
| QA12 | NPC: Toshiharu / Akiko | 2 bo diem affinity/trust rieng | [ ] |
| QA13 | Ket ca | Hien so don, tong doanh thu, ton kho | [ ] |
| QA14 | F5 / F9 | Khoi phuc du lieu va vi tri 2 nhan vat | [ ] |
| QA15 | Tat/mo Play | State reset neu khong Load (dung voi demo) | [ ] |
| QA16 | Space tren mat dat | Vao Jump 1 lan, roi Fall, Land, ve Locomotion; khong nhay lien tuc | [ ] |
| QA17 | Space giua khong khi | Khong co nhay thu hai | [ ] |
| QA18 | Di khoi mep bac/bo via | Vao Fall roi Land; khong nhay nhap Fall khi buoc qua bac thap | [ ] |
| QA19 | Đứng yên, giữ Q/R rồi di chuột ở góc thứ ba | Q/R xoay người, chuột chỉ xoay camera, C hoặc chuột giữa căn lại | [ ] |
| QA20 | Doi 6 model (1-6) roi lap QA16-QA19 | Moi model chay du 11 clip, khong vo rig | [ ] |
| QA21 | Ctrl doi di bo; Shift chay nhanh; tha WASD | Walk/Jog/Run tang giam toc; dung vao tuong khong chay tai cho | [ ] |
| QA22 | Dung cho, roi di/nhay/mo M | Nhin quanh/duoi vai; input ngat idle kip thoi | [ ] |
| QA23 | Nhay tu Land/Turn/idle; bam Space khi dang roi | Nhay duyet boi vat ly, Animator theo kip; khong nhay hai lan tren khong | [ ] |
| QA24 | Di tren doc/bac va vung nuoc | Chan bam nen trong gioi han; am thanh/splash theo nhip chan | [ ] |
| QA25 | V, Tab, V rồi giữ Alt và bấm nút đổi góc | Giữ hướng và mức zoom, chỉ ẩn người đang điều khiển khi nhìn từ mắt | [ ] |
| QA26 | Mở menu, hội thoại, bảng thời tiết và chuyển cửa sổ | Con trỏ tự do, camera không xoay hay zoom khi bấm giao diện, trở lại không giật góc | [ ] |

## Bug report template

- **Unity Editor version:**
- **Renderer / URP pipeline:**
- **Platform/OS/GPU:**
- **QA ID:**
- **Steps to reproduce:**
- **Expected:**
- **Actual:**
- **Console error / stack trace:**
- **Screenshots / Video:**

## Umbrella and weight transfer - 2026-11-13

- [ ] Manual keyboard walkthrough: walk/jog/sprint, stop then reverse, pivot, jump during start/stop, reopen model menu and save/load with an umbrella.
- [ ] Check both twins independently across rain/clear and indoor/outdoor roof boundaries; folded prop stays in hand; brief threshold flicker does not flap the canopy.
- [ ] Review all six model grips, canopy/head clearance, secondary bone motion and shoe contact in the actual Windows build.
- [ ] Target-PC frame time and cloth/finger intersection art QA.
- Scripted test/build evidence: `Docs/CHARACTER_WEATHER_MOTION_REPORT_2026-11-13.md`.

## Optional umbrella rack - 2026-11-16

- [ ] Start a new game in rain: both twins have empty hands, normal free-arm locomotion and unrestricted idle variations.
- [ ] Approach the rack outside, beside the entrance: E offers take/return and acts only when pressed. Entrance remains clear.
- [ ] After taking an umbrella, verify rain/roof opening/folding, then return it while open: prop disappears and arm/fingers resume base animation.
- [ ] Take with one twin, Tab twice and change models: each twin retains its own choice. F5/F9 restores both choices, including returned umbrellas.
- [ ] Load an old schema-1 save: no umbrella is equipped automatically. POS cash/stock and per-twin relations remain intact.
- Scripted test/build evidence: `Docs/UMBRELLA_OPTIONAL_REPORT_2026-11-16.md`.
