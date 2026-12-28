using System;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Sora.AfterTheRain.Demo
{
    internal sealed class SoraGameUI
    {
        private static readonly string[] Forecast = { "Trời quang", "Mưa phùn", "Mưa", "Mưa lớn" };
        private readonly SoraDemoCore game;
        private readonly SoraWeather weather;
        private readonly PanelSettings settings;
        private readonly Camera view;
        private int? sceneMask;
        private readonly Texture2D fade = new Texture2D(1, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        private readonly VisualElement root, page;
        private readonly Label toast;
        private readonly FontAsset sans, serif, japanese;
        private readonly RenderTexture[] portraits = new RenderTexture[SoraCharacterModels.All.Count];
        private readonly Button[] options = new Button[6];
        private GamePanel? current;
        private Label time, forecast, name, money, orders, inventory, action, readings, perspective;
        private Button load;
        private VisualElement hints, hud, prompt, cancel;
        private float hintTime;
        private int minute;
        private SoraWeatherState afterRain;
        private static readonly string Payment = "Thanh toán  ·  " + Yen(SoraDemoCore.SalePrice);
        private (int cash, int sales, int shelf, int stock, bool received)? stock;
        private (int rain, int wet, int puddles)? levels;

        internal SoraGameUI(SoraDemoCore game, SoraWeather weather)
        {
            this.game = game;
            this.weather = weather;
            view = Camera.main;
            for (int i = 0; i < fade.height; i++)
                fade.SetPixel(0, i, new Color(.015f, .04f, .1f, .9f * Mathf.SmoothStep(0, 1, i / 26f)));
            fade.Apply(false, true);
            settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("SoraUI");
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1366, 768);
            settings.screenMatchMode = PanelScreenMatchMode.Expand;
            var go = new GameObject("SORA UI");
            go.transform.SetParent(game.transform, false);
            go.SetActive(false);
            var document = go.AddComponent<UIDocument>();
            document.panelSettings = settings;
            go.SetActive(true);
            root = document.rootVisualElement;
            root.AddToClassList("sora");
            sans = FontAsset.CreateFontAsset("Segoe UI", "Regular", 64);
            serif = FontAsset.CreateFontAsset("Times New Roman", "Regular", 128);
            japanese = FontAsset.CreateFontAsset("Yu Mincho", "Regular", 64);
            SetFont(root, sans);
            page = Box(root, "page");
            toast = Text(root, "", "toast");
        }

        internal void Dispose()
        {
            foreach (var image in portraits) if (image != null) Object.Destroy(image);
            Object.Destroy(fade);
            Object.Destroy(settings);
            Object.Destroy(sans);
            Object.Destroy(serif);
            Object.Destroy(japanese);
        }

        internal void SetVisible(bool visible)
        {
            Show(root, visible);
            bool covered = game.InMenu && game.Panel != GamePanel.Weather;
            page.EnableInClassList("cover", covered);
            // Keep Camera.main available for scene tooling without drawing the city behind the cover.
            if (view == null) return;
            if (visible && covered && !sceneMask.HasValue)
            {
                sceneMask = view.cullingMask;
                view.cullingMask = 0;
            }
            else if ((!visible || !covered) && sceneMask.HasValue)
            {
                view.cullingMask = sceneMask.Value;
                sceneMask = null;
            }
        }

        private static void SetFont(VisualElement element, FontAsset font)
        {
            if (font != null) element.style.unityFontDefinition = FontDefinition.FromSDFFont(font);
        }

        private static VisualElement Box(VisualElement parent, string style)
        {
            var box = new VisualElement();
            box.AddToClassList(style);
            parent.Add(box);
            return box;
        }

        private static Label Text(VisualElement parent, string value, string style)
        {
            var label = new Label(value) { pickingMode = PickingMode.Ignore, enableRichText = false };
            label.ClearClassList();
            label.AddToClassList(style);
            parent.Add(label);
            return label;
        }

        private Button Control(VisualElement parent, KeyCode key, string style)
        {
            var owner = game.Panel;
            // Legacy keyboard shortcuts already dispatch Return, Tab and Space.
            var button = new Button(() => { if (game.Panel == owner) game.HandleKey(key); }) { focusable = false };
            button.ClearClassList();
            button.AddToClassList("control");
            button.AddToClassList(style);
            parent.Add(button);
            return button;
        }

        private Button Row(VisualElement parent, KeyCode key, string shortcut, string label, string style = "row")
        {
            var button = Control(parent, key, style);
            Text(button, shortcut, "key");
            Text(button, label, "caption");
            return button;
        }

        private static void Show(VisualElement element, bool visible)
        {
            var mode = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (element.style.display.value != mode) element.style.display = mode;
        }

        private static string Yen(int amount) => "¥" + amount.ToString("N0", CultureInfo.InvariantCulture);

        internal void Refresh()
        {
            if (current != game.Panel)
            {
                current = game.Panel;
                page.Clear();
                SetVisible(true);
                page.EnableInClassList("shade", game.Panel is GamePanel.Summary or GamePanel.Dialogue);
                switch (game.Panel)
                {
                    case GamePanel.Title: Title(); break;
                    case GamePanel.Play: Hud(); break;
                    case GamePanel.Models: Wardrobe(); break;
                    case GamePanel.Guide: Guide(); break;
                    case GamePanel.Weather: Weather(); break;
                    case GamePanel.Dialogue: Dialogue(); break;
                    case GamePanel.Summary: Report(); break;
                    case GamePanel.Missing:
                        Text(Sheet("Chưa thể vào ca", "SORA MART", false),
                            "Thiếu nhân vật hoặc bộ chuyển động. Hãy kiểm tra gói NTR Master cục bộ cho cả hai anh em.", "note");
                        break;
                }
            }
            if (current == GamePanel.Play) UpdateHud();
            if (current == GamePanel.Models)
                for (int i = 0; i < portraits.Length; i++)
                {
                    var model = SoraCharacterModels.All[i];
                    options[i].EnableInClassList("selected", game.Characters[model.TwinIndex].ModelId == model.Id);
                }
            if (current == GamePanel.Weather) UpdateWeather();
            string message = game.VisibleNotice;
            if (message != null && message != toast.text)
            {
                toast.text = message;
                if (current == GamePanel.Title && !load.enabledSelf && File.Exists(game.SavePath))
                {
                    load.Q<Label>(className: "caption").text = "Tải bản lưu";
                    load.SetEnabled(true);
                }
            }
            Show(toast, message != null && !(current == GamePanel.Play && game.HideHud));
        }

        private void Title()
        {
            var title = Box(page, "title");
            Box(title, "sunset").generateVisualContent += Sunset;
            var wordmark = Box(title, "wordmark");
            foreach (char c in "SORA") SetFont(Text(wordmark, c.ToString(), "logo"), serif);
            var subtitle = Box(title, "subtitle");
            Box(subtitle, "rule");
            Text(subtitle, "A F T E R   T H E   R A I N", "tracking");
            Box(subtitle, "rule");
            var menu = Box(title, "menu");
            MenuItem(menu, KeyCode.Return, "Enter", game.Started ? "Tiếp tục" : "Vào ca", "primary");
            bool saved = File.Exists(game.SavePath);
            load = MenuItem(menu, KeyCode.F9, "F9", saved ? "Tải bản lưu" : "Chưa có bản lưu");
            load.SetEnabled(saved);
            MenuItem(menu, KeyCode.M, "M", "Ngoại hình");
            MenuItem(menu, KeyCode.F1, "F1", "Phím điều khiển");
            if (japanese != null && japanese.HasCharacter('雨', false, true))
            {
                var seal = Box(page, "seal");
                Box(seal, "thread");
                foreach (char c in "雨上がり") SetFont(Text(seal, c.ToString(), "kana"), japanese);
                Box(seal, "dot");
            }
            var place = Box(page, "place");
            Text(place, "TOKYO", "smallcaps");
            Box(place, "rule");
            Text(place, "SORA MART", "smallcaps");
        }

        private Button MenuItem(VisualElement parent, KeyCode code, string key, string caption, string style = "item")
        {
            var button = Control(parent, code, style);
            Box(button, "symbol").generateVisualContent += ctx => Icon(ctx, code);
            Text(button, caption, "caption");
            Text(button, key, "key");
            return button;
        }

        private void Hud()
        {
            hud = Box(page, "hud");
            Box(hud, "top").style.backgroundImage = fade;
            Box(hud, "bottom").style.backgroundImage = fade;
            var clock = Control(hud, KeyCode.F8, "clock");
            Box(clock, "sunset").generateVisualContent += Sunset;
            time = Text(clock, "", "time");
            Box(clock, "divider");
            forecast = Text(clock, "", "normal");
            var store = Box(hud, "store");
            var ledger = Box(store, "line");
            money = Text(ledger, "", "money");
            Box(ledger, "divider");
            orders = Text(ledger, "", "normal");
            inventory = Text(store, "", "detail");
            var actor = Control(hud, KeyCode.Tab, "actor");
            Text(actor, "Tab", "key");
            name = Text(actor, "", "caption");
            hints = Box(hud, "hints");
            Text(hints, "Giữ Alt để hiện con trỏ", "detail");
            var camera = Control(hints, KeyCode.V, "hint");
            Text(camera, "V", "key");
            perspective = Text(camera, "", "caption");
            Row(hints, KeyCode.M, "M", "Ngoại hình", "hint");
            Row(hints, KeyCode.F1, "F1", "Điều khiển", "hint");
            Row(hints, KeyCode.H, "H", "Ẩn giao diện", "hint");
            Row(hints, KeyCode.Escape, "Esc", "Menu", "hint");
            prompt = Box(hud, "prompt");
            var interaction = Control(prompt, KeyCode.E, "interact");
            Text(interaction, "E", "key");
            action = Text(interaction, "", "caption");
            cancel = Row(prompt, KeyCode.Escape, "Esc", "Hủy", "hint");
            hintTime = 0;
            minute = -1;
            stock = null;
        }

        private void UpdateHud()
        {
            Show(hud, !game.HideHud);
            if (game.HideHud) return;
            if (minute != game.Minutes)
            {
                minute = game.Minutes;
                time.text = $"{minute / 60:00}:{minute % 60:00}";
            }
            var s = game.State;
            var next = (s.storeCash, s.sales, s.shelfStock, s.backStock, s.deliveryReceived);
            if (stock != next)
            {
                stock = next;
                money.text = Yen(s.storeCash);
                orders.text = $"{s.sales} đơn";
                inventory.text = $"Kệ {s.shelfStock}   ·   Kho {s.backStock}   ·   " + (s.deliveryReceived ? "Đã nhận hàng" : "Chưa nhận hàng");
            }
            name.text = game.ActiveCharacter.DisplayName;
            perspective.text = game.FirstPerson ? "Sang góc thứ ba" : "Sang góc thứ nhất";
            forecast.text = IsAfterRain ? "Sau mưa" : Forecast[(int)weather.State.kind];
            var target = game.CurrentTarget;
            Show(prompt, target != null);
            if (target != null)
            {
                Show(cancel, game.HasPendingSale);
                action.text = game.HasPendingSale ? Payment : target.PromptFor(game.ActiveCharacter);
            }
            if (Input.GetAxisRaw("Vertical") != 0 || Input.GetAxisRaw("Horizontal") != 0 ||
                Input.GetAxisRaw("Mouse X") != 0 || Input.GetAxisRaw("Mouse Y") != 0)
                hintTime = Time.unscaledTime + 2f;
            hints.EnableInClassList("quiet", game.VisibleNotice != null ||
                (!SoraThirdPersonCamera.PointerHeld && (Time.unscaledTime < hintTime || game.HasPendingSale)));
        }

        private VisualElement Sheet(string title, string category, bool close = true)
        {
            var sheet = Box(page, "sheet");
            var bar = Box(sheet, "line");
            Text(bar, category, "eyebrow");
            if (close) Row(bar, KeyCode.Escape, "Esc", "Trở lại", "hint");
            SetFont(Text(sheet, title, "heading"), serif);
            return sheet;
        }

        private void Wardrobe()
        {
            var sheet = Sheet("Ngoại hình", "SORA MART");
            sheet.AddToClassList("wide");
            var twins = Box(sheet, "line");
            for (int twin = 0; twin < 2; twin++)
            {
                var group = Box(twins, "twin");
                var identity = Box(group, "line");
                Text(identity, game.Characters[twin].DisplayName, "caption");
                if (japanese != null) SetFont(Text(identity, twin == 0 ? "丁俊陽" : "明子", "han"), japanese);
                var cards = Box(group, "line");
                for (int i = 0; i < portraits.Length; i++)
                {
                    var model = SoraCharacterModels.All[i];
                    if (model.TwinIndex != twin) continue;
                    var card = options[i] = Control(cards, KeyCode.Alpha1 + i, "card");
                    var photo = Box(card, "photo");
                    var prefab = model.Prefab;
                    if (prefab != null && portraits[i] == null) portraits[i] = Portrait(prefab, twin);
                    if (portraits[i] != null) photo.style.backgroundImage = Background.FromRenderTexture(portraits[i]);
                    Text(photo, (i + 1).ToString(), "key");
                    Text(photo, "Đã chọn", "chosen");
                    Text(card, model.Label.Split('|')[0].Trim(), "caption");
                    Text(card, prefab != null ? $"{Mathf.RoundToInt(model.Height * 100)} cm" : "Chưa cài", "detail");
                    card.SetEnabled(prefab != null);
                }
            }
            var footer = Box(sheet, "line");
            Text(footer, "Nhấn F5 để lưu ngoại hình cùng tiến độ.", "detail");
            Row(footer, KeyCode.Return, "Enter", game.Started ? "Tiếp tục" : "Vào ca", "primary");
        }

        // Render each installed portrait once. No local character textures are exported.
        private static RenderTexture Portrait(GameObject prefab, int twin)
        {
            var rig = Object.Instantiate(prefab, Vector3.up * 500, Quaternion.identity);
            var camera = new GameObject("Portrait").AddComponent<Camera>();
            try
            {
                var animator = rig.GetComponentInChildren<Animator>();
                if (animator == null || !animator.isHuman) return null;
                animator.Update(0);
                var head = animator.GetBoneTransform(HumanBodyBones.Head);
                if (head == null) return null;
                camera.enabled = false;
                // SoraReflectionRenderer omits the street-scale ambient occlusion pass.
                var preview = camera.GetUniversalAdditionalCameraData();
                if (UniversalRenderPipeline.asset != null && UniversalRenderPipeline.asset.rendererDataList.Length > 1)
                    preview.SetRenderer(1);
                preview.renderShadows = false;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = twin == 0 ? new Color(.43f, .56f, .68f) : new Color(.8f, .56f, .48f);
                camera.fieldOfView = 24f;
                camera.nearClipPlane = .65f;
                camera.farClipPlane = 2.5f;
                var focus = head.position - Vector3.up * .045f;
                camera.transform.position = focus + new Vector3(twin == 0 ? .35f : -.35f, .045f, 1.5f);
                camera.transform.LookAt(focus);
                var softbox = camera.gameObject.AddComponent<Light>();
                softbox.type = LightType.Point;
                softbox.range = 3;
                softbox.intensity = 1.15f;
                softbox.color = new Color(1f, .86f, .74f);
                camera.targetTexture = new RenderTexture(420, 490, 24);
                camera.Render();
                return camera.targetTexture;
            }
            finally
            {
                camera.targetTexture = null;
                camera.gameObject.SetActive(false);
                rig.SetActive(false);
                Object.Destroy(rig);
                Object.Destroy(camera.gameObject);
            }
        }

        private void Guide()
        {
            var sheet = Sheet("Phím điều khiển", "SORA MART");
            sheet.AddToClassList("wide");
            var columns = Box(sheet, "line");
            var move = Box(columns, "twin");
            var work = Box(columns, "twin");
            void Entry(VisualElement column, string key, string label)
            {
                var line = Box(column, "entry");
                Text(line, key, "key");
                Text(line, label, "normal");
            }
            Entry(move, "W A S D", "Di chuyển");
            Entry(move, "Ctrl / Shift", "Bật tắt đi bộ / Giữ để chạy nhanh");
            Entry(move, "Space", "Nhảy");
            Entry(move, "Q / R", "Xoay trái hoặc phải");
            Entry(move, "Di chuột", "Nhìn quanh tự do");
            Entry(move, "Giữ Alt", "Hiện con trỏ để bấm giao diện");
            Entry(move, "Con lăn", "Thu phóng góc nhìn thứ ba");
            Entry(move, "C / Chuột giữa", "Nhìn theo hướng nhân vật");
            Entry(move, "V", "Đổi góc nhìn thứ nhất và thứ ba");
            Entry(work, "E", "Tương tác, quét rồi thanh toán");
            Entry(work, "Tab", "Đổi người, hủy hóa đơn nháp");
            Entry(work, "1 / 2 / 3", "Chọn lời thoại");
            Entry(work, "M", "Chọn ngoại hình bằng phím 1–4");
            Entry(work, "F5 / F9", "Lưu nhanh hoặc tải tiến độ");
            Entry(work, "F8", "Chọn thời tiết");
            Entry(work, "H", "Ẩn hoặc hiện giao diện");
            Entry(work, "F1", "Xem phím điều khiển");
            Entry(work, "Esc", "Mở menu, quay lại hoặc hủy");
        }

        private void Weather()
        {
            var sheet = Sheet("Thời tiết", "TOKYO");
            sheet.AddToClassList("weather");
            for (int i = 0; i < 6; i++)
            {
                string label = i < 4 ? Forecast[i] : i == 4 ? "Sau mưa  ·  Hoàng hôn" : "Tự động đổi thời tiết";
                options[i] = Row(sheet, KeyCode.Alpha1 + i, (i + 1).ToString(), label);
                Text(options[i], i == 5 ? "Bật" : "Đã chọn", "chosen");
            }
            levels = null;
            readings = Text(sheet, "", "note");
        }

        internal void PickWeather(int option)
        {
            var state = weather.State;
            if (option == 6) state.automaticCycle = !state.automaticCycle;
            else if (option is >= 1 and <= 5)
            {
                state.automaticCycle = false;
                afterRain = option == 5 ? state : null;
                if (option == 5) weather.AfterRain();
                else state.SetWeather((SoraWeatherKind)(option - 1));
            }
        }

        private bool IsAfterRain => weather.State == afterRain && weather.State.kind == SoraWeatherKind.Clear &&
                                    !weather.State.automaticCycle && weather.State.wetness > .01f;

        private void UpdateWeather()
        {
            var s = weather.State;
            int choice = IsAfterRain ? 4 : (int)s.kind;
            for (int i = 0; i < options.Length; i++)
                options[i].EnableInClassList("selected", i == choice || (i == 5 && s.automaticCycle));
            var next = (rain: Mathf.RoundToInt(s.rain * 100), wet: Mathf.RoundToInt(s.wetness * 100), pools: Mathf.RoundToInt(s.puddles * 100));
            if (levels == next) return;
            levels = next;
            readings.text = $"Mưa {next.rain}%  ·  Độ ướt {next.wet}%  ·  Vũng nước {next.pools}%";
        }

        private void Dialogue()
        {
            int who = game.DialogueCustomer, ix = game.State.activeIndex * 3 + who;
            var sheet = Sheet(game.CustomerNames[who], game.ActiveCharacter.DisplayName);
            Text(sheet, game.CustomerDetails[who], "normal");
            Text(sheet, $"Thân quen {game.State.familiarity[ix]}    ·    Tin cậy {game.State.trust[ix]}", "stats");
            Row(sheet, KeyCode.Alpha1, "1", "Chào hỏi lịch sự");
            Row(sheet, KeyCode.Alpha2, "2", "Gây ấn tượng  ·  Có thể mất tin cậy");
            Row(sheet, KeyCode.Alpha3, "3", "Chào tạm biệt");
        }

        private void Report()
        {
            var s = game.State;
            var sheet = Sheet("Tổng kết ca", "SORA MART");
            void Total(string label, string value)
            {
                var line = Box(sheet, "entry");
                Text(line, label, "caption");
                Text(line, value, "value");
            }
            Total("Doanh thu", Yen(s.storeCash));
            Total("Hóa đơn", s.sales.ToString());
            Total("Hàng đã nhận", $"{s.deliveries} lô");
            Total("Lượt xếp kệ", s.restockCount.ToString());
            Total("Hàng còn lại", $"{s.shelfStock + s.backStock} món");
            Row(sheet, KeyCode.F5, "F5", "Lưu tiến độ", "primary");
        }

        private static void Sunset(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            float k = ctx.visualElement.contentRect.width / 40;
            p.fillColor = new Color32(255, 155, 111, 255);
            p.BeginPath();
            p.Arc(new Vector2(20, 15) * k, 11.4f * k, Angle.Degrees(0), Angle.Degrees(360));
            p.Fill();
            p.strokeColor = new Color32(255, 248, 230, 255);
            p.lineWidth = 1.9f * k;
            p.lineCap = LineCap.Round;
            for (int i = 0; i < 3; i++)
            {
                float x = 2 + i * i * 1.8f, y = 23 + i * 5;
                p.BeginPath();
                p.MoveTo(new Vector2(x, y) * k);
                p.BezierCurveTo(new Vector2(18 - x / 2, y - 8 + i) * k,
                    new Vector2(22 + x / 2, y + 8 - i) * k, new Vector2(40 - x, y - 1) * k);
                p.Stroke();
            }
        }

        private static void Icon(MeshGenerationContext ctx, KeyCode code)
        {
            var p = ctx.painter2D;
            p.lineWidth = 1.6f;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.strokeColor = p.fillColor = ctx.visualElement.resolvedStyle.color;
            void Path(params float[] coords)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(coords[0], coords[1]));
                for (int i = 2; i < coords.Length; i += 2) p.LineTo(new Vector2(coords[i], coords[i + 1]));
                p.Stroke();
            }
            if (code == KeyCode.Return)
            {
                Path(6, 4, 19, 12, 6, 20, 6, 4);
                p.Fill();
            }
            else if (code == KeyCode.F9)
            {
                Path(3, 14, 3, 5, 10, 5, 12, 8, 20, 8, 20, 11);
                Path(3, 19, 6, 11, 22, 11, 19, 19, 3, 19, 3, 14);
            }
            else if (code == KeyCode.M)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(9, 7));
                p.BezierCurveTo(new Vector2(9, 1), new Vector2(19, 4), new Vector2(12, 10));
                p.Stroke();
                Path(12, 10, 2, 17, 2, 19, 22, 19, 22, 17, 12, 10);
            }
            else
            {
                Path(2, 5, 22, 5, 22, 19, 2, 19, 2, 5);
                for (int x = 6; x <= 18; x += 4) { Path(x, 9, x + .2f, 9); Path(x, 12, x + .2f, 12); }
                Path(8, 15, 16, 15);
            }
        }
    }
}
