using System;
using System.Collections.Generic;
using Shashmaty.Net;
using UnityEngine;
using UnityEngine.UI;

namespace Shashmaty.View
{
    public enum LobbyNetworkState
    {
        Idle,
        Hosting,
        Connecting
    }

    /// <summary>Лобби: локальная партия, создание LAN-комнаты, ручное подключение и обнаружение.</summary>
    public sealed class LobbyScreen
    {
        public readonly RectTransform Root;
        private readonly Action<RoomSettings> _onLocal;
        private readonly Action<RoomSettings> _onCreateRoom;
        private readonly Action<string, int> _onJoinManual;
        private readonly Action<DiscoveredHost> _onJoinDiscovered;
        private readonly Action _onCancelNetwork;
        private readonly Action _onChangeNick;
        private readonly Action<string> _onPasswordSubmitted;
        private readonly Action _onPasswordCancelled;

        private InputField _ipField;
        private InputField _portField;
        private Text _statusText;
        private Text _discoveryEmptyText;
        private Text _discoveryMoreText;
        private RectTransform _discoveredRows;
        private RectTransform _waitOverlay;
        private Text _waitBadge;
        private Text _waitTitle;
        private Text _waitSubtitle;
        private Text _waitBody;
        private Text _waitCancelLabel;
        private Button _hostButton;
        private Button _joinButton;
        private readonly List<GameObject> _rowObjects = new List<GameObject>();
        private string _discoverySignature = string.Empty;
        private string _nick = string.Empty;

        // Форма «Создать комнату».
        private RectTransform _createRoomOverlay;
        private RectTransform _createRoomRoot;
        private InputField _roomNameField;
        private InputField _roomPasswordField;
        private Toggle _timerToggle;
        private Toggle _catapultToggle;
        private Toggle _botToggle;
        private Toggle _observerToggle;
        private RectTransform _timerSettingsPanel;
        private RectTransform _catapultSettingsPanel;
        private ToggleGroup _timerGroup;
        private Toggle _timer5Toggle, _timer10Toggle, _timer15Toggle, _timer20Toggle;
        private int _selectedTimerMinutes = 10;
        private Text _createRoomError;
        private RectTransform _createRoomCancelRect;
        private RectTransform _createRoomCreateRect;
        private Text _createOverlineText;
        private Text _createTitleText;
        private Text _createSubText;
        private Text _createActionLabel;
        private bool _setupOffline;
        private Text _roomNameLabel;
        private Text _roomPasswordLabel;

        // Запрос пароля при подключении.
        private RectTransform _passwordOverlay;
        private InputField _passwordField;
        private Text _passwordRoomLabel;
        private Text _passwordError;
        private string _pendingPasswordRoomName = "Комната";

        public LobbyScreen(RectTransform canvasRoot, string nickname,
            Action<RoomSettings> onLocal, Action<RoomSettings> onCreateRoom, Action<string, int> onJoinManual,
            Action<DiscoveredHost> onJoinDiscovered, Action onCancelNetwork, Action onChangeNick,
            Action<string> onPasswordSubmitted, Action onPasswordCancelled)
        {
            _onLocal = onLocal;
            _onCreateRoom = onCreateRoom;
            _onJoinManual = onJoinManual;
            _onJoinDiscovered = onJoinDiscovered;
            _onCancelNetwork = onCancelNetwork;
            _onChangeNick = onChangeNick;
            _onPasswordSubmitted = onPasswordSubmitted;
            _onPasswordCancelled = onPasswordCancelled;
            _nick = nickname ?? string.Empty;
            Root = UiKit.StretchFull(UiKit.AddRect("LobbyScreen", canvasRoot));
            Build();
            Root.gameObject.SetActive(false);
        }

        private void Build()
        {
            RectTransform veil = UiKit.StretchFull(UiKit.AddRect("Veil", Root));
            Image veilImage = UiKit.AddImage(veil, Theme.Alpha(Theme.Ink, 0.78f), true, false);
            veilImage.sprite = null;

            UiKit.MakeButton(Root, "LobbyBack", 60f, 40f, 180f, 50f, "← Назад",
                _onChangeNick, ButtonStyle.Ghost, 20);
            UiKit.CreateLabel(Root, "NetworkTitle", 270f, 40f, 800f, 50f, "СЕТЕВАЯ ИГРА", 34, Theme.Text,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            BuildNetworkCard();

            BuildCreateRoomOverlay();
            BuildPasswordOverlay();
        }
        private void BuildLocalCard()
        {
            RectTransform card = UiKit.CreateCard(Root, "LocalCard", 80f, 246f, 520f, 720f,
                Theme.Alpha(Theme.Hex("#0D182B"), 0.96f), Theme.Alpha(Theme.Border, 0.92f), 1.4f);
            RectTransform icon = UiKit.CreateCircle(card, "LocalIcon", 32f, 30f, 74f, 74f, Theme.Alpha(Theme.Gold, 0.16f));
            UiKit.CreateLabel(icon, "IconText", 0f, 0f, 74f, 74f, "2P", 28, Theme.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.CreateLabel(card, "HotseatTag", 360f, 52f, 130f, 26f, "HOTSEAT", 14, Theme.Gold, TextAnchor.MiddleRight, FontStyle.Bold);
            UiKit.CreateLabel(card, "LocalTitle", 32f, 126f, 460f, 46f, "За одним компьютером", 31, Theme.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.CreateLabel(card, "LocalSub", 32f, 174f, 460f, 30f, "Горячая партия на одном ПК", 20, Theme.Gold);
            UiKit.CreateLabel(card, "LocalDesc", 32f, 220f, 452f, 106f,
                "Игрок 1 играет светлыми, Игрок 2 — тёмными. Ходы по очереди: клик по клетке со своей фигурой и W A S D.",
                20, Theme.TextSoft, TextAnchor.UpperLeft, FontStyle.Normal, true);
            UiKit.CreateLabel(card, "LocalBullets", 32f, 352f, 452f, 172f,
                "<color=#E4B96B>●</color>   Полные правила шашмат\n"
                + "<color=#E4B96B>●</color>   Подсветка ходов и взятий\n"
                + "<color=#E4B96B>●</color>   Журнал ходов и подсказки\n"
                + "<color=#E4B96B>●</color>   Реванш сразу после партии",
                20, Theme.TextSoft, TextAnchor.UpperLeft, FontStyle.Normal, false);
            // Декоративная мини-доска.
            for (int i = 0; i < 8; i++)
            {
                RectTransform square = UiKit.TopLeft(UiKit.AddRect("MiniCell" + i, card), 32f + i * 56.5f, 540f, 50f, 20f);
                UiKit.AddImage(square, i % 2 == 0 ? Theme.Alpha(Theme.MintDeep, 0.85f) : Theme.Alpha(Theme.Gold, 0.65f), false);
            }
            UiKit.CreateLabel(card, "LocalNote", 32f, 572f, 452f, 48f,
                "Победа — 2 очка: король соперника пал (включая мат) или у него не осталось шашек. При 0:0 очко за короля начинает новый раунд. При 1:1 — ничья.", 15, Theme.Muted);
            UiKit.MakeButton(card, "StartLocal", 32f, 624f, 452f, 64f,
                "Начать локальную партию   →", () => { if (_onLocal != null) _onLocal(null); }, ButtonStyle.Primary, 23);
        }

        private void BuildNetworkCard()
        {
            RectTransform card = UiKit.CreateCard(Root, "NetworkCard", 60f, 132f, 1800f, 820f,
                Theme.Alpha(Theme.Hex("#0D182B"), 0.98f), Theme.Alpha(Theme.Border, 0.92f), 1.4f);

            // Левая колонка: подключение по IP и порту.
            UiKit.CreateLabel(card, "JoinLabel", 50f, 32f, 500f, 26f, "ПОДКЛЮЧЕНИЕ ПО IP", 15, Theme.Gold,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.CreateLabel(card, "IpLabel", 50f, 104f, 350f, 24f, "IP-адрес хоста", 15, Theme.Muted);
            UiKit.CreateLabel(card, "PortLabel", 426f, 104f, 120f, 24f, "Порт", 15, Theme.Muted);
            _ipField = UiKit.MakeInputField(card, "IpField", 50f, 132f, 360f, 62f,
                "", string.Empty, 64, 23);
            _portField = UiKit.MakeInputField(card, "PortField", 424f, 132f, 122f, 62f,
                "7777", LanSession.DefaultPort.ToString(), 5, 23);
            _joinButton = UiKit.MakeButton(card, "JoinButton", 50f, 218f, 496f, 66f,
                "Подключиться", OnJoinClicked, ButtonStyle.Secondary, 25);
            _statusText = UiKit.CreateLabel(card, "JoinStatus", 50f, 306f, 496f, 130f, string.Empty,
                19, Theme.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);

            RectTransform v1 = UiKit.TopLeft(UiKit.AddRect("Divider1", card), 590f, 30f, 1.2f, 750f);
            UiKit.AddImage(v1, Theme.Alpha(Theme.Border, 0.62f), false);
            RectTransform v2 = UiKit.TopLeft(UiKit.AddRect("Divider2", card), 1150f, 30f, 1.2f, 750f);
            UiKit.AddImage(v2, Theme.Alpha(Theme.Border, 0.62f), false);

            // Средняя колонка: создание онлайн-игры.
            UiKit.CreateLabel(card, "HostLabel", 626f, 32f, 480f, 26f, "СОЗДАТЬ ОНЛАЙН ИГРУ", 15, Theme.Gold,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            _hostButton = UiKit.MakeButton(card, "HostButton", 626f, 142f, 492f, 76f,
                "Создать онлайн игру", OpenCreateRoomForm, ButtonStyle.GoldOutline, 25);

            // Правая колонка: автопоиск в локальной сети.
            UiKit.CreateLabel(card, "DiscoverLabel", 1190f, 32f, 560f, 26f, "АВТОПОИСК В ЛОКАЛЬНОЙ СЕТИ", 15,
                Theme.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            _discoveryEmptyText = UiKit.CreateLabel(card, "DiscoveryEmpty", 1190f, 110f, 560f, 62f,
                "Ищем комнаты…", 20, Theme.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);
            RectTransform rows = UiKit.TopLeft(UiKit.AddRect("DiscoveredRows", card), 1190f, 182f, 560f, 390f);
            _discoveredRows = rows;
            _discoveryMoreText = UiKit.CreateLabel(card, "DiscoveryMore", 1190f, 584f, 560f, 34f, string.Empty,
                17, Theme.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, false);

            BuildWaitingOverlay(card);
        }
        private void BuildWaitingOverlay(RectTransform card)
        {
            _waitOverlay = UiKit.TopLeft(UiKit.AddRect("WaitingOverlay", card), 4f, 4f, 1792f, 812f);
            Image bg = UiKit.AddImage(_waitOverlay, Theme.Hex("#0D192D"), true);
            bg.type = Image.Type.Sliced;

            UiKit.CreateCircle(_waitOverlay, "WaitBadgeCircle", 846f, 110f, 100f, 100f, Theme.Alpha(Theme.Gold, 0.14f));
            _waitBadge = UiKit.CreateLabel(_waitOverlay, "WaitBadge", 846f, 110f, 100f, 100f, "LAN", 27, Theme.GoldBright,
                TextAnchor.MiddleCenter, FontStyle.Bold);
            _waitTitle = UiKit.CreateLabel(_waitOverlay, "WaitTitle", 250f, 238f, 1292f, 62f, "Комната открыта",
                42, Theme.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            _waitSubtitle = UiKit.CreateLabel(_waitOverlay, "WaitSubtitle", 250f, 304f, 1292f, 42f, "Ожидание второго игрока…",
                24, Theme.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);

            RectTransform bodyCard = UiKit.CreateCard(_waitOverlay, "WaitBodyCard", 450f, 374f, 900f, 174f,
                Theme.Alpha(Theme.PanelRaised, 0.78f), Theme.Alpha(Theme.Border, 0.8f), 1.2f);
            _waitBody = UiKit.CreateLabel(bodyCard, "WaitBody", 26f, 16f, 842f, 142f, string.Empty,
                21, Theme.TextSoft, TextAnchor.MiddleCenter, FontStyle.Normal, true);

            Button cancel = UiKit.MakeButton(_waitOverlay, "CancelNetwork", 746f, 608f, 300f, 62f,
                "Отменить", _onCancelNetwork, ButtonStyle.Ghost, 22);
            _waitCancelLabel = cancel.GetComponentInChildren<Text>();
            _waitOverlay.gameObject.SetActive(false);
        }
        private void OnJoinClicked()
        {
            string ip = (_ipField.text ?? string.Empty).Trim();
            if (ip.Length == 0)
            {
                SetStatus("Введите IP-адрес хоста — например, 192.168.1.10.", true);
                return;
            }
            int port;
            if (!int.TryParse((_portField.text ?? string.Empty).Trim(), out port) || port < 1 || port > 65535)
            {
                SetStatus("Порт должен быть числом от 1 до 65535. По умолчанию используется 7777.", true);
                return;
            }
            SetStatus("Подключение к " + ip + ":" + port + "…", false);
            if (_onJoinManual != null) _onJoinManual(ip, port);
        }

        public void Show(string nickname)
        {
            _nick = nickname ?? string.Empty;
            Root.gameObject.SetActive(true);
            if (_createRoomOverlay != null) _createRoomOverlay.gameObject.SetActive(false);
            HidePasswordPrompt();
            SetStatus(string.Empty, false);
            SetDiscoveredHosts(new List<DiscoveredHost>());
        }

        public void Hide()
        {
            Root.gameObject.SetActive(false);
            if (_createRoomOverlay != null) _createRoomOverlay.gameObject.SetActive(false);
            HidePasswordPrompt();
        }

        public void SetStatus(string message, bool error)
        {
            _statusText.text = message ?? string.Empty;
            _statusText.color = error ? Theme.Rose : Theme.Muted;
        }

        public void SetDiscoveryMessage(string message)
        {
            _discoveryEmptyText.text = message ?? string.Empty;
        }

        public void SetNetworkState(LobbyNetworkState state, string subtitle, string body, string cancelLabel, string status, bool error,
            string waitTitle = null)
        {
            bool idle = state == LobbyNetworkState.Idle;
            if (!idle && _createRoomOverlay != null)
            {
                _createRoomOverlay.gameObject.SetActive(false);
            }
            _waitOverlay.gameObject.SetActive(!idle);
            _hostButton.interactable = idle;
            _joinButton.interactable = idle;
            _ipField.interactable = idle;
            _portField.interactable = idle;
            if (!idle)
            {
                _waitBadge.text = state == LobbyNetworkState.Hosting ? "LAN" : "•••";
                _waitTitle.text = !string.IsNullOrEmpty(waitTitle)
                    ? waitTitle
                    : (state == LobbyNetworkState.Hosting ? "Комната открыта" : "Подключение…");
                _waitSubtitle.text = subtitle ?? string.Empty;
                _waitBody.text = body ?? string.Empty;
                _waitCancelLabel.text = cancelLabel ?? "Отменить";
            }
            SetStatus(status ?? string.Empty, error);
        }

        public void SetDiscoveredHosts(List<DiscoveredHost> hosts)
        {
            hosts = hosts ?? new List<DiscoveredHost>();
            var signature = new System.Text.StringBuilder();
            int count = Mathf.Min(hosts.Count, 4);
            for (int i = 0; i < count; i++)
            {
                signature.Append(hosts[i].Key).Append('|').Append(hosts[i].Nick).Append('|').Append(hosts[i].RoomName).Append(';');
            }
            if (signature.ToString() == _discoverySignature)
            {
                return;
            }
            _discoverySignature = signature.ToString();
            foreach (GameObject row in _rowObjects)
            {
                if (row != null)
                {
                    row.SetActive(false);
                    UnityEngine.Object.Destroy(row);
                }
            }
            _rowObjects.Clear();
            _discoveryEmptyText.gameObject.SetActive(hosts.Count == 0);
            _discoveryMoreText.text = hosts.Count > 4 ? "И ещё " + (hosts.Count - 4) + " — уточните IP у хоста." : string.Empty;
            for (int i = 0; i < count; i++)
            {
                DiscoveredHost host = hosts[i];
                string roomLabel = string.IsNullOrEmpty(host.RoomName) ? "Комната" : host.RoomName;
                string label = roomLabel + "   ·   " + host.Nick + "   ·   " + host.Address + ":" + host.Port;
                Button b = UiKit.MakeButton(_discoveredRows, "DiscoveredHost_" + i, 0f, i * 70f, 610f, 62f,
                    label, () => { if (_onJoinDiscovered != null) _onJoinDiscovered(host); },
                    ButtonStyle.GoldOutline, 17);
                _rowObjects.Add(b.transform.parent.gameObject);
            }
        }

        // ───────────────────────── Форма «Создать комнату» ─────────────────────────

        private static bool EnterPressed()
        {
            return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
        }

        private void BuildCreateRoomOverlay()
        {
            _createRoomOverlay = UiKit.StretchFull(UiKit.AddRect("CreateRoomOverlay", Root));
            Image dim = UiKit.AddImage(_createRoomOverlay, Theme.Alpha(Theme.Ink, 0.74f), true, false);
            dim.sprite = null;

            RectTransform body = UiKit.CreateCard(_createRoomOverlay, "CreateRoomCard", 560f, 297f, 800f, 486f,
                Theme.Hex("#0D1A2E"), Theme.Alpha(Theme.Gold, 0.86f), 1.8f);
            _createRoomRoot = (RectTransform)body.parent;

            _createOverlineText = UiKit.CreateLabel(body, "CreateOverline", 36f, 20f, 600f, 22f, "СОЗДАТЬ КОМНАТУ", 14, Theme.Gold,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            _createTitleText = UiKit.CreateLabel(body, "CreateTitle", 36f, 40f, 600f, 46f, "Новая комната", 33, Theme.Text,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            _createSubText = UiKit.CreateLabel(body, "CreateSub", 36f, 88f, 728f, 26f, string.Empty, 16, Theme.Muted);
            _createSubText.gameObject.SetActive(false);

            _roomNameLabel = UiKit.CreateLabel(body, "RoomNameLabel", 36f, 124f, 600f, 22f, "НАЗВАНИЕ КОМНАТЫ (НЕОБЯЗАТЕЛЬНО)", 14, Theme.Gold,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            _roomNameField = UiKit.MakeInputField(body, "RoomNameField", 36f, 150f, 728f, 58f,
                "Например, Вечерняя партия", string.Empty, RoomRules.MaxRoomNameLength, 22);
            _roomNameField.onEndEdit.AddListener(value => { if (EnterPressed()) SubmitCreateRoomForm(); });

            _roomPasswordLabel = UiKit.CreateLabel(body, "RoomPasswordLabel", 36f, 220f, 700f, 22f,
                "ПАРОЛЬ КОМНАТЫ (НЕОБЯЗАТЕЛЬНО)", 14, Theme.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            _roomPasswordField = UiKit.MakeInputField(body, "RoomPasswordField", 36f, 246f, 728f, 58f,
                "Оставьте пустым — без пароля", string.Empty, RoomRules.MaxPasswordLength, 22);
            _roomPasswordField.onEndEdit.AddListener(value => { if (EnterPressed()) SubmitCreateRoomForm(); });

            // Каждый модификатор — строка [галочка] Название; настройки раскрываются под ней.
            _timerToggle = UiKit.MakeToggle(body, "TimerToggle", 36f, 318f, 728f, 40f,
                "Таймер", null, false, OnModifiersChanged, false, 19);
            RectTransform timerBody = UiKit.CreateCard(body, "TimerSettingsPanel", 36f, 360f, 728f, 70f,
                Theme.Alpha(Theme.PanelRaised, 0.72f), Theme.Alpha(Theme.Border, 0.80f), 1.2f);
            _timerSettingsPanel = (RectTransform)timerBody.parent;
            UiKit.CreateLabel(timerBody, "TimerDuration", 20f, 5f, 500f, 20f,
                "ДЛИТЕЛЬНОСТЬ ТАЙМЕРА", 12, Theme.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            _timerGroup = timerBody.gameObject.AddComponent<ToggleGroup>();
            _timerGroup.allowSwitchOff = false;
            _selectedTimerMinutes = 10;
            _timer5Toggle = UiKit.MakeToggle(timerBody, "Timer5", 20f, 28f, 166f, 36f,
                "5 минут", _timerGroup, false, value => { if (value) _selectedTimerMinutes = 5; }, true, 15);
            _timer10Toggle = UiKit.MakeToggle(timerBody, "Timer10", 200f, 28f, 166f, 36f,
                "10 минут", _timerGroup, true, value => { if (value) _selectedTimerMinutes = 10; }, true, 15);
            _timer15Toggle = UiKit.MakeToggle(timerBody, "Timer15", 380f, 28f, 166f, 36f,
                "15 минут", _timerGroup, false, value => { if (value) _selectedTimerMinutes = 15; }, true, 15);
            _timer20Toggle = UiKit.MakeToggle(timerBody, "Timer20", 560f, 28f, 166f, 36f,
                "20 минут", _timerGroup, false, value => { if (value) _selectedTimerMinutes = 20; }, true, 15);
            _timerSettingsPanel.gameObject.SetActive(false);

            _catapultToggle = UiKit.MakeToggle(body, "CatapultToggle", 36f, 362f, 728f, 40f,
                "Катапульта", null, false, OnModifiersChanged, false, 19);
            RectTransform catapultBody = UiKit.CreateCard(body, "CatapultSettingsPanel", 36f, 404f, 728f, 66f,
                Theme.Alpha(Theme.PanelRaised, 0.72f), Theme.Alpha(Theme.Border, 0.80f), 1.2f);
            _catapultSettingsPanel = (RectTransform)catapultBody.parent;
            _catapultSettingsPanel.gameObject.SetActive(false);

            _botToggle = UiKit.MakeToggle(body, "BotToggle", 36f, 404f, 728f, 40f,
                "Бот", null, false, OnModifiersChanged, false, 19);
            _observerToggle = UiKit.MakeToggle(body, "ObserverToggle", 36f, 450f, 728f, 40f,
                "Наблюдатель", null, false, OnModifiersChanged, false, 19);

            _createRoomError = UiKit.CreateLabel(body, "CreateRoomError", 36f, 370f, 728f, 28f, string.Empty,
                16, Theme.Rose, TextAnchor.MiddleLeft, FontStyle.Normal, false);
            Button cancel = UiKit.MakeButton(body, "CreateRoomCancel", 36f, 412f, 180f, 56f, "Отмена",
                CancelCreateRoom, ButtonStyle.Secondary, 21);
            _createRoomCancelRect = (RectTransform)cancel.transform.parent;
            Button create = UiKit.MakeButton(body, "CreateRoomConfirm", 393f, 412f, 368f, 56f, "Создать комнату",
                SubmitCreateRoomForm, ButtonStyle.Primary, 22);
            _createRoomCreateRect = (RectTransform)create.transform.parent;
            _createActionLabel = create.GetComponentInChildren<Text>();

            _createRoomOverlay.gameObject.SetActive(false);
            ApplyCreateRoomLayout();
        }

        private void OpenCreateRoomForm()
        {
            OpenSetup(false);
        }

        /// <summary>Главное меню: оффлайн-страница с модификаторами и большой кнопкой старта.</summary>
        public void OpenOfflineSetup()
        {
            OpenSetup(true);
        }

        private void OpenSetup(bool offline)
        {
            if (_createRoomOverlay == null) return;
            _setupOffline = offline;
            _roomNameField.text = string.Empty;
            _roomPasswordField.text = string.Empty;
            _createRoomError.text = string.Empty;
            _selectedTimerMinutes = 10;
            if (_timer10Toggle.isOn == false) _timer10Toggle.isOn = true;
            if (_timerToggle.isOn) _timerToggle.isOn = false;
            if (_catapultToggle.isOn) _catapultToggle.isOn = false;
            if (_botToggle.isOn) _botToggle.isOn = false;
            if (_observerToggle.isOn) _observerToggle.isOn = false;
            ApplySetupMode();
            ApplyCreateRoomLayout();
            Root.gameObject.SetActive(true);
            Root.SetAsLastSibling();
            _createRoomOverlay.gameObject.SetActive(true);
            _createRoomOverlay.SetAsLastSibling();
            if (!offline) _roomNameField.ActivateInputField();
        }

        private void ApplySetupMode()
        {
            bool offline = _setupOffline;
            _createOverlineText.text = offline ? "ОФФЛАЙН ИГРА" : "СОЗДАТЬ КОМНАТУ";
            _createTitleText.text = offline ? "Оффлайн игра" : "Создать онлайн игру";
            _createActionLabel.text = offline ? "Начать игру" : "Создать комнату";
            _roomNameLabel.gameObject.SetActive(!offline);
            _roomNameField.transform.parent.gameObject.SetActive(!offline);
            _roomPasswordLabel.gameObject.SetActive(!offline);
            _roomPasswordField.transform.parent.gameObject.SetActive(!offline);
            _createSubText.gameObject.SetActive(false);
            _botToggle.gameObject.SetActive(true);
            _observerToggle.gameObject.SetActive(!offline);
        }

        private void CloseCreateRoomForm()
        {
            if (_createRoomOverlay != null) _createRoomOverlay.gameObject.SetActive(false);
        }

        private void CancelCreateRoom()
        {
            bool wasOffline = _setupOffline;
            _setupOffline = false;
            CloseCreateRoomForm();
            if (wasOffline)
            {
                Root.gameObject.SetActive(false);
                if (_onChangeNick != null) _onChangeNick();
            }
        }

        private void OnModifiersChanged(bool enabled)
        {
            _createRoomError.text = string.Empty;
            ApplyCreateRoomLayout();
        }

        private void ApplyCreateRoomLayout()
        {
            bool timerOn = _timerToggle != null && _timerToggle.isOn;
            bool catapultOn = _catapultToggle != null && _catapultToggle.isOn;
            float startY = _setupOffline ? 104f : 318f;
            if (_timerToggle != null) UiKit.TopLeft((RectTransform)_timerToggle.transform, 36f, startY, 728f, 40f);
            if (_timerSettingsPanel != null) _timerSettingsPanel.gameObject.SetActive(timerOn);
            if (_timerSettingsPanel != null) UiKit.TopLeft(_timerSettingsPanel, 36f, startY + 44f, 728f, 70f);
            float catapultY = timerOn ? startY + 120f : startY + 46f;
            if (_catapultToggle != null) UiKit.TopLeft((RectTransform)_catapultToggle.transform, 36f, catapultY, 728f, 40f);
            if (_catapultSettingsPanel != null) _catapultSettingsPanel.gameObject.SetActive(false);
            float botY = catapultY + 46f;
            if (_botToggle != null) UiKit.TopLeft((RectTransform)_botToggle.transform, 36f, botY, 728f, 40f);
            float observerY = botY + 46f;
            if (_observerToggle != null) UiKit.TopLeft((RectTransform)_observerToggle.transform, 36f, observerY, 728f, 40f);
            float errorY = (_setupOffline ? botY : observerY) + 44f;
            float buttonsY = errorY + 42f;
            float height = buttonsY + 56f + 24f;
            UiKit.TopLeft(_createRoomRoot, 560f, (1080f - height) * 0.5f, 800f, height);
            if (_createRoomError != null) UiKit.TopLeft(_createRoomError.rectTransform, 36f, errorY, 728f, 28f);
            if (_createRoomCancelRect != null) UiKit.TopLeft(_createRoomCancelRect, 36f, buttonsY, 180f, 56f);
            if (_createRoomCreateRect != null) UiKit.TopLeft(_createRoomCreateRect, 393f, buttonsY, 368f, 56f);
        }

        private void SubmitCreateRoomForm()
        {
            string roomName, password, error;
            if (_setupOffline)
            {
                roomName = "Локальная партия";
                password = string.Empty;
            }
            else
            {
                string rawName = _roomNameField.text ?? string.Empty;
                if (string.IsNullOrWhiteSpace(rawName)) rawName = "комната " + _nick;
                if (!RoomRules.TryNormalizeRoomName(rawName, out roomName, out error))
                {
                    _createRoomError.text = error;
                    _roomNameField.ActivateInputField();
                    return;
                }
                if (!RoomRules.TryNormalizePassword(_roomPasswordField.text, out password, out error))
                {
                    _createRoomError.text = error;
                    _roomPasswordField.ActivateInputField();
                    return;
                }
            }
            int minutes = RoomRules.IsAllowedTimerMinutes(_selectedTimerMinutes) ? _selectedTimerMinutes : 10;
            var settings = new RoomSettings
            {
                RoomName = roomName,
                Password = password,
                TimerEnabled = _timerToggle.isOn,
                TimerMinutes = minutes,
                CatapultEnabled = _catapultToggle.isOn,
                BotEnabled = _botToggle.isOn,
                ObserverEnabled = !_setupOffline && _observerToggle.isOn
            };
            CloseCreateRoomForm();
            if (_setupOffline)
            {
                if (_onLocal != null) _onLocal(settings);
            }
            else if (_onCreateRoom != null) _onCreateRoom(settings);
        }

        // ───────────────────────── Запрос пароля при подключении ─────────────────────────

        private void BuildPasswordOverlay()
        {
            _passwordOverlay = UiKit.StretchFull(UiKit.AddRect("PasswordOverlay", Root));
            Image dim = UiKit.AddImage(_passwordOverlay, Theme.Alpha(Theme.Ink, 0.76f), true, false);
            dim.sprite = null;
            RectTransform body = UiKit.CreateCard(_passwordOverlay, "PasswordCard", 660f, 350f, 600f, 360f,
                Theme.Hex("#0D1A2E"), Theme.Alpha(Theme.Gold, 0.86f), 1.8f);
            UiKit.CreateLabel(body, "PasswordOverline", 40f, 24f, 516f, 22f, "ЗАКРЫТАЯ КОМНАТА", 14, Theme.Gold,
                TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.CreateLabel(body, "PasswordTitle", 40f, 50f, 516f, 42f, "Комната защищена паролем", 28, Theme.Text,
                TextAnchor.MiddleCenter, FontStyle.Bold);
            _passwordRoomLabel = UiKit.CreateLabel(body, "PasswordRoom", 40f, 96f, 516f, 28f, "Комната «Комната»",
                18, Theme.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.CreateLabel(body, "PasswordLabel", 40f, 134f, 516f, 22f, "ПАРОЛЬ КОМНАТЫ", 13, Theme.Gold,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            _passwordField = UiKit.MakeInputField(body, "PasswordField", 40f, 160f, 516f, 56f,
                "Введите пароль", string.Empty, RoomRules.MaxPasswordLength, 21);
            _passwordField.onEndEdit.AddListener(value =>
            {
                if (EnterPressed()) SubmitPasswordPrompt();
                else if (Input.GetKeyDown(KeyCode.Escape)) CancelPasswordPrompt();
            });
            _passwordError = UiKit.CreateLabel(body, "PasswordError", 40f, 220f, 516f, 30f, string.Empty, 15,
                Theme.Rose, TextAnchor.MiddleCenter, FontStyle.Normal, true);
            UiKit.MakeButton(body, "PasswordSubmit", 40f, 264f, 248f, 56f, "Войти", SubmitPasswordPrompt,
                ButtonStyle.Primary, 21);
            UiKit.MakeButton(body, "PasswordCancel", 308f, 264f, 248f, 56f, "Отмена", CancelPasswordPrompt,
                ButtonStyle.Secondary, 21);
            _passwordOverlay.gameObject.SetActive(false);
        }

        public void ShowPasswordPrompt(string roomName, string error)
        {
            if (_passwordOverlay == null) return;
            _pendingPasswordRoomName = string.IsNullOrEmpty(roomName) ? "Комната" : roomName;
            _passwordRoomLabel.text = "Комната «" + _pendingPasswordRoomName + "»";
            _passwordError.text = error ?? string.Empty;
            _passwordError.color = string.IsNullOrEmpty(error) ? Theme.Muted : Theme.Rose;
            _passwordField.interactable = true;
            _passwordField.text = string.Empty;
            _passwordOverlay.gameObject.SetActive(true);
            _passwordOverlay.SetAsLastSibling();
            _passwordField.ActivateInputField();
        }

        public void HidePasswordPrompt()
        {
            if (_passwordOverlay != null) _passwordOverlay.gameObject.SetActive(false);
            if (_passwordField != null)
            {
                _passwordField.text = string.Empty;
                _passwordField.interactable = true;
            }
            if (_passwordError != null) _passwordError.text = string.Empty;
        }

        private void SubmitPasswordPrompt()
        {
            if (_passwordField == null || !_passwordField.interactable) return;
            string password = (_passwordField.text ?? string.Empty).Trim();
            if (password.Length == 0)
            {
                _passwordError.color = Theme.Rose;
                _passwordError.text = "Введите пароль комнаты";
                _passwordField.ActivateInputField();
                return;
            }
            _passwordField.interactable = false;
            _passwordError.color = Theme.Muted;
            _passwordError.text = "Проверяем пароль…";
            if (_onPasswordSubmitted != null) _onPasswordSubmitted(password);
        }

        private void CancelPasswordPrompt()
        {
            if (_passwordField != null) _passwordField.interactable = true;
            if (_onPasswordCancelled != null) _onPasswordCancelled();
        }
    }
}
