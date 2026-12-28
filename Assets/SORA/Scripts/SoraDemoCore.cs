using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Sora.AfterTheRain.Demo
{
    internal enum GamePanel { Play, Title, Models, Guide, Weather, Dialogue, Summary, Missing }

    public enum InteractKind { Register, Shelf, Delivery, StockCount, Customer, ShiftClock, ExitDoor, UmbrellaStand, Seat }

    public sealed class SoraInteractable : MonoBehaviour
    {
        public InteractKind kind;
        public string title;
        public int customerIndex;
        public string PromptFor(SoraDemoCharacter character) => kind == InteractKind.UmbrellaStand
            ? (character != null && character.HasUmbrella ? "Cất ô vào giá" : "Lấy ô từ giá")
            : kind == InteractKind.Seat
                ? (character != null && character.IsSitting ? "Đứng dậy" : "Ngồi nghỉ")
                : title;
    }

    [Serializable]
    public sealed class SoraSaveData
    {
        public int schema = 1;
        public SoraWeatherState weather;
        public bool hasWeatherSnapshot;
        public int activeIndex;
        public string toshiharuModel;
        public string akikoModel;
        public bool toshiharuHasUmbrella;
        public bool akikoHasUmbrella;
        public float[] characterPositions = new float[6];
        public int storeCash = 0;
        public int sales = 0;
        public int shelfStock = 8;
        public int backStock = 0;
        public bool deliveryReceived;
        public int[] familiarity = new int[6];
        public int[] trust = new int[6];
        public int restockCount;
        public int deliveries;
    }

    public sealed class SoraDemoCore : MonoBehaviour
    {
        public static SoraDemoCore Instance { get; private set; }
        public readonly List<SoraInteractable> Interactables = new List<SoraInteractable>();
        public readonly List<SoraDemoCharacter> Characters = new List<SoraDemoCharacter>();
        public readonly string[] CustomerNames = { "Rei", "Miyu", "Kazuki" };
        public readonly string[] CustomerDetails = { "Khách quen thích cà phê", "Sinh viên cùng trường", "Khách hay ghé buổi tối" };
        public SoraSaveData State = new SoraSaveData();
        public SoraInteractable CurrentTarget;
        internal GamePanel Panel { get; private set; }
        internal bool InMenu => Panel is GamePanel.Title or GamePanel.Models or GamePanel.Weather or GamePanel.Guide or GamePanel.Missing;
        internal bool HideHud { get; private set; }
        internal bool FirstPerson => followCam != null && followCam.FirstPerson;
        internal bool Started { get; private set; }
        public bool IsChoosingModels => Panel == GamePanel.Models;
        public bool IsDialogue => Panel == GamePanel.Dialogue;
        public bool ShiftSummary => Panel == GamePanel.Summary;
        public int DialogueCustomer { get; private set; }
        public bool HasPendingSale { get; private set; }
        public string Notice { get; private set; }
        internal string VisibleNotice => Time.time < noticeUntil ? Notice : null;
        internal int Minutes => (20 * 60 + Mathf.FloorToInt(shiftSeconds / 12f)) % (24 * 60);
        internal const int SalePrice = 380;
        private float noticeUntil, shiftSeconds;
        private SoraThirdPersonCamera followCam;
        private SoraGameUI ui;
        private GamePanel back;
        private static readonly KeyCode[] Actions = {
            KeyCode.Escape, KeyCode.F9, KeyCode.F5, KeyCode.F1, KeyCode.F8, KeyCode.M, KeyCode.H,
            KeyCode.Return, KeyCode.KeypadEnter, KeyCode.Tab, KeyCode.V, KeyCode.E, KeyCode.Alpha1, KeyCode.Alpha2,
            KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5, KeyCode.Alpha6
        };

        public SoraDemoCharacter ActiveCharacter { get { return Characters.Count == 2 ? Characters[State.activeIndex] : null; } }
        public string SavePath => Path.Combine(Application.isEditor && Application.isBatchMode
            ? Application.temporaryCachePath : Application.persistentDataPath, "sora_demo_v01.json");

        private void Awake()
        {
            Instance = this;
            Application.targetFrameRate = 60;
        }

        private void Start()
        {
            SoraDemoWorld.Build(this);
            Panel = GamePanel.Missing;
            ui = new SoraGameUI(this, FindFirstObjectByType<SoraWeather>());
            if (Characters.Count != 2)
            {
                Debug.LogError("SORA: failed to create both twins.");
                return;
            }
            State.activeIndex = 0;
            State.toshiharuModel = EquipModel(0, null);
            State.akikoModel = EquipModel(1, null);
            if (State.toshiharuModel == null || State.akikoModel == null)
            {
                Debug.LogWarning("SORA: missing NTR Master character or gameplay controller.");
                return;
            }
            Debug.Log($"SORA characters: {State.toshiharuModel}, {State.akikoModel}. NTR animation: {Characters[0].UsesNtrAnimation}, {Characters[1].UsesNtrAnimation}.");
            ConfigureActive();
            followCam = FindFirstObjectByType<SoraThirdPersonCamera>();
            if (followCam != null) followCam.SetTarget(ActiveCharacter.transform);
            Panel = GamePanel.Title;
        }

        private void OnDestroy() => ui?.Dispose();
        private void OnDisable() => ui?.SetVisible(false);
        private void OnEnable() => ui?.SetVisible(true);
        private void LateUpdate() => ui?.Refresh();

        private void Update()
        {
            if (Panel == GamePanel.Missing || ActiveCharacter == null) return;
            if (!InMenu) shiftSeconds += Time.deltaTime;
            if (Panel == GamePanel.Play)
            {
                CurrentTarget = FindNearest(ActiveCharacter.transform.position, 2.45f);
                if (HasPendingSale && (CurrentTarget == null || CurrentTarget.kind != InteractKind.Register))
                {
                    HasPendingSale = false;
                    ShowNotice("Đã rời quầy. Hóa đơn nháp đã hủy.");
                }
            }
            // Alt+Tab must not switch twins or cancel a draft on the way out.
            if (Input.anyKeyDown && !SoraThirdPersonCamera.PointerHeld)
                foreach (var key in Actions)
                    if (Input.GetKeyDown(key)) { HandleKey(key); break; }
        }

        private void Open(GamePanel panel)
        {
            back = Panel == GamePanel.Title ? GamePanel.Title : GamePanel.Play;
            Panel = panel;
            if (panel == GamePanel.Play) Started = true;
            HasPendingSale = false;
            CurrentTarget = null;
            noticeUntil = 0;
        }

        // Buttons and shortcuts share one path, including the POS draft boundary.
        internal void HandleKey(KeyCode key)
        {
            if (Panel == GamePanel.Missing) return;
            if (key == KeyCode.F9) { Load(); return; }
            if (key == KeyCode.F5)
            {
                if (Started || IsChoosingModels) Save();
                return;
            }
            if (key == KeyCode.Escape)
            {
                if (HasPendingSale)
                {
                    HasPendingSale = false;
                    ShowNotice("Đã hủy hóa đơn nháp.");
                }
                else if (Panel == GamePanel.Play) Open(GamePanel.Title);
                else Open(Panel == GamePanel.Title ? GamePanel.Play : back);
                return;
            }
            if (key == KeyCode.M) { SetModelSelectionOpen(!IsChoosingModels); return; }
            if (key == KeyCode.F1 || key == KeyCode.F8)
            {
                var next = key == KeyCode.F1 ? GamePanel.Guide : GamePanel.Weather;
                if (Panel == next) Open(back);
                else if (Panel is GamePanel.Play or GamePanel.Title) Open(next);
                return;
            }
            if ((key is KeyCode.Return or KeyCode.KeypadEnter) && (Panel is GamePanel.Title or GamePanel.Models))
            {
                Open(GamePanel.Play);
                return;
            }
            int option = key - KeyCode.Alpha0;
            if (Panel == GamePanel.Play)
            {
                if (key == KeyCode.H) HideHud = !HideHud;
                if (key == KeyCode.V && followCam != null) followCam.SetFirstPerson(!FirstPerson, smooth: true);
                if (key == KeyCode.Tab) SwitchCharacter();
                if (key == KeyCode.E && CurrentTarget != null)
                {
                    HideHud = false;
                    Interact(CurrentTarget);
                }
            }
            else if (IsDialogue && option is >= 1 and <= 3) ChooseDialogue(option);
            else if (Panel == GamePanel.Weather) ui.PickWeather(option);
            else if ((Panel is GamePanel.Title or GamePanel.Models) && option >= 1 && option <= SoraCharacterModels.All.Count)
            {
                if (Panel == GamePanel.Title) Open(GamePanel.Models);
                var model = SoraCharacterModels.All[option - 1];
                if (!SelectCharacterModel(model.TwinIndex, model.Id)) ShowNotice("Ngoại hình này chưa sẵn sàng.");
            }
        }

        private SoraInteractable FindNearest(Vector3 from, float distance)
        {
            SoraInteractable nearest = null;
            float min = distance * distance;
            foreach (SoraInteractable target in Interactables)
            {
                if (target == null || !target.gameObject.activeInHierarchy) continue;
                Vector3 offset = target.transform.position - from;
                offset.y = 0f; // Interaction range is horizontal, even for floating NPC markers.
                float d = offset.sqrMagnitude;
                if (d < min) { min = d; nearest = target; }
            }
            return nearest;
        }

        private void SwitchCharacter()
        {
            bool cancelled = HasPendingSale;
            HasPendingSale = false;
            State.activeIndex = 1 - State.activeIndex;
            ConfigureActive();
            if (followCam != null) followCam.SetTarget(ActiveCharacter.transform);
            ShowNotice(ActiveCharacter.DisplayName + (cancelled ? "  ·  Đã hủy hóa đơn nháp" : ""), 2f);
        }

        private void ConfigureActive()
        {
            for (int i = 0; i < Characters.Count; i++) Characters[i].SetPlayerControlled(i == State.activeIndex);
        }

        public bool SelectCharacterModel(int twinIndex, string id)
        {
            if (Characters.Count != 2 || !SoraCharacterModels.IsAllowed(twinIndex, id) || !Characters[twinIndex].TrySetModel(id)) return false;
            if (twinIndex == 0) State.toshiharuModel = id; else State.akikoModel = id;
            HasPendingSale = false;
            ShowNotice(Characters[twinIndex].DisplayName + "  ·  " + SoraCharacterModels.Find(id).Label);
            return true;
        }

        private string EquipModel(int twin, string preferred)
        {
            var character = Characters[twin];
            if (preferred != null && character.TrySetModel(preferred)) return preferred;
            foreach (var model in SoraCharacterModels.All)
                if (model.TwinIndex == twin && model.Id != preferred && character.TrySetModel(model.Id)) return model.Id;
            return character.ModelId;
        }

        public void SetModelSelectionOpen(bool open) => Open(open ? GamePanel.Models : GamePanel.Play);

        private void Interact(SoraInteractable t)
        {
            if (t.kind != InteractKind.Seat && ActiveCharacter.IsSitting) ActiveCharacter.StandUp();
            Vector3 targetPos = t.transform.position;
            switch (t.kind)
            {
                case InteractKind.Register:
                    if (!HasPendingSale)
                    {
                        if (State.shelfStock <= 0)
                        {
                            ActiveCharacter.PerformGesture(CharacterGesture.Shake, targetPos);
                            ShowNotice("Kệ trống. Hãy xếp thêm hàng trước khi bán.");
                            break;
                        }
                        HasPendingSale = true;
                        ActiveCharacter.PerformActivity(CharacterActivity.PosScan, targetPos);
                        noticeUntil = 0;
                    }
                    else
                    {
                        // Single synchronous commit. E press cannot charge twice for the same draft.
                        HasPendingSale = false;
                        State.shelfStock--;
                        State.storeCash += SalePrice;
                        State.sales++;
                        ActiveCharacter.PerformActivity(CharacterActivity.HandOver, targetPos);
                        ShowNotice($"Đã thanh toán  +¥{SalePrice}   ·   Hóa đơn {State.sales}");
                    }
                    break;
                case InteractKind.Shelf:
                    if (State.backStock <= 0)
                    {
                        ActiveCharacter.PerformGesture(CharacterGesture.Shake, targetPos);
                        ShowNotice("Kho trống. Hãy nhận hàng ở thùng phía sau.");
                        break;
                    }
                    int moved = Mathf.Min(3, State.backStock);
                    State.backStock -= moved;
                    State.shelfStock += moved;
                    State.restockCount++;
                    ActiveCharacter.PerformActivity(CharacterActivity.HandOver, targetPos);
                    ShowNotice($"Đã xếp {moved} món lên kệ   ·   Kho còn {State.backStock} món");
                    break;
                case InteractKind.Delivery:
                    if (State.deliveryReceived)
                    {
                        ActiveCharacter.PerformGesture(CharacterGesture.Shake, targetPos);
                        ShowNotice("Lô hàng này đã nhận rồi.");
                        break;
                    }
                    State.deliveryReceived = true;
                    State.deliveries++;
                    State.backStock += 6;
                    ActiveCharacter.PerformActivity(CharacterActivity.PickUp, targetPos);
                    ShowNotice("Đã nhận 6 món. Hãy mang hàng lên kệ.");
                    break;
                case InteractKind.StockCount:
                    ActiveCharacter.PerformGesture(CharacterGesture.Nod, targetPos);
                    ShowNotice($"Trên kệ {State.shelfStock}   ·   Trong kho {State.backStock}   ·   Tổng {State.shelfStock + State.backStock} món");
                    break;
                case InteractKind.Customer:
                    DialogueCustomer = Mathf.Clamp(t.customerIndex, 0, 2);
                    Open(GamePanel.Dialogue);
                    ActiveCharacter.PerformGesture(CharacterGesture.Wave, targetPos);
                    break;
                case InteractKind.ShiftClock:
                    Open(GamePanel.Summary);
                    ActiveCharacter.PerformActivity(CharacterActivity.OpenDoor, targetPos);
                    break;
                case InteractKind.ExitDoor:
                    ActiveCharacter.PerformActivity(CharacterActivity.OpenDoor, targetPos);
                    ShowNotice("Hãy hoàn thành ca làm trước khi về nhà.");
                    break;
                case InteractKind.UmbrellaStand:
                    ActiveCharacter.SetUmbrellaCarried(!ActiveCharacter.HasUmbrella);
                    ActiveCharacter.PerformActivity(CharacterActivity.PickUp, targetPos);
                    HasPendingSale = false;
                    ShowNotice(ActiveCharacter.HasUmbrella ? "Đã lấy ô. Quay lại giá khi cần cất ô." : "Đã cất ô vào giá.");
                    break;
                case InteractKind.Seat:
                    if (ActiveCharacter.IsSitting)
                    {
                        ActiveCharacter.StandUp();
                        ShowNotice("Đã đứng dậy.");
                    }
                    else
                    {
                        HasPendingSale = false;
                        ActiveCharacter.SitAt(targetPos, t.transform.forward);
                        ShowNotice("Nhấn E hoặc di chuyển để đứng dậy.");
                    }
                    break;
            }
        }

        private void ChooseDialogue(int option)
        {
            if (!IsDialogue) return;
            Open(GamePanel.Play);
            if (option == 3) { ActiveCharacter.PerformGesture(CharacterGesture.Wave); return; }
            int ix = State.activeIndex * 3 + DialogueCustomer;
            if (option == 1)
            {
                State.familiarity[ix]++;
                State.trust[ix]++;
                ActiveCharacter.PerformGesture(CharacterGesture.Nod);
                ShowNotice(CustomerNames[DialogueCustomer] + " nhớ tên " + ActiveCharacter.DisplayName + ".   +1 thân quen   +1 tin cậy");
            }
            else
            {
                State.familiarity[ix] += 2;
                int previous = State.trust[ix];
                if (State.sales == 0) State.trust[ix] = Mathf.Max(0, State.trust[ix] - 1);
                else State.trust[ix]++;
                ActiveCharacter.PerformGesture(State.sales == 0 ? CharacterGesture.Shake : CharacterGesture.Wave);
                ShowNotice($"{CustomerNames[DialogueCustomer]}   ·   +2 thân quen   ·   {State.trust[ix] - previous:+0;-0;±0} tin cậy");
            }
        }

        public void Register(SoraInteractable target) { Interactables.Add(target); }
        public void RegisterCharacter(SoraDemoCharacter character) { Characters.Add(character); }
        public void ShowNotice(string msg, float seconds = 4f) { Notice = msg; noticeUntil = Time.time + seconds; }

        public void Save()
        {
            try
            {
                if (HasPendingSale) { HasPendingSale = false; }
                var weather = FindFirstObjectByType<SoraWeather>();
                if (weather != null) { State.weather = weather.State.Copy(); State.hasWeatherSnapshot = true; }
                for (int i = 0; i < 2; i++)
                {
                    Vector3 p = Characters[i].transform.position;
                    State.characterPositions[i * 3] = p.x;
                    State.characterPositions[i * 3 + 1] = p.y;
                    State.characterPositions[i * 3 + 2] = p.z;
                }
                State.toshiharuHasUmbrella = Characters[0].HasUmbrella;
                State.akikoHasUmbrella = Characters[1].HasUmbrella;
                File.WriteAllText(SavePath, JsonUtility.ToJson(State, true));
                ShowNotice("Đã lưu tiến độ và ngoại hình.", 6f);
            }
            catch (Exception ex) { Debug.LogException(ex); ShowNotice("Không thể lưu. Hãy kiểm tra dung lượng ổ đĩa."); }
        }

        public void Load()
        {
            try
            {
                if (!File.Exists(SavePath)) { ShowNotice("Chưa có bản lưu. Nhấn F5 để lưu tiến độ."); return; }
                var loaded = JsonUtility.FromJson<SoraSaveData>(File.ReadAllText(SavePath));
                if (!RestoreSave(loaded)) ShowNotice("Bản lưu không hợp lệ hoặc không tương thích.");
            }
            catch (Exception ex) { Debug.LogException(ex); ShowNotice("Không thể đọc bản lưu."); }
        }

        private bool RestoreSave(SoraSaveData loaded)
        {
            if (loaded == null || loaded.schema != 1 || Characters.Count != 2 ||
                loaded.characterPositions == null || loaded.characterPositions.Length != 6 ||
                loaded.familiarity == null || loaded.familiarity.Length != 6 || loaded.trust == null || loaded.trust.Length != 6 ||
                !SoraCharacterModels.ValidSavedModel(0, loaded.toshiharuModel) ||
                !SoraCharacterModels.ValidSavedModel(1, loaded.akikoModel)) return false;
            foreach (float coordinate in loaded.characterPositions) if (float.IsNaN(coordinate) || float.IsInfinity(coordinate)) return false;
            // JsonUtility creates inline objects for absent fields; presence needs an explicit flag.
            if (loaded.hasWeatherSnapshot && (loaded.weather == null || !loaded.weather.IsValid())) return false;
            State = loaded;
            if (loaded.hasWeatherSnapshot) FindFirstObjectByType<SoraWeather>()?.Restore(loaded.weather);
            State.activeIndex = Mathf.Clamp(State.activeIndex, 0, 1);
            string male = EquipModel(0, State.toshiharuModel);
            string female = EquipModel(1, State.akikoModel);
            bool changed = male != State.toshiharuModel || female != State.akikoModel;
            State.toshiharuModel = male;
            State.akikoModel = female;
            for (int i = 0; i < 2; i++)
            {
                CharacterController cc = Characters[i].GetComponent<CharacterController>();
                bool wasEnabled = cc != null && cc.enabled;
                if (cc != null) cc.enabled = false;
                Characters[i].transform.position = new Vector3(State.characterPositions[i * 3], State.characterPositions[i * 3 + 1], State.characterPositions[i * 3 + 2]);
                if (cc != null) cc.enabled = wasEnabled;
                Characters[i].ResetMotion();
                Characters[i].SetUmbrellaCarried(i == 0 ? State.toshiharuHasUmbrella : State.akikoHasUmbrella);
            }
            Open(GamePanel.Play);
            ConfigureActive();
            if (followCam != null) followCam.SetTarget(ActiveCharacter.transform);
            ShowNotice(changed ? "Đã tải tiến độ và cập nhật ngoại hình cũ." : "Đã tải tiến độ và ngoại hình.");
            return true;
        }
    }
}
