<p align="center">
  <img src="Docs/Media/GameUI/title.jpg" alt="SORA: After the Rain — Windows スタンドアロン版タイトル画面 (1600×900)" width="100%">
</p>

<h1 align="center">SORA: After the Rain</h1>

<p align="center"><strong>ふたりの生活。ひとつのコンビニ。雨の東京で始まる新しい日々。</strong></p>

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
  <a href="#プレイ映像スクリーンショット">映像・画像</a> ·
  <a href="#現在の実装範囲">機能</a> ·
  <a href="#操作方法">操作</a> ·
  <a href="#ローカルでの起動">起動手順</a> ·
  <a href="#技術スタック構成">構成</a> ·
  <a href="#ロードマップ">ロードマップ</a>
</p>

---

## プレイ映像・スクリーンショット

<p align="center">
  <a href="Docs/Media/Readme/sora-gameplay-camera.mp4">
    <img src="Docs/Media/Readme/sora-gameplay-camera.webp" alt="SORA: After the Rain — Unity Play Mode 360°自由回転カメラとVキー一人称視点切替" width="100%">
  </a>
</p>

<p align="center">
  <em>Unity <code>6000.3.7f1</code> / URP <code>17.3</code> Play Mode の実機キャプチャ — 雨上がりの夕暮れの SORA MART 前、360°自由回転、<strong>V</strong> キーによる一人称視点の切替、三人称視点への復帰。</em><br>
  <a href="Docs/Media/Readme/sora-gameplay-camera.mp4"><strong>▶ 720p 30fps MP4 を再生・ダウンロード</strong></a>
  <sub>· この映像にはローカルの <a href="Docs/CHARACTER_MODEL_LIBRARY.md">NTR Master</a> 外見を使用しています（モデル本体はGit対象外）。</sub>
</p>

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="Docs/Media/Readme/sora-heavy-rain.webp" alt="Unity Play Mode における SORA MART 前の大雨と濡れた路面反射" width="100%"><br>
      <strong>大雨と濡れた路面反射（Unity）</strong><br>
      <sub>動的な天候変化、濡れた路面の光反射、SORA MART 前の水たまり。</sub><br>
      <a href="Docs/Media/Changelog/sora-umbrella-motion-demo.mp4">▶ 傘・モーション MP4</a>
    </td>
    <td width="50%" align="center" valign="top">
      <a href="Docs/Media/Readme/sora-threejs-alley.mp4">
        <img src="Docs/Media/Readme/sora-threejs-alley.webp" alt="Chrome で収録した Three.js 独立版・雨上がりの東京路地" width="100%">
      </a><br>
      <strong>雨上がりの東京路地（Three.js 検証版）</strong><br>
      <sub>Chrome で収録した独立 WebGL2 / Three.js <code>r187</code> の路地シーン。</sub><br>
      <a href="Docs/Media/Readme/sora-threejs-alley.mp4">▶ 720p MP4 を見る</a> · <a href="Three.js/README.md">Three.js ガイド</a>
    </td>
  </tr>
</table>

### 実機スクリーンショット

<table>
  <tr>
    <td width="50%" align="center">
      <a href="Docs/Media/Alley/east.jpg"><img src="Docs/Media/Alley/east.jpg" alt="雨上がりの夕暮れの街並みと SORA MART（Unity Play Mode 1080p）" width="100%"></a><br>
      <sub><strong>雨上がりの夕暮れ・ポータブル路地キット</strong> — Unity Play Mode 1080p</sub>
    </td>
    <td width="50%" align="center">
      <a href="Docs/Media/Alley/storm.jpg"><img src="Docs/Media/Alley/storm.jpg" alt="夜の大雨の街並み（Unity Play Mode 1080p）" width="100%"></a><br>
      <sub><strong>夜の大雨</strong> — F8 天候プリセット（同アングル 1080p）</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center">
      <a href="Docs/Media/Alley/corner.jpg"><img src="Docs/Media/Alley/corner.jpg" alt="平面反射を伴う東京の住宅路地（Unity Play Mode 1080p）" width="100%"></a><br>
      <sub><strong>住宅路地と水たまり平面反射</strong> — Unity Play Mode 1080p</sub>
    </td>
    <td width="50%" align="center">
      <a href="Docs/Media/Changelog/sora-visual-phase1-after-checkout.png"><img src="Docs/Media/Changelog/sora-visual-phase1-after-checkout.png" alt="SORA MART 店内レジカウンターと商品棚" width="100%"></a><br>
      <sub><strong>SORA MART 店内・レジ周り</strong> — ライセンス確認済み 147 リソース使用</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center">
      <a href="Docs/Media/Changelog/sora-visual-phase1-after-front.png"><img src="Docs/Media/Changelog/sora-visual-phase1-after-front.png" alt="Trilight 照明と屋外傘立てのある SORA MART 外観" width="100%"></a><br>
      <sub><strong>外観照明と屋外傘立て</strong> — Trilight フェーズ1 調整</sub>
    </td>
    <td width="50%" align="center">
      <a href="Docs/Media/GameUI/guide.jpg"><img src="Docs/Media/GameUI/guide.jpg" alt="Windows スタンドアロン版 UI Toolkit 操作ガイド (1600×900)" width="100%"></a><br>
      <sub><strong>操作ガイド（UI Toolkit）</strong> — Windows スタンドアロン 1600×900</sub>
    </td>
  </tr>
</table>

---

## プロジェクト概要

**SORA: After the Rain** は、雨の東京を舞台にした三人称視点のコンビニ運営・ライフシミュレーション個人開発プロジェクトです。地方から上京した18歳の双子の大学1年生、**Tei Toshiharu (丁俊陽)** と **Tei Akiko (明子)** が、**SORA MART** でのアルバイトを通じて日々の仕事・人間関係・ドラマを経験します。

設計の中核:

- **共有される店舗経済:** 所持金、在庫、納品、シフト／クエスト進行は操作キャラクター切替後も維持されます。
- **安全なPOS境界:** 仮伝票の段階では課金せず、切替やキャンセルで安全に破棄。二重計上を防止します。
- **個別の人間関係:** お客さんとの親密度・信頼度は双子ごとに独立管理します。
- **根拠に基づく開発:** 静的CI、EditModeテスト、Play Mode検証、Windowsビルドの結果を明確に区別して記録しています。

**プロジェクトオーナー:** [Đinh Tuấn Dương / haizzdungnay](https://github.com/haizzdungnay) · AIを活用した開発 · Windows PC 先行、モバイルは後日検討。

[ゲーム設計書 (GDD v0.4)](Docs/GAME_DESIGN_DOCUMENT_v0.4.md) · [技術構成](Docs/ARCHITECTURE.md) · [ロードマップ](Docs/ROADMAP_GITHUB.md) · [変更履歴](CHANGELOG.md) · [路地キット解説](Docs/StreetExterior/ThreeJS-Alley.md) · [ポートフォリオ資料](Docs/PORTFOLIO.md)

---

## 現在の実装範囲

| システム | 実装内容 | 検証状況 |
|---|---|---|
| **ふたりの主人公** | 2体のコントローラー、`Tab` 切替（再生成なし）、非操作キャラの移動、`M` / `1–4` によるローカル [NTR Master](Docs/CHARACTER_MODEL_LIBRARY.md) 外見選択（Ren, Kevin, Shinano Cloth, Shinano Servant） | Play Mode で自動切替 100 回検証済み（ローカル NTR パッケージは Git 対象外） |
| **自由回転・一人称カメラ** | 360°自由回転、ズーム、障害物回避、向きとズームを維持した `V` 視点切替、`Alt` カーソル表示 | Play Mode・Windows 版で視点切替を自動検証済み（実機マウス操作感は未確認） |
| **店舗業務・POS** | POS仮伝票・確定・安全キャンセル、納品、品出し、棚卸し、シフト集計 | EditMode・Play Mode 自動検証済み（永続的な取引台帳は今後実装予定） |
| **SORA MART 小売仕上げ** | ライセンス確認済み 147 モデル（テクスチャ付き商品 104 点）、6本ゴンドラ配置、Trilight 照明、床／壁の質感分離、接地影と棚端遮蔽の修正 | [小売仕上げレポート](Docs/StreetExterior/Reports/2026-11-12-SORA-MART-RETAIL-FINISH.md) · [ビジュアルフェーズ1](Docs/StreetExterior/Reports/2026-11-16-VISUAL-PHASE1.md) |
| **東京の街並み・天候** | Three.js 由来のポータブル路地キット（35 prefab、62 テクスチャ、HDR夕暮れ空、平面反射）、任意のローカル 9 ブロック H2 都市、Saltline `F8` 天候・水たまり・足元しぶき・屋外傘立て（`E`） | [路地解説](Docs/StreetExterior/ThreeJS-Alley.md)（RTX 3050 Laptop 1080p Play Mode で約 67–70 FPS 測定） · [天候](Docs/StreetExterior/Reports/2026-11-12-SALTLINE-WEATHER.md) · [傘](Docs/UMBRELLA_OPTIONAL_REPORT_2026-11-16.md) · [モーション](Docs/CHARACTER_WEATHER_MOTION_REPORT_2026-11-13.md) |
| **UI Toolkit メニュー・HUD** | 東京路地背景のタイトル画面、HUD、操作ガイド（`F1`）、天候パネル（`F8`）、外見メニュー（`M`） | Windows スタンドアロン版（`1600×900`）で撮影確認済み |
| **人間関係・セーブ／ロード** | 成人仮NPC 3名の個別親密度・信頼度、スキーマ1 JSON（`F5`/`F9`）による店舗状態・位置・外見・天候・傘状態の保存 | EditMode・Play Mode 自動検証済み（アトミック保存・移行処理は予定） |

> **今後の予定:** 非操作キャラの本格的な店舗業務AI、客の行列、分岐クエスト／会話グラフ、本編ストーリー、複数PC環境での性能計測、商用ライセンス確認。

---

## 操作方法

| 入力 | 動作 |
|---|---|
| `Enter` / `M` / `1–4` | シフト開始・再開 / 外見メニュー / 外見を選ぶ |
| `WASD` / `Ctrl` / `Shift` | ジョグ移動 / 歩行切替 / ダッシュ |
| `Space` / `Q` / `R` | ジャンプ / その場で左回転・右回転 |
| `マウス移動` / `ホイール` | 360°自由に見回す / 三人称でズーム |
| `V` | 向きとズームを保ったまま三人称・一人称を切替 |
| `Alt 長押し` | カーソルを表示して HUD ボタンを操作 |
| `C` / `ホイールクリック` | キャラクター正面にカメラを戻す |
| `Tab` | 操作キャラを切替（POS仮伝票を破棄） |
| `E` | インタラクト、POSスキャン・確定、屋外傘立てで傘を取る／返す |
| `1` / `2` / `3` | 会話の選択肢 |
| `F1` / `H` / `F8` | 操作ガイド / HUD 表示切替 / 天候・雨上がりの夕暮れ設定 |
| `F5` / `F9` / `Esc` | クイックセーブ / ロード / メニュー・戻る・キャンセル |

---

## 技術スタック・構成

| レイヤー | 技術 |
|---|---|
| エンジン | Unity 6.3 LTS · `6000.3.7f1` |
| 言語・描画 | C# · Universal Render Pipeline `17.3.0` · glTFast `6.20.0` |
| 対象プラットフォーム | Windows x64 |
| 操作・UI | `CharacterController` · 旧 Input Manager · UI Toolkit |
| 保存形式 | `JsonUtility` によるスキーマ1 JSON |
| 検証・CI | Python 静的チェック · EditMode テスト 9 スイート（Unity Test Framework `1.6.0`） · GitHub Actions |
| Web 検証 | 独立 Three.js `0.187.0` / WebGL2 東京路地シーン |
| アセット運用 | Git LFS · Blender `5.2.3 LTS` |

```mermaid
flowchart TD
    Editor["Editor Scene Generator"] --> Core["SoraDemoCore"]
    Core --> UI["SoraGameUI (UI Toolkit)"]
    Core --> World["SoraDemoWorld"]
    Core --> State["SoraSaveData (Schema-1 JSON)"]
    World --> Twins["SoraDemoCharacter (双子の主人公)"]
    World --> Camera["SoraThirdPersonCamera (三人称 / 一人称)"]
    World --> Env["SORA MART + Alley / 任意都市"]
    World --> Weather["SoraWeather & SoraWetSurfaces"]
    World --> Interact["店舗オブジェクト & 客マーカー"]
    Core -->|"操作キャラ選択"| Twins
    Core -->|"切替時追従"| Camera
    State -->|"F5 / F9 セーブ・ロード"| Disk["ローカル保存ファイル"]
```

*`SoraDemoCore` は現在プロトタイプ上の複数責務を担当しています。サービス分割は [Docs/ARCHITECTURE.md](Docs/ARCHITECTURE.md) を参照してください。*

---

## ローカルでの起動

Git、**Git LFS**、Python 3、Unity Hub、**Unity Editor `6000.3.7f1`**（必要に応じて Windows Build Support）を用意してください。

```powershell
git clone https://github.com/haizzdungnay/SORA-After-the-Rain.git
cd SORA-After-the-Rain
git lfs pull
python Tools/validate_project.py
```

1. Unity Hub の **Add project from disk** からクローンしたフォルダを追加。
2. **`6000.3.7f1`** で開き、パッケージのインポート完了を待つ。
3. **SORA → 0. Configure Prototype Project**、続けて **SORA → 1. Generate Demo Scene** を実行。
4. プレイに必要なプライベート [NTR Master キャラクターパッケージ](Docs/CHARACTER_MODEL_LIBRARY.md) を `Assets/SORA/Characters/LocalImported/NTRMaster/` に配置。
5. *（任意）* オーナー保有の都市 ZIP を導入する場合は `python Tools/StreetExterior/install_private_city.py` を実行。
6. **SORA → 6. Play Demo**（または **F6**）で `Assets/SORA/Scenes/SORA_Prototype.unity` を開き Play Mode を開始。
7. **V** で視点を切替、**F8 → Sau mưa · Hoàng hôn** で雨上がりの夕暮れ表示を確認できます。

> 入力が反応しない場合は **Active Input Handling** を **Input Manager (Old)** または **Both** に設定してください。詳細は [README_START_HERE.md](README_START_HERE.md)。

<details>
<summary><strong>独立版 Three.js ブラウザ路地を起動する</strong></summary>

Node.js（npm）、Python 3、`EXT_color_buffer_float` 対応の WebGL2 ブラウザが必要です。

```powershell
Set-Location Three.js
npm ci
npm start
```

`http://127.0.0.1:4173/` を開きます。Unity とは独立して動作します。詳細は [Three.js/README.md](Three.js/README.md)。

</details>

<details>
<summary><strong>バッチテスト・Windowsビルド・ディレクトリ構成</strong></summary>

実行前に Unity Editor GUI を閉じてください:

```powershell
./Tools/Test-SORA.ps1
./Tools/Build-SORA.ps1 -SmokeOnly
./Tools/Build-SORA.ps1
```

既定以外の Editor パスを使う場合は `-UnityExe` を指定します。成果物は `Builds/Windows/SORA_After_the_Rain.exe` に出力されます。

| 項目 | 状況 |
|---|---|
| 構成・マニフェスト・GUID・リポジトリ検査（`Tools/validate_project.py`） | **PASS**（ローカル・GitHub Actions） |
| EditMode テスト（9 ファイル、Unity Test Framework `1.6.0`） | 最新記録（2026-12-15、[Alley レポート](Docs/StreetExterior/ThreeJS-Alley.md)）: **91 成功・0 失敗・9 スキップ**（任意ローカルアセット不足分） |
| Play Mode・Windows x64 ビルド | 自動ルート検証済み（[Alley](Docs/StreetExterior/ThreeJS-Alley.md)・[大雨](Docs/StreetExterior/Reports/2026-11-13-HEAVY-RAIN-STOREFRONT.md)・[小売仕上げ](Docs/StreetExterior/Reports/2026-11-12-SORA-MART-RETAIL-FINISH.md)）。手動QA・複数PC計測は今後実施 |
| ライセンス必須 Unity CI | 手動・明示有効化のみ（信頼できる `main` 対象、未実行：[CI_SETUP.md](Docs/CI_SETUP.md)） |

| パス | 役割 |
|---|---|
| `Assets/SORA/Scripts/` | 実行時プロトタイプ（`Sora.Demo`） |
| `Assets/SORA/Scripts/Editor/` | URP設定・シーン生成・検証・ビルド（`Sora.Demo.Editor`） |
| `Assets/SORA/Tests/Editor/` | EditMode テスト 9 スイート（`Sora.Demo.EditModeTests`） |
| `Assets/SORA/Alley/`・`Assets/SORA/Resources/` | ポータブル Alley GLB・35 prefab・62 テクスチャ・UI・天候アセット |
| `Three.js/` | 独立 Three.js `r187` 東京路地シーン |
| `Tools/`・`.github/` | 検証・セットアップ・ビルドスクリプト・静的CI・PRテンプレート |
| `Docs/` | GDD・構成・ロードマップ・ビジュアル検証報告・アセット台帳 |

手動QAチェックリスト: [Docs/TEST_CHECKLIST.md](Docs/TEST_CHECKLIST.md)。

</details>

---

## ロードマップ

1. **手動QA・カメラ操作感** — 実機キーボード／マウスでの通し確認、店内当たり判定、複数PCでのフレーム時間計測。
2. **店舗処理・セーブの信頼性** — 永続POS伝票ID、冪等性台帳、アトミック保存、スキーマ移行。
3. **生きた店舗づくり** — 非操作キャラの実業務AI、客の行列、分岐クエスト、シフト全体のゲームループ。
4. **本番ビジュアル・物語** — ライセンス確認済みオリジナルアニメ調キャラクター、固有モーション、街並み仕上げ、物語完結。

詳細は [Docs/ROADMAP_GITHUB.md](Docs/ROADMAP_GITHUB.md)。

---

## 貢献・クレジット・利用条件

変更前に [CONTRIBUTING.md](CONTRIBUTING.md) と [AGENTS.md](AGENTS.md) を確認してください。認証情報、Unityライセンス、キャッシュ、再配布権のない第三者アセットをコミットしないでください。

プロジェクトの方向性とベースラインはオーナーが提供し、AI は実装・文書・ワークフロー整備を支援します。人のレビューと Unity 実検証は必須です。出典と第三者ライセンス通知は [Docs/ASSET_REGISTER.csv](Docs/ASSET_REGISTER.csv) で管理しています。NTR Master や AFX 由来都市データなどのローカル非公開アセットは公開 Git に含めません。

**プロジェクト全体の再配布ライセンスは未選択です。** 公開リポジトリであることはオープンソースライセンスの付与を意味しません。依存ライブラリや第三者アセットにはそれぞれのライセンスが適用されます。
