using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Shashmaty.Core;
using Shashmaty.Net;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Shashmaty.View
{
    public enum AppScreen
    {
        Login,
        Lobby,
        Game
    }

    /// <summary>
    /// Корневой контроллер приложения: связывает правила, 3D-вид, интерфейс и LAN-сессию.
    /// Хост (или локальная игра) — единственный источник истины; гость показывает снимки хоста.
    /// </summary>
    public sealed partial class GameApp : MonoBehaviour
    {
        private const string NickPrefKey = "shashmaty.nickname";
        private static readonly int[] NoCells = new int[0];

        private StageView _stage;
        private BoardView _board;
        private GameInputController _input;
        private LoginScreen _login;
        private LobbyScreen _lobby;
        private SettingsScreen _settingsScreen;
        private HelpScreen _helpScreen;
        private GameHud _hud;
        private CanvasScaler _canvasScaler;
        private RectTransform _uiRoot;
        private readonly List<UiScaleTarget> _uiScaleTargets = new List<UiScaleTarget>();
        private int _lastCanvasWidth;
        private int _lastCanvasHeight;
        private AndroidJavaObject _androidMulticastLock;

        /// <summary>
        /// Один масштабируемый блок интерфейса. В отличие от масштаба всего Canvas, блок
        /// остаётся привязан к своему краю/центру экрана, а размеры его содержимого меняются.
        /// </summary>
        private sealed class UiScaleTarget
        {
            public RectTransform Rect;
            public Vector2 BaseAnchoredPosition;
            public float BaseWidth;
            public float BaseHeight;
            public float ParentWidth;
            public float ParentHeight;
            public int HorizontalAnchor; // -1 — лево, 0 — центр, 1 — право
            public int VerticalAnchor;   // -1 — верх, 0 — центр, 1 — низ
        }

        private AppScreen _screen = AppScreen.Login;
        private string _nickname = string.Empty;
        private string _whiteName = "Светлые";
        private string _blackName = "Тёмные";

        private GameEngine _engine;
        private GameSnapshot _snapshot;
        private bool _isLocalMode = true;
        private bool _isNetworkGame;
        private bool _isHost = true;
        private bool _isGuest;
        private bool _isObserver;
        private bool _pendingIsObserver;
        private bool _pendingBotEnabled;
        private bool _observerAuthPending;
        private int _observerAuthAttempts;
        private bool _observerStarted;
        private float _botMoveAt = -1f;
        private int _localSide;
        private bool _resultShown;
        private bool _promotionRequestPending;

        private LanSession _session;
        private LanDiscovery _discovery;
        private LobbyNetworkState _lobbyNetState = LobbyNetworkState.Idle;
        private float _nextDiscoveryRefresh;

        private string _pendingHostNick;
        private string _pendingGuestNick;
        private int _pendingHostSide;
        private string _pendingRoomName = "Комната";
        private int _pendingTimerTotalMs;
        private int _lastGuestStepFrom = -1;
        private int _lastGuestStepTo = -1;
        private int _lastGuestStepPieceId = -1;

        // Комната, авторизация по паролю, таймер и чат.
        private RoomSettings _roomSettings;
        private RoomSettings _localSettings;
        private string _roomName = "Комната";
        private bool _hostAuthPending;
        private int _authAttempts;
        private readonly GameTimer _timer = new GameTimer();
        private float _lastClockSampleAt;
        private float _lastClockBroadcastAt;
        private readonly List<ChatEntry> _chatHistory = new List<ChatEntry>();
        private int _chatMoveLogCount;
        private string _lastShownScoreEvent = string.Empty;

        public bool IsGameplayScreen { get { return _screen == AppScreen.Game; } }
        public bool AppliesLocally { get { return _isLocalMode || _isHost; } }
        public bool ShiftHeld { get { return _hud != null && _hud.ShiftHeld; } }

        /// <summary>Масштаб камеры поля (pinch двумя пальцами / колесо мыши на ПК).</summary>
        public void ZoomBy(float factor)
        {
            if (_stage != null) _stage.ZoomBy(factor);
        }

        public void RotateBy(float degrees)
        {
            if (_stage != null) _stage.RotateBy(degrees);
        }

        // ───────────────────────── Запуск и каркас ─────────────────────────

        private void Awake()
        {
            // Режим экрана задаётся один раз в Awake/Start. GameApp создаётся через Bootstrap
            // и помечен DontDestroyOnLoad, поэтому настройки сохраняются между сценами.
            ApplyDisplayMode();
        }

        /// <summary>
        /// Windows — настоящий ExclusiveFullScreen в нативном разрешении монитора.
        /// Android — полноэкранный режим без системных панелей, ориентация только landscape
        /// (автоповорот влево/вправо), разрешение — нативное разрешение устройства.
        /// </summary>
        private void ApplyDisplayMode()
        {
            Resolution native = Screen.currentResolution;
            if (Application.platform == RuntimePlatform.Android)
            {
                Screen.fullScreen = true;
                Screen.fullScreenMode = FullScreenMode.FullScreenWindow;
                Screen.SetResolution(native.width, native.height, FullScreenMode.FullScreenWindow);
                Screen.orientation = ScreenOrientation.AutoRotation;
                Screen.autorotateToLandscapeLeft = true;
                Screen.autorotateToLandscapeRight = true;
                Screen.autorotateToPortrait = false;
                Screen.autorotateToPortraitUpsideDown = false;
                HideAndroidSystemBars();
            }
            else
            {
                Screen.fullScreenMode = FullScreenMode.ExclusiveFullScreen;
                Screen.SetResolution(native.width, native.height, FullScreenMode.ExclusiveFullScreen);
            }
        }

        private void HideAndroidSystemBars()
        {
            if (Application.platform != RuntimePlatform.Android) return;
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                using (AndroidJavaObject window = activity.Call<AndroidJavaObject>("getWindow"))
                using (AndroidJavaObject decor = window.Call<AndroidJavaObject>("getDecorView"))
                using (var view = new AndroidJavaClass("android.view.View"))
                {
                    int flags = view.GetStatic<int>("SYSTEM_UI_FLAG_IMMERSIVE_STICKY")
                                | view.GetStatic<int>("SYSTEM_UI_FLAG_FULLSCREEN")
                                | view.GetStatic<int>("SYSTEM_UI_FLAG_HIDE_NAVIGATION")
                                | view.GetStatic<int>("SYSTEM_UI_FLAG_LAYOUT_STABLE")
                                | view.GetStatic<int>("SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN")
                                | view.GetStatic<int>("SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION");
                    decor.Call("setSystemUiVisibility", flags);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Android immersive mode: " + ex.Message);
            }
        }

        /// <summary>
        /// Android-фильтр отбрасывает широковещательные UDP-пакеты без Wi-Fi MulticastLock.
        /// Держим блокировку, пока приложение живо, чтобы маячки LAN-комнат доходили в обе стороны.
        /// </summary>
        private void AcquireAndroidMulticastLock()
        {
            if (Application.platform != RuntimePlatform.Android || _androidMulticastLock != null) return;
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                using (AndroidJavaObject wifi = activity.Call<AndroidJavaObject>("getSystemService", "wifi"))
                {
                    if (wifi == null) return;
                    AndroidJavaObject wifiLock = wifi.Call<AndroidJavaObject>("createMulticastLock", "ShashmatyLanDiscovery");
                    wifiLock.Call("setReferenceCounted", false);
                    wifiLock.Call("acquire");
                    _androidMulticastLock = wifiLock;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("MulticastLock unavailable: " + ex.Message);
            }
        }

        private void ReleaseAndroidMulticastLock()
        {
            if (_androidMulticastLock == null) return;
            try
            {
                _androidMulticastLock.Call("release");
                _androidMulticastLock.Dispose();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("MulticastLock release: " + ex.Message);
            }
            _androidMulticastLock = null;
        }

        /// <summary>
        /// HUD свёрстан в системе координат 1920×1080. Для любого соотношения сторон выбираем
        /// сопоставление по той оси, которая даёт виртуальный холст не меньше 1920×1080:
        /// в широком ландшафте — по высоте, в более узком/портретном — по ширине. Так интерфейс
        /// не обрезается при смене ориентации/размера окна.
        /// </summary>
        private void ApplyCanvasScale()
        {
            if (_canvasScaler == null) return;
            int w = Screen.width;
            int h = Screen.height;
            if (w <= 0 || h <= 0) return;
            // Ландшафт: масштабируем по ширине, чтобы интерфейс занимал весь экран
            // и на 16:9, и на вытянутых 20:9/21:9. Высоту дизайна 1920×1080 подгоняем
            // отдельно (см. ApplyDesignRoot) — элементы не обрезаются снизу.
            _canvasScaler.matchWidthOrHeight = 0f;
            ApplyDesignRoot();
            _lastCanvasWidth = w;
            _lastCanvasHeight = h;
        }

        /// <summary>Растягивает/сжимает дизайн 1920×1080 по высоте под фактический виртуальный экран.</summary>
        private void ApplyDesignRoot()
        {
            if (_uiRoot == null || Screen.width <= 0 || Screen.height <= 0) return;
            float virtualWidth = 1920f;
            float virtualHeight = Screen.height * virtualWidth / Screen.width;
            float sy = Mathf.Min(1f, virtualHeight / 1080f);
            // Сам Canvas всегда занимает весь экран. Пользовательский масштаб применяется
            // не к нему, а к отдельным блокам интерфейса (см. ApplyUiElementScale).
            _uiRoot.localScale = new Vector3(1f, sy, 1f);
            _uiRoot.anchoredPosition = new Vector2(0f, -(virtualHeight - 1080f * sy) * 0.5f);
            ApplyUiElementScale();
        }

        private void CaptureUiScaleTargets()
        {
            _uiScaleTargets.Clear();
            if (_uiRoot == null) return;
            RectTransform[] roots =
            {
                _login != null ? _login.Root : null,
                _lobby != null ? _lobby.Root : null,
                _hud != null ? _hud.Root : null,
                _settingsScreen != null ? _settingsScreen.Root : null,
                _helpScreen != null ? _helpScreen.Root : null
            };
            bool[] active = new bool[roots.Length];
            // Временно включаем все экраны, чтобы Unity рассчитал размеры их RectTransform
            // (включая скрытые модальные окна) до первого показа.
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] == null) continue;
                active[i] = roots[i].gameObject.activeSelf;
                roots[i].gameObject.SetActive(true);
            }
            Canvas.ForceUpdateCanvases();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null) CollectUiScaleTargets(roots[i]);
            }
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null && roots[i].gameObject.activeSelf != active[i])
                {
                    roots[i].gameObject.SetActive(active[i]);
                }
            }
            Canvas.ForceUpdateCanvases();
        }

        private void CollectUiScaleTargets(RectTransform parent)
        {
            if (parent == null) return;
            for (int i = 0; i < parent.childCount; i++)
            {
                RectTransform child = parent.GetChild(i) as RectTransform;
                if (child == null) continue;
                bool topLeft = child.anchorMin.x < 0.001f && child.anchorMin.y > 0.999f
                               && child.anchorMax.x < 0.001f && child.anchorMax.y > 0.999f
                               && child.pivot.x < 0.001f && child.pivot.y > 0.999f;
                float width = child.rect.width;
                float height = child.rect.height;
                float parentWidth = Mathf.Max(1f, parent.rect.width);
                float parentHeight = Mathf.Max(1f, parent.rect.height);
                bool wholeScreen = width >= parentWidth * 0.97f && height >= parentHeight * 0.97f;
                if (!topLeft || wholeScreen)
                {
                    // Контейнеры (фон, затемняющая вуаль, боковая панель) сами не масштабируем:
                    // иначе они перестанут заполнять экран. Масштабируем их содержимое ниже.
                    CollectUiScaleTargets(child);
                    continue;
                }
                if (width <= 0.01f || height <= 0.01f) continue;

                float x = child.anchoredPosition.x;
                float top = -child.anchoredPosition.y;
                float rightMargin = parentWidth - x - width;
                float bottomMargin = parentHeight - top - height;
                var target = new UiScaleTarget
                {
                    Rect = child,
                    BaseAnchoredPosition = child.anchoredPosition,
                    BaseWidth = width,
                    BaseHeight = height,
                    ParentWidth = parentWidth,
                    ParentHeight = parentHeight,
                    HorizontalAnchor = Mathf.Abs(x - rightMargin) <= Mathf.Max(2f, parentWidth * 0.01f)
                        ? 0
                        : (x < rightMargin ? -1 : 1),
                    VerticalAnchor = Mathf.Abs(top - bottomMargin) <= Mathf.Max(2f, parentHeight * 0.01f)
                        ? 0
                        : (top < bottomMargin ? -1 : 1)
                };
                _uiScaleTargets.Add(target);
            }
        }

        /// <summary>Меняет размеры блоков интерфейса, сохраняя их привязку к краям/центру экрана.</summary>
        private void ApplyUiElementScale()
        {
            if (_uiScaleTargets.Count == 0) return;
            float wanted = Mathf.Clamp(GameSettings.UiScalePercent, GameSettings.UiScaleMin,
                GameSettings.UiScaleMaximum) / 100f;
            for (int i = 0; i < _uiScaleTargets.Count; i++)
            {
                UiScaleTarget t = _uiScaleTargets[i];
                if (t.Rect == null) continue;
                float factor = wanted;
                if (factor > 1f)
                {
                    // Не позволяем отдельному блоку выйти за границы экрана: на широких
                    // элементах (справка, большая карточка комнаты) рост чуть меньше.
                    float maxFit = float.PositiveInfinity;
                    if (t.HorizontalAnchor < 0)
                        maxFit = Mathf.Min(maxFit, (t.ParentWidth - t.BaseAnchoredPosition.x) / t.BaseWidth);
                    else if (t.HorizontalAnchor > 0)
                    {
                        float right = t.ParentWidth - t.BaseAnchoredPosition.x - t.BaseWidth;
                        maxFit = Mathf.Min(maxFit, (t.ParentWidth - right) / t.BaseWidth);
                    }
                    else maxFit = Mathf.Min(maxFit, t.ParentWidth / t.BaseWidth);

                    float top = -t.BaseAnchoredPosition.y;
                    if (t.VerticalAnchor < 0)
                        maxFit = Mathf.Min(maxFit, (t.ParentHeight - top) / t.BaseHeight);
                    else if (t.VerticalAnchor > 0)
                    {
                        float bottom = t.ParentHeight - top - t.BaseHeight;
                        maxFit = Mathf.Min(maxFit, (t.ParentHeight - bottom) / t.BaseHeight);
                    }
                    else maxFit = Mathf.Min(maxFit, t.ParentHeight / t.BaseHeight);
                    factor = Mathf.Min(factor, Mathf.Max(1f, maxFit));
                }

                float width = t.BaseWidth * factor;
                float height = t.BaseHeight * factor;
                float x = t.BaseAnchoredPosition.x;
                if (t.HorizontalAnchor == 0) x += (t.BaseWidth - width) * 0.5f;
                else if (t.HorizontalAnchor > 0) x += t.BaseWidth - width;
                float topEdge = -t.BaseAnchoredPosition.y;
                if (t.VerticalAnchor == 0) topEdge += (t.BaseHeight - height) * 0.5f;
                else if (t.VerticalAnchor > 0) topEdge += t.BaseHeight - height;

                t.Rect.localScale = new Vector3(factor, factor, 1f);
                t.Rect.anchoredPosition = new Vector2(x, -topEdge);
            }
        }

        private void Start()
        {
            GameSettings.Load();
            Application.runInBackground = true;
            Physics.autoSyncTransforms = true;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            AcquireAndroidMulticastLock();

            _stage = gameObject.AddComponent<StageView>();
            _stage.Build();

            var boardGo = new GameObject("Board");
            boardGo.transform.SetParent(transform, false);
            _board = boardGo.AddComponent<BoardView>();
            _board.BuildBoard();

            RectTransform canvasRoot = BuildCanvas();
            _uiRoot = UiKit.TopLeft(UiKit.AddRect("UiDesign", canvasRoot), 0f, 0f, 1920f, 1080f);
            ApplyCanvasScale();
            _hud = new GameHud(_uiRoot);
            _hud.OnPromote = RequestPromote;
            _hud.OnExitConfirmed = OnExitConfirmed;
            _hud.OnChatSubmit = OnChatSubmitted;
            _login = new LoginScreen(_uiRoot,
                () => { if (_lobby != null) _lobby.OpenOfflineSetup(); },
                () => GoToLobby(string.Empty, false),
                ShowSettings, ShowHelp);
            _lobby = new LobbyScreen(_uiRoot, _nickname,
                StartOfflineGame, OnCreateRoom, OnJoinByIp, OnJoinDiscovered, OnCancelNetwork, OnChangeNickFromLobby,
                OnPasswordSubmitted, OnPasswordCancelled);
            _settingsScreen = new SettingsScreen(_uiRoot, OnSettingsNicknameSaved, ApplyCanvasScale);
            _helpScreen = new HelpScreen(_uiRoot);
            CaptureUiScaleTargets();

            _input = gameObject.AddComponent<GameInputController>();
            _input.Initialize(this, _stage.Cam, _board);
            ApplyCanvasScale();
            if (Application.isMobilePlatform || Application.platform == RuntimePlatform.Android)
            {
                // Увеличиваем зоны касания кнопок/полей до ~48 dp, не меняя вёрстку экранов.
                UiKit.ExpandTouchTargets(_uiRoot, 48f);
            }

            string saved = PlayerPrefs.GetString(NickPrefKey, string.Empty);
            string normalized, error;
            if (!NicknameRules.TryNormalize(saved, out normalized, out error))
            {
                saved = string.Empty;
            }
            if (string.IsNullOrEmpty(saved)) saved = "Игрок";
            _nickname = saved;
            _screen = AppScreen.Login;
            _stage.ShowMenu();
            _stage.SnapCamera();
            _login.Show();
            StartSmokeIfRequested();
        }

        private RectTransform BuildCanvas()
        {
            var canvasGo = new GameObject("UI Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            scaler.referencePixelsPerUnit = 100f;
            _canvasScaler = scaler;

            var eventGo = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            eventGo.transform.SetParent(transform, false);
            return canvasGo.GetComponent<RectTransform>();
        }

        // ───────────────────────── Вход и лобби ─────────────────────────

        private void OnLoginSubmit(string rawNick)
        {
            string nick, error;
            if (!NicknameRules.TryNormalize(rawNick, out nick, out error))
            {
                return;
            }
            _nickname = nick;
            PlayerPrefs.SetString(NickPrefKey, nick);
            PlayerPrefs.Save();
            GoToLobby(string.Empty, false);
        }

        private void GoToLobby(string message, bool error)
        {
            StopNetworking();
            _engine = null;
            _snapshot = null;
            _board.ClearBoard();
            _input.ResetInput();
            _hud.Hide();
            _login.Hide();
            _screen = AppScreen.Lobby;
            _stage.ShowMenu();
            _stage.SnapCamera();
            _lobby.Show(_nickname);
            _lobbyNetState = LobbyNetworkState.Idle;
            _lobby.SetNetworkState(LobbyNetworkState.Idle, string.Empty, string.Empty, "Отменить", message, error);
            StartLobbyDiscovery();
        }

        private void OnChangeNickFromLobby()
        {
            if (_lobbyNetState != LobbyNetworkState.Idle)
            {
                StopNetworking();
            }
            StopDiscovery();
            _lobby.Hide();
            _screen = AppScreen.Login;
            _stage.ShowMenu();
            _login.Show();
        }

        private void ShowSettings()
        {
            if (_settingsScreen == null || _screen == AppScreen.Game) return;
            _settingsScreen.Show(_nickname);
        }

        private void ShowHelp()
        {
            if (_helpScreen == null || _screen == AppScreen.Game) return;
            _helpScreen.Show();
        }

        private void OnSettingsNicknameSaved(string nickname)
        {
            _nickname = nickname;
            PlayerPrefs.SetString(NickPrefKey, nickname);
            PlayerPrefs.Save();
            if (_lobby != null) _lobby.Show(nickname);
            _lobby?.Hide();
        }

        private void StartLobbyDiscovery()
        {
            StopDiscovery();
            try
            {
                _discovery = LanDiscovery.StartListening();
                _lobby.SetDiscoveryMessage("Ищем комнаты…");
            }
            catch (Exception ex)
            {
                _discovery = null;
                // Автообнаружение — удобство, а не обязательный путь: ручное подключение по IP работает всегда.
                _lobby.SetDiscoveryMessage("Автопоиск недоступен.");
                Debug.LogWarning("LAN discovery unavailable: " + ex.Message);
            }
            _nextDiscoveryRefresh = 0f;
            if (_lobby != null) _lobby.SetDiscoveredHosts(new List<DiscoveredHost>());
        }

        private void StopDiscovery()
        {
            if (_discovery != null)
            {
                try { _discovery.Dispose(); } catch { }
                _discovery = null;
            }
        }

        private void StopNetworking()
        {
            StopDiscovery();
            LanSession session = _session;
            _session = null;
            if (session != null)
            {
                try { session.Close(); } catch { }
                try { session.Dispose(); } catch { }
            }
            _lobbyNetState = LobbyNetworkState.Idle;
            _isNetworkGame = false;
            _isHost = false;
            _isGuest = false;
            _isObserver = false;
            _observerStarted = false;
            _observerAuthPending = false;
            _observerAuthAttempts = 0;
            _pendingHostNick = null;
            _pendingGuestNick = null;
            _pendingHostSide = 0;
            _pendingRoomName = "Комната";
            _pendingTimerTotalMs = 0;
            _roomSettings = null;
            _hostAuthPending = false;
            _authAttempts = 0;
            _roomName = "Комната";
            _timer.Configure(0);
            _chatHistory.Clear();
            _chatMoveLogCount = 0;
            if (_hud != null) _hud.ClearChat();
            _lastShownScoreEvent = string.Empty;
        }

        private void OnCreateRoom(RoomSettings requestedSettings)
        {
            if (_screen != AppScreen.Lobby || _lobbyNetState != LobbyNetworkState.Idle)
            {
                return;
            }
            if (requestedSettings == null) return;
            string roomName, password, error;
            if (!RoomRules.TryNormalizeRoomName(requestedSettings.RoomName, out roomName, out error))
            {
                _lobby.SetStatus(error, true);
                return;
            }
            if (!RoomRules.TryNormalizePassword(requestedSettings.Password, out password, out error))
            {
                _lobby.SetStatus(error, true);
                return;
            }
            int minutes = RoomRules.IsAllowedTimerMinutes(requestedSettings.TimerMinutes)
                ? requestedSettings.TimerMinutes : 10;
            var settings = new RoomSettings
            {
                RoomName = roomName,
                Password = password,
                TimerEnabled = requestedSettings.TimerEnabled,
                TimerMinutes = minutes,
                CatapultEnabled = requestedSettings.CatapultEnabled,
                BotEnabled = requestedSettings.BotEnabled,
                ObserverEnabled = requestedSettings.ObserverEnabled
            };
            StopDiscovery();
            LanSession session = null;
            int lastError = 0;
            for (int port = LanSession.DefaultPort; port < LanSession.DefaultPort + 10; port++)
            {
                try
                {
                    session = LanSession.StartHost(port, _nickname, settings.BotEnabled, settings.ObserverEnabled);
                    break;
                }
                catch (SocketException ex)
                {
                    lastError = ex.ErrorCode;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("Host start failed: " + ex.Message);
                    break;
                }
            }
            if (session == null)
            {
                _lobby.SetStatus("Не удалось открыть комнату: порты 7777–7786 заняты или недоступны."
                                 + (lastError != 0 ? " Код ошибки: " + lastError : string.Empty), true);
                StartLobbyDiscovery();
                return;
            }

            _session = session;
            _isNetworkGame = true;
            _isLocalMode = false;
            _isHost = true;
            _isGuest = false;
            _isObserver = false;
            _localSide = 0;
            _engine = new GameEngine(GameEngine.StandardPlacement(), PlayerColor.White, 0, 0, settings.CatapultEnabled);
            _snapshot = null;
            _whiteName = _nickname;
            _blackName = "Гость";
            _lobbyNetState = LobbyNetworkState.Hosting;
            _roomSettings = settings;
            _roomName = settings.RoomName;
            _hostAuthPending = false;
            _authAttempts = 0;
            _timer.Configure(0);
            _chatHistory.Clear();
            _chatMoveLogCount = 0;
            _hud.ClearChat();
            try
            {
                LanDiscovery advertiser = LanDiscovery.CreateAdvertiser();
                advertiser.StartAdvertising(_nickname, session.Port, _roomName);
                _discovery = advertiser;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("LAN advertising unavailable: " + ex.Message);
            }
            string body = "Ваш IP: " + string.Join("  ·  ", LocalAddresses().Select(ip => ip + ":" + session.Port))
                          + (settings.HasPassword ? "\nПароль: установлен" : "\nПароль: не требуется")
                          + "\n\nПередайте другу адрес или подождите: комната уже видна в локальной сети.";
            _lobby.SetNetworkState(LobbyNetworkState.Hosting,
                "Ожидание второго игрока…",
                body, "Отменить комнату", "Комната создана. Ожидание гостя…", false,
                "Комната «" + _roomName + "»");
            if (settings.BotEnabled) StartHostGame();
        }

        private static List<string> LocalAddresses()
        {
            var result = new List<string>();
            try
            {
                foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up
                        || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    {
                        continue;
                    }
                    foreach (UnicastIPAddressInformation info in nic.GetIPProperties().UnicastAddresses)
                    {
                        if (info.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            string ip = info.Address.ToString();
                            if (!ip.StartsWith("169.254.", StringComparison.Ordinal) && !result.Contains(ip))
                            {
                                result.Add(ip);
                            }
                        }
                    }
                }
            }
            catch
            {
                // Ниже добавим localhost.
            }
            if (result.Count == 0)
            {
                result.Add("127.0.0.1");
            }
            return result;
        }

        private void OnJoinByIp(string ip, int port)
        {
            OnJoinRoom(ip, port);
        }

        private void OnJoinDiscovered(DiscoveredHost host)
        {
            if (host != null)
            {
                OnJoinRoom(host.Address, host.Port);
            }
        }

        private void OnJoinRoom(string ip, int port)
        {
            if (_screen != AppScreen.Lobby || _lobbyNetState != LobbyNetworkState.Idle)
            {
                return;
            }
            StopDiscovery();
            LanSession session;
            try
            {
                session = LanSession.Connect(ip, port, _nickname);
            }
            catch (Exception ex)
            {
                _lobby.SetStatus("Не удалось начать подключение: " + ex.Message, true);
                StartLobbyDiscovery();
                return;
            }
            _session = session;
            _isNetworkGame = true;
            _isLocalMode = false;
            _isHost = false;
            _isGuest = true;
            _isObserver = false;
            _engine = null;
            _snapshot = null;
            _pendingHostNick = null;
            _pendingGuestNick = _nickname;
            _pendingHostSide = 0;
            _pendingRoomName = "Комната";
            _pendingTimerTotalMs = 0;
            _roomName = "Комната";
            _roomSettings = null;
            _timer.Configure(0);
            _chatHistory.Clear();
            _chatMoveLogCount = 0;
            _hud.ClearChat();
            _lobbyNetState = LobbyNetworkState.Connecting;
            _lobby.SetNetworkState(LobbyNetworkState.Connecting,
                "К " + ip + ":" + port,
                "Устанавливаем соединение с хостом.\nОбычно это занимает меньше секунды.",
                "Отменить подключение", "Подключаемся к " + ip + ":" + port + "…", false);
        }

        private void OnCancelNetwork()
        {
            if (_screen != AppScreen.Lobby || _lobbyNetState == LobbyNetworkState.Idle)
            {
                return;
            }
            bool wasHosting = _lobbyNetState == LobbyNetworkState.Hosting;
            if (_session != null && _session.IsConnected)
            {
                _session.Send(Protocol.LeavePacket(wasHosting ? "Хост закрыл комнату" : "Гость отменил подключение"));
            }
            _lobby.HidePasswordPrompt();
            StopNetworking();
            _lobby.SetNetworkState(LobbyNetworkState.Idle, string.Empty, string.Empty, "Отменить",
                wasHosting ? "Комната закрыта." : "Подключение отменено.", false);
            StartLobbyDiscovery();
        }

        // ── Авторизация по паролю комнаты ──

        private void OnPasswordSubmitted(string password)
        {
            if (_screen != AppScreen.Lobby || _session == null || _isHost || _lobbyNetState != LobbyNetworkState.Connecting)
            {
                return;
            }
            if (!_session.Send(Protocol.AuthAnswerPacket(password)))
            {
                _lobby.HidePasswordPrompt();
                _lobby.SetNetworkState(LobbyNetworkState.Idle, string.Empty, string.Empty, "Отменить",
                    "Соединение потеряно. Попробуйте подключиться снова.", true);
                StopNetworking();
                StartLobbyDiscovery();
            }
        }

        private void OnPasswordCancelled()
        {
            _lobby.HidePasswordPrompt();
            OnCancelNetwork();
        }

        private void OnHostPeerConnected()
        {
            if (_screen != AppScreen.Lobby || _lobbyNetState != LobbyNetworkState.Hosting || _session == null)
            {
                return;
            }
            if (_roomSettings != null && _roomSettings.HasPassword)
            {
                _hostAuthPending = true;
                _authAttempts = 0;
                _session.Send(Protocol.AuthRequiredPacket(_roomName));
                return;
            }
            StartHostGame();
        }

        private void HandleHostAuthAnswer(NetPacket packet)
        {
            if (_screen != AppScreen.Lobby || _lobbyNetState != LobbyNetworkState.Hosting
                || !_hostAuthPending || _session == null || _roomSettings == null)
            {
                return;
            }
            _authAttempts++;
            string provided = packet.Get(0);
            if (string.Equals(provided, _roomSettings.Password, StringComparison.Ordinal))
            {
                _hostAuthPending = false;
                StartHostGame();
                return;
            }
            if (_authAttempts >= 5)
            {
                _session.Send(Protocol.AuthFailPacket("Слишком много неверных попыток. Подключение отклонено."));
                HandleNetworkLoss("Гость не прошёл проверку пароля. Комната закрыта.", true);
                return;
            }
            _session.Send(Protocol.AuthFailPacket("Неверный пароль комнаты."));
        }

        private void OnHostObserverConnected()
        {
            if (_session == null) return;
            if (_roomSettings != null && _roomSettings.HasPassword)
            {
                _observerAuthPending = true;
                _observerAuthAttempts = 0;
                _session.SendToObserver(Protocol.AuthRequiredPacket(_roomName));
                return;
            }
            _observerAuthPending = false;
            SendStartToObserverIfPossible();
        }

        private void HandleHostObserverAuthAnswer(NetPacket packet)
        {
            if (_session == null || _roomSettings == null || !_observerAuthPending) return;
            _observerAuthAttempts++;
            if (string.Equals(packet.Get(0), _roomSettings.Password, StringComparison.Ordinal))
            {
                _observerAuthPending = false;
                SendStartToObserverIfPossible();
                return;
            }
            if (_observerAuthAttempts >= 5)
            {
                _session.SendToObserver(Protocol.AuthFailPacket("Слишком много неверных попыток. Наблюдение отклонено."));
                _session.CloseObserver();
                _observerAuthPending = false;
                return;
            }
            _session.SendToObserver(Protocol.AuthFailPacket("Неверный пароль комнаты."));
        }

        private void HandleHostObserverPacket(NetPacket packet)
        {
            if (packet == null || _session == null) return;
            if (packet.Type == Protocol.AuthAnswer)
            {
                HandleHostObserverAuthAnswer(packet);
                return;
            }
            if (_screen != AppScreen.Game || !_session.HasObserver) return;
            switch (packet.Type)
            {
                case Protocol.ChatSend:
                    PublishHostChat(_session.ObserverNick ?? "Наблюдатель", packet.Get(0));
                    break;
                case Protocol.Ping:
                    _session.SendToObserver(new NetPacket(Protocol.Pong));
                    break;
                case Protocol.Leave:
                    _session.CloseObserver();
                    break;
            }
        }

        private void SendStartToObserverIfPossible()
        {
            if (_session == null || !_session.HasObserver || _observerAuthPending
                || _screen != AppScreen.Game || _snapshot == null) return;
            bool botEnabled = _roomSettings != null && _roomSettings.BotEnabled;
            bool hasPassword = _roomSettings != null && _roomSettings.HasPassword;
            bool catapultEnabled = _roomSettings != null && _roomSettings.CatapultEnabled;
            _session.SendToObserver(Protocol.StartPacket(_nickname, _blackName, PlayerColor.White, _roomName,
                _timer.TotalMs, hasPassword, catapultEnabled, botEnabled, true));
            _observerStarted = true;
            _session.SendToObserver(Protocol.SnapshotPacket(_snapshot));
            _session.SendToObserver(Protocol.ChatHistoryPacket(_chatHistory.FindAll(e => !e.IsMoveLog)));
        }

        // ───────────────────────── Запуск партии ─────────────────────────

        private void OnStartLocal()
        {
            StartOfflineGame(new RoomSettings
            {
                RoomName = "Локальная партия",
                Password = string.Empty,
                TimerEnabled = false,
                TimerMinutes = 10,
                CatapultEnabled = false
            });
        }

        private void StartOfflineGame(RoomSettings settings)
        {
            if (_screen != AppScreen.Lobby && _screen != AppScreen.Login)
            {
                return;
            }
            if (settings == null) settings = new RoomSettings { RoomName = "Локальная партия", TimerMinutes = 10 };
            _localSettings = settings;
            StopNetworking();
            _isLocalMode = true;
            _isNetworkGame = false;
            _isHost = true;
            _isGuest = false;
            _isObserver = false;
            _localSide = 0;
            _whiteName = _nickname;
            _blackName = settings.BotEnabled ? BotPlayer.Nickname : "Игрок 2";
            _roomName = "Локальная партия";
            _timer.Configure(settings.TimerEnabled ? settings.TimerMinutes * 60000 : 0);
            _lastClockSampleAt = Time.unscaledTime;
            _lastClockBroadcastAt = Time.unscaledTime;
            _chatHistory.Clear();
            _chatMoveLogCount = 0;
            _hud.ClearChat();
            _lobby.Hide();
            _login.Hide();
            _board.ClearBoard();
            _input.ResetInput();
            _hud.ObserverMode = false;
            _hud.BotEnabled = settings.BotEnabled;
            _hud.Show(settings.BotEnabled ? "ЛОКАЛЬНАЯ ИГРА · БОТ" : "ЛОКАЛЬНАЯ ИГРА",
                _whiteName, _blackName, true, 0, true, false);
            _hud.SetRoomName(_roomName);
            _hud.UpdateTimers(_timer.WhiteMs / 1000.0, _timer.BlackMs / 1000.0, _timer.Enabled);
            _stage.ShowGame(false);
            _screen = AppScreen.Game;
            _engine = new GameEngine(GameEngine.StandardPlacement(), PlayerColor.White, 0, 0, settings.CatapultEnabled);
            _snapshot = null;
            _resultShown = false;
            _promotionRequestPending = false;
            PublishAuthoritativeSnapshot(true, -1);
        }
        private void StartHostGame()
        {
            if (_screen != AppScreen.Lobby || _session == null)
            {
                return;
            }
            bool botEnabled = _roomSettings != null && _roomSettings.BotEnabled;
            string guestNick = botEnabled
                ? BotPlayer.Nickname
                : (_session.RemoteNick ?? string.Empty);
            if (!botEnabled && string.IsNullOrEmpty(guestNick)) guestNick = "Гость";
            _lobbyNetState = LobbyNetworkState.Idle;
            _hostAuthPending = false;
            _observerStarted = false;
            if (_roomSettings == null || !_roomSettings.ObserverEnabled) StopDiscovery();
            _isNetworkGame = true;
            _isLocalMode = false;
            _isHost = true;
            _isGuest = false;
            _isObserver = false;
            _localSide = 0;
            _whiteName = _nickname;
            _blackName = guestNick;
            _roomName = _roomSettings != null ? _roomSettings.RoomName : "Комната";
            _timer.Configure(_roomSettings != null ? _roomSettings.TimerTotalMs : 0);
            _lastClockSampleAt = Time.unscaledTime;
            _lastClockBroadcastAt = Time.unscaledTime;
            _chatHistory.Clear();
            _chatMoveLogCount = 0;
            _lastShownScoreEvent = string.Empty;
            _hud.ClearChat();
            bool catapultEnabled = _roomSettings != null && _roomSettings.CatapultEnabled;
            _engine = new GameEngine(GameEngine.StandardPlacement(), PlayerColor.White, 0, 0, catapultEnabled);
            _snapshot = null;
            _resultShown = false;
            _promotionRequestPending = false;
            _lobby.Hide();
            _login.Hide();
            _board.ClearBoard();
            _input.ResetInput();
            _stage.ShowGame(false);
            _hud.ObserverMode = false;
            _hud.BotEnabled = botEnabled;
            _hud.Show(botEnabled ? "LAN · ХОЗЯИН · БОТ" : "LAN · ХОЗЯИН", _whiteName, _blackName, false, 0, true, false);
            _hud.SetRoomName(_roomName);
            _hud.UpdateTimers(_timer.WhiteMs / 1000.0, _timer.BlackMs / 1000.0, _timer.Enabled);
            _screen = AppScreen.Game;
            _session.Send(Protocol.StartPacket(_nickname, guestNick, PlayerColor.White, _roomName,
                _timer.TotalMs, _roomSettings != null && _roomSettings.HasPassword, catapultEnabled, botEnabled, false));
            PublishAuthoritativeSnapshot(true, -1);
            _session.Send(Protocol.ChatHistoryPacket(_chatHistory.FindAll(e => !e.IsMoveLog)));
            SendStartToObserverIfPossible();
        }
        private void EnterGuestGame(GameSnapshot snapshot)
        {
            if (string.IsNullOrEmpty(_pendingHostNick))
            {
                _pendingHostNick = _session != null && !string.IsNullOrEmpty(_session.RemoteNick)
                    ? _session.RemoteNick : "Хозяин";
                _pendingGuestNick = _nickname;
                _pendingHostSide = 0;
            }
            int hostSide = _pendingHostSide == 1 ? 1 : 0;
            bool observer = _pendingIsObserver;
            _localSide = observer ? hostSide : (hostSide == 0 ? 1 : 0);
            _whiteName = hostSide == 0 ? _pendingHostNick : _pendingGuestNick;
            _blackName = hostSide == 1 ? _pendingHostNick : _pendingGuestNick;
            _isNetworkGame = true;
            _isLocalMode = false;
            _isHost = false;
            _isGuest = !observer;
            _isObserver = observer;
            _lobbyNetState = LobbyNetworkState.Idle;
            StopDiscovery();
            _roomName = string.IsNullOrEmpty(_pendingRoomName) ? "Комната" : _pendingRoomName;
            _timer.Configure(_pendingTimerTotalMs);
            _lastClockSampleAt = Time.unscaledTime;
            _chatHistory.Clear();
            _chatMoveLogCount = 0;
            _lastShownScoreEvent = string.Empty;
            _hud.ClearChat();
            _engine = null;
            _snapshot = null;
            _resultShown = false;
            _promotionRequestPending = false;
            _lastGuestStepPieceId = -1;
            _lobby.Hide();
            _login.Hide();
            _board.ClearBoard();
            _input.ResetInput();
            _stage.ShowGame(_localSide == 1);
            _hud.ObserverMode = observer;
            _hud.BotEnabled = _pendingBotEnabled;
            _hud.Show(observer ? "LAN · НАБЛЮДАТЕЛЬ" : "LAN · ГОСТЬ", _whiteName, _blackName,
                false, _localSide, false, !observer);
            _hud.SetRoomName(_roomName);
            _hud.UpdateTimers(_timer.WhiteMs / 1000.0, _timer.BlackMs / 1000.0, _timer.Enabled);
            _screen = AppScreen.Game;
            ApplyGuestSnapshot(snapshot, true);
        }

        private void PublishAuthoritativeSnapshot(bool animateSpawn = false, int preserveId = -1)
        {
            if (_engine == null)
            {
                return;
            }
            GameSnapshot previous = _snapshot;
            _snapshot = GameSnapshot.FromEngine(_engine);
            _snapshot.TimerTotalMs = _timer.TotalMs;
            _snapshot.WhiteTimeMs = (long)Math.Max(0.0, _timer.WhiteMs);
            _snapshot.BlackTimeMs = (long)Math.Max(0.0, _timer.BlackMs);
            _board.ApplySnapshot(_snapshot, animateSpawn, preserveId);
            TryPlayCatapultShot(previous, _snapshot);
            _hud.UpdateHud(_snapshot, _isLocalMode, _localSide, _isHost);
            SyncMoveLogToChat(_snapshot);
            NotifyScoreEvent(_snapshot);
            if (_isNetworkGame && _isHost && _session != null)
            {
                _session.Send(Protocol.SnapshotPacket(_snapshot));
                if (_observerStarted && _session.HasObserver)
                    _session.SendToObserver(Protocol.SnapshotPacket(_snapshot));
            }
            if (_snapshot.Phase != GamePhase.Playing)
            {
                ShowResultFor(_snapshot);
            }
        }

        private void ApplyGuestSnapshot(GameSnapshot snap, bool initial = false)
        {
            if (snap == null) return;
            GameSnapshot previous = _snapshot;
            bool newGame = !initial && _snapshot != null
                           && _snapshot.Phase != GamePhase.Playing && snap.Phase == GamePhase.Playing;
            if (initial || newGame)
            {
                _lastShownScoreEvent = string.Empty;
                _board.ClearBoard();
                _hud.HideResult();
                _input.ResetInput();
                _resultShown = false;
            }
            _snapshot = snap;
            _timer.Configure(snap.TimerTotalMs);
            if (snap.TimerTotalMs > 0)
            {
                _timer.SetRemaining(snap.WhiteTimeMs, snap.BlackTimeMs);
            }
            _board.ApplySnapshot(snap, initial || newGame);
            TryPlayCatapultShot(previous, snap);
            _hud.UpdateHud(snap, _isLocalMode, _localSide, false);
            SyncMoveLogToChat(snap);
            NotifyScoreEvent(snap);
            _input.NotifyServerResponse();
            _promotionRequestPending = false;
            _lastGuestStepPieceId = -1;
            _lastGuestStepFrom = -1;
            _lastGuestStepTo = -1;
            if (snap.Phase != GamePhase.Playing)
            {
                ShowResultFor(snap);
            }
        }

        /// <summary>По разнице снимков запускает визуальную анимацию выстрела катапульты.</summary>
        private void TryPlayCatapultShot(GameSnapshot previous, GameSnapshot next)
        {
            if (previous == null || next == null || !previous.CatapultEnabled || !next.CatapultEnabled) return;
            for (int s = 0; s < 2; s++)
            {
                PlayerColor shooter = (PlayerColor)s;
                int oldCode = CatapultRules.LoadedCode(previous, shooter);
                if (oldCode == 0 || CatapultRules.LoadedCode(next, shooter) != 0) continue;
                if (previous.SideToMove != shooter || next.SideToMove == shooter) continue;
                if (next.LastFrom != -1 || next.LastTo < 0) continue;
                int projectileId = CatapultRules.LoadedId(previous, shooter);
                if (projectileId <= 0) continue;
                bool destroyed = next.PieceIds[next.LastTo] != projectileId;
                _board.PlayCatapultShot(oldCode, projectileId, next.LastTo, destroyed, shooter);
                break;
            }
        }

        /// <summary>Показывает всплывающее сообщение о новом начислении очков (один раз на событие).</summary>
        private void NotifyScoreEvent(GameSnapshot snap)
        {
            if (snap == null) return;
            if (string.IsNullOrEmpty(snap.LastScoreEvent) || snap.LastScoreEvent == _lastShownScoreEvent) return;
            _lastShownScoreEvent = snap.LastScoreEvent;
            _hud.ShowToast(snap.LastScoreEvent, false, 4.2f);
        }

        private void ShowResultFor(GameSnapshot s)
        {
            if (_resultShown) return;
            _resultShown = true;
            bool canRematch = !_isNetworkGame || _isHost;
            string winner = s.Winner == 1 ? _blackName : _whiteName;
            string loser = s.Winner == 1 ? _whiteName : _blackName;
            string title, subtitle, detail;
            bool danger = false;
            if (s.Phase == GamePhase.Checkmate)
            {
                title = "МАТ!";
                subtitle = "Счёт " + s.PointsWhite + " : " + s.PointsBlack;
                detail = "Король пал: мат приносит +1 очко стороне, у которой остался король. Побеждает первый, набравший 2 очка; при 1:1 — ничья.";
            }
            else if (s.Phase == GamePhase.Stalemate)
            {
                title = "НИЧЬЯ";
                subtitle = "Пат";
                detail = "У стороны нет законных ходов, но король не под шахом.";
            }
            else if (s.Phase == GamePhase.PointsWin)
            {
                title = "ПОБЕДА ПО ОЧКАМ";
                subtitle = "Счёт " + s.PointsWhite + " : " + s.PointsBlack + "  ·  Победа: " + winner;
                detail = string.IsNullOrEmpty(s.LastScoreEvent)
                    ? "Игрок первым набрал 2 очка."
                    : s.LastScoreEvent;
            }
            else if (s.Phase == GamePhase.PointsDraw)
            {
                title = "НИЧЬЯ 1 : 1";
                subtitle = "У обоих по 1 очку";
                detail = "Оба игрока набрали по 1 очку — партия окончена вничью.";
                if (!string.IsNullOrEmpty(s.LastScoreEvent))
                {
                    detail += "\n" + s.LastScoreEvent;
                }
            }
            else if (s.Phase == GamePhase.Timeout)
            {
                title = "ВРЕМЯ ВЫШЛО";
                subtitle = "Ничья по времени";
                detail = "У одного из игроков истекло время. По правилам истечение времени приносит ничью.";
                danger = false;
            }
            else
            {
                bool localWon = s.Winner == _localSide;
                title = localWon ? "ПОБЕДА" : "ПОРАЖЕНИЕ";
                subtitle = "Победа: " + winner;
                detail = "Потеря короля приносит сопернику +1 очко; побеждает первый, набравший 2 очка, при 1:1 — ничья.";
                danger = !localWon;
            }
            if (!canRematch)
            {
                detail += "\nХозяин стола может начать реванш.";
            }
            _hud.ShowResult(title, subtitle, detail, canRematch, OnRematch, OnLeaveToLobbyFromResult, danger);
        }

        private void OnRematch()
        {
            if (_screen != AppScreen.Game || (_isNetworkGame && !_isHost))
            {
                return;
            }
            RoomSettings activeSettings = _isLocalMode ? _localSettings : (_isNetworkGame && _isHost ? _roomSettings : null);
            bool catapultEnabled = activeSettings != null && activeSettings.CatapultEnabled;
            _engine = new GameEngine(GameEngine.StandardPlacement(), PlayerColor.White, 0, 0, catapultEnabled);
            _snapshot = null;
            _resultShown = false;
            _promotionRequestPending = false;
            _lastGuestStepPieceId = -1;
            if (_isLocalMode) _timer.Configure(activeSettings != null && activeSettings.TimerEnabled ? activeSettings.TimerMinutes * 60000 : 0);
            else _timer.Reset();
            _lastShownScoreEvent = string.Empty;
            _lastClockSampleAt = Time.unscaledTime;
            _lastClockBroadcastAt = Time.unscaledTime;
            _board.ClearBoard();
            _hud.HideResult();
            _input.ResetInput();
            ResetMoveLogFeed();
            PublishAuthoritativeSnapshot(true, -1);
        }

        private void OnLeaveToLobbyFromResult()
        {
            ReturnToLobbyFromGame(string.Empty, false, true);
            OnChangeNickFromLobby();
        }

        private void OnExitConfirmed()
        {
            if (_screen == AppScreen.Game)
            {
                OnLeaveToLobbyFromResult();
            }
        }

        private void ReturnToLobbyFromGame(string message, bool error, bool sendLeave)
        {
            if (sendLeave && _isNetworkGame && _session != null && _session.IsConnected)
            {
                _session.Send(Protocol.LeavePacket("Соперник вышел в лобби"));
            }
            StopNetworking();
            _engine = null;
            _snapshot = null;
            _hud.Hide();
            _board.ClearBoard();
            _input.ResetInput();
            _stage.ShowMenu();
            _stage.SnapCamera();
            _login.Hide();
            _screen = AppScreen.Lobby;
            _isLocalMode = true;
            _isHost = true;
            _isGuest = false;
            _isObserver = false;
            _lobby.Show(_nickname);
            _lobbyNetState = LobbyNetworkState.Idle;
            _lobby.SetNetworkState(LobbyNetworkState.Idle, string.Empty, string.Empty, "Отменить", message, error);
            StartLobbyDiscovery();
        }

        // ───────────────────────── Ввод: запросы к правилам/сети ─────────────────────────

        public InputState GetInputState()
        {
            var state = new InputState
            {
                CanAct = false,
                AwaitingPromotion = false,
                SelectedCell = -1,
                SelectedId = 0,
                Allowed = NoCells,
                CaptureAllowed = NoCells
            };
            if (_screen != AppScreen.Game || _snapshot == null || _hud == null || _hud.HasBlockingModal)
            {
                return state;
            }
            state.SelectedCell = _snapshot.SelectedIndex;
            state.SelectedId = _snapshot.SelectedIndex >= 0 && _snapshot.SelectedIndex < BoardGeometry.Size
                ? _snapshot.PieceIds[_snapshot.SelectedIndex] : 0;
            state.Allowed = _snapshot.Allowed ?? NoCells;
            state.CaptureAllowed = _snapshot.CaptureAllowed ?? NoCells;
            state.AwaitingPromotion = _snapshot.PromotionSquare >= 0;
            state.ShiftHeld = _hud != null && _hud.ShiftHeld;
            bool myTurn = !_isObserver && !IsBotSide(_snapshot.SideToMove)
                          && (_isLocalMode || _snapshot.SideToMove == (PlayerColor)_localSide);
            state.CatapultEnabled = _snapshot.CatapultEnabled;
            if (_snapshot.CatapultEnabled)
            {
                bool loadedForSide = CatapultRules.LoadedCode(_snapshot, _snapshot.SideToMove) != 0;
                state.CatapultAiming = myTurn && _snapshot.Phase == GamePhase.Playing && loadedForSide;
                PlayerColor controlled = _isLocalMode ? _snapshot.SideToMove : (PlayerColor)_localSide;
                state.CatapultSide = (int)controlled;
                state.CatapultCanLoadSelected = myTurn && CatapultRules.CanLoadFromSnapshot(_snapshot, controlled);
            }
            state.CanAct = myTurn && _snapshot.Phase == GamePhase.Playing && !state.AwaitingPromotion;
            if (state.CatapultAiming)
            {
                state.CanAct = false; // пока катапульта заряжена, обычные ходы недоступны — только выстрел
            }
            // Пока гость ждёт подтверждения превращения, повторные нажатия не нужны.
            if (_promotionRequestPending && _snapshot.PromotionSquare >= 0)
            {
                state.CanAct = false;
            }
            // Пока игрок печатает в чате, WASD не двигает фигуру.
            if (_hud.IsChatInputFocused)
            {
                state.CanAct = false;
            }
            return state;
        }

        /// <summary>Есть ли на клетке фигура или шашка (по последнему подтверждённому снимку).</summary>
        public bool HasPieceAt(int cell)
        {
            return _snapshot != null && BoardGeometry.InBounds(cell) && _snapshot.PieceCodes[cell] != 0;
        }

        public void RequestSelect(int cell)
        {
            if (_screen == AppScreen.Game) UpdateClocks();
            if (_screen != AppScreen.Game || _snapshot == null || _snapshot.Phase != GamePhase.Playing
                || _snapshot.PromotionSquare >= 0)
            {
                return;
            }
            if (_hud.HasBlockingModal)
            {
                return;
            }
            // Клик по пустой клетке игнорируется — ни выбора, ни сообщения, ни сетевого запроса.
            if (!BoardGeometry.InBounds(cell) || _snapshot.PieceCodes[cell] == 0)
            {
                return;
            }
            if (AppliesLocally)
            {
                if (!(_isLocalMode || _engine.SideToMove == (PlayerColor)_localSide))
                {
                    _hud.ShowToast("Сейчас ход соперника.", true);
                    return;
                }
                if (_engine.Select(cell))
                {
                    PublishAuthoritativeSnapshot(false, -1);
                }
                else
                {
                    ExplainSelectFailure(cell);
                }
            }
            else
            {
                if (_session == null) return;
                _session.Send(Protocol.SelectPacket(cell));
            }
        }

        private void ExplainSelectFailure(int cell)
        {
            Piece? piece = _engine.GetPiece(cell);
            if (!piece.HasValue || piece.Value.Owner != _engine.SideToMove)
            {
                _hud.ShowToast("Выберите свою фигуру или шашку.", true, 1.8f);
            }
            else
            {
                _hud.ShowToast(piece.Value.IsChecker
                    ? "Эта шашка сейчас не может ходить: её ходы и взятия заблокированы."
                    : "Эта фигура сейчас не может ходить: её ходы заблокированы.", true, 2.6f);
            }
        }

        public bool RequestStep(int from, int to, int pieceId)
        {
            if (_screen == AppScreen.Game) UpdateClocks();
            if (_screen != AppScreen.Game || _snapshot == null || _hud.HasBlockingModal)
            {
                return false;
            }
            if (AppliesLocally)
            {
                if (_engine == null)
                {
                    return false;
                }
                if (!(_isLocalMode || _engine.SideToMove == (PlayerColor)_localSide))
                {
                    _hud.ShowToast("Сейчас ход соперника.", true);
                    return false;
                }
                StepResult result = _engine.TryStep(from, to);
                if (result == StepResult.Invalid)
                {
                    _hud.ShowToast("Так ходить нельзя.", true);
                    return false;
                }
                PublishAuthoritativeSnapshot(false, pieceId);
                return true;
            }
            if (_session == null)
            {
                return false;
            }
            bool sent = _session.Send(Protocol.StepPacket(from, to));
            if (sent)
            {
                _lastGuestStepFrom = from;
                _lastGuestStepTo = to;
                _lastGuestStepPieceId = pieceId;
            }
            return sent;
        }

        public void RequestPromote(PieceType choice)
        {
            if (_screen == AppScreen.Game) UpdateClocks();
            if (_screen != AppScreen.Game || _snapshot == null || _snapshot.PromotionSquare < 0)
            {
                return;
            }
            if (_promotionRequestPending && !AppliesLocally)
            {
                return;
            }
            if (AppliesLocally)
            {
                if (_engine == null || !_engine.Promote(choice))
                {
                    _hud.ShowToast("Превращение сейчас недоступно.", true);
                    return;
                }
                PublishAuthoritativeSnapshot(false, -1);
            }
            else if (_session != null)
            {
                _promotionRequestPending = true;
                _session.Send(Protocol.PromotePacket(choice));
            }
        }

        /// <summary>Заряжание выбранной шашки в катапульту (индексация: решение по снимку).</summary>
        public bool RequestCatapultLoad(int selectedCell)
        {
            if (_screen != AppScreen.Game || _snapshot == null || _hud.HasBlockingModal
                || !_snapshot.CatapultEnabled || _snapshot.Phase != GamePhase.Playing) return false;
            if (AppliesLocally)
            {
                if (_engine == null || !(_isLocalMode || _engine.SideToMove == (PlayerColor)_localSide)) return false;
                if (!_engine.LoadCatapult(selectedCell)) return false;
                PublishAuthoritativeSnapshot(false, -1);
                return true;
            }
            return _session != null && _session.Send(Protocol.CatapultLoadPacket(selectedCell));
        }

        /// <summary>Выстрел кликом по клетке-цели; цель проверяется общей геометрией CatapultRules.</summary>
        public bool RequestCatapultFire(int aimedCell)
        {
            if (_screen != AppScreen.Game || _snapshot == null || _hud.HasBlockingModal
                || !_snapshot.CatapultEnabled || _snapshot.Phase != GamePhase.Playing) return false;
            if (AppliesLocally)
            {
                if (_engine == null || !(_isLocalMode || _engine.SideToMove == (PlayerColor)_localSide)) return false;
                StepResult result = _engine.FireCatapult(aimedCell);
                if (result == StepResult.Invalid)
                {
                    _hud.ShowToast("Выстрел недоступен: цель вне поля или вне дальности 8 клеток.", true, 2.2f);
                    return false;
                }
                PublishAuthoritativeSnapshot(false, -1);
                return true;
            }
            return _session != null && _session.Send(Protocol.CatapultFirePacket(aimedCell));
        }

        public bool TryResolveCatapultTarget(int aimedCell, out int landingCell)
        {
            landingCell = -1;
            if (_snapshot == null || !_snapshot.CatapultEnabled) return false;
            return CatapultRules.TryResolveLanding(_snapshot.PieceCodes, _snapshot.SideToMove, aimedCell, out landingCell);
        }

        public void SendDrag(int pieceId, Vector3 worldPosition)
        {
            if (!_isNetworkGame || _session == null || _screen != AppScreen.Game || pieceId <= 0)
            {
                return;
            }
            _session.Send(Protocol.DragPacket(pieceId, worldPosition.x, worldPosition.z));
        }

        // ───────────────────────── Сетевые события ─────────────────────────

        private void Update()
        {
            if (_settingsScreen != null) _settingsScreen.Tick();
            if (Screen.width != _lastCanvasWidth || Screen.height != _lastCanvasHeight)
            {
                ApplyCanvasScale();
            }
            if (_screen == AppScreen.Lobby && _lobbyNetState == LobbyNetworkState.Idle
                && _discovery != null && Time.unscaledTime >= _nextDiscoveryRefresh)
            {
                _nextDiscoveryRefresh = Time.unscaledTime + 0.25f;
                _lobby.SetDiscoveredHosts(_discovery.GetHosts());
            }

            if (_screen == AppScreen.Game && _snapshot != null)
            {
                UpdateClocks();
                _hud.UpdateTimers(_timer.WhiteMs / 1000.0, _timer.BlackMs / 1000.0, _timer.Enabled);
                UpdateBot();
            }

            LanSession session = _session;
            if (session == null) return;
            NetEvent ev;
            int guard = 0;
            while (guard++ < 96 && session.TryPoll(out ev))
            {
                HandleSessionEvent(ev);
                if (_session != session) break;
            }
        }

        private bool BotEnabledForCurrentGame
        {
            get
            {
                if (_isLocalMode) return _localSettings != null && _localSettings.BotEnabled;
                return _isNetworkGame && _isHost && _roomSettings != null && _roomSettings.BotEnabled;
            }
        }

        private bool IsBotSide(PlayerColor side)
        {
            return side == PlayerColor.Black && BotEnabledForCurrentGame;
        }

        /// <summary>Планирует и выполняет ход компьютера (чёрные) в оффлайн- и LAN-играх.</summary>
        private void UpdateBot()
        {
            if (_screen != AppScreen.Game || _engine == null || _snapshot == null || _isObserver
                || !BotEnabledForCurrentGame || _snapshot.Phase != GamePhase.Playing
                || _snapshot.SideToMove != PlayerColor.Black)
            {
                _botMoveAt = -1f;
                return;
            }
            if (_hud != null && _hud.HasBlockingModal) return;
            if (_botMoveAt < 0f)
            {
                _botMoveAt = Time.unscaledTime + 0.65f;
                return;
            }
            if (Time.unscaledTime < _botMoveAt) return;
            _botMoveAt = -1f;
            if (BotPlayer.TryPlayTurn(_engine))
            {
                PublishAuthoritativeSnapshot(false, -1);
            }
        }

        private void HandleSessionEvent(NetEvent ev)
        {
            if (ev == null) return;
            switch (ev.Kind)
            {
                case NetEventKind.Listening:
                    break;
                case NetEventKind.Connected:
                    if (_isHost && _screen == AppScreen.Lobby && _lobbyNetState == LobbyNetworkState.Hosting)
                    {
                        OnHostPeerConnected();
                    }
                    else if (!_isHost && _screen == AppScreen.Lobby && _lobbyNetState == LobbyNetworkState.Connecting)
                    {
                        _lobby.SetNetworkState(LobbyNetworkState.Connecting,
                            "Соединение установлено",
                            "Ожидаем начала партии от хозяина стола…",
                            "Отменить подключение", "Соединение установлено. Ожидание старта…", false);
                    }
                    break;
                case NetEventKind.Packet:
                    if (ev.Packet == null) break;
                    if (_isHost) HandleHostPacket(ev.Packet);
                    else if (_isGuest || _isObserver) HandleGuestPacket(ev.Packet);
                    break;
                case NetEventKind.ObserverConnected:
                    if (_isHost) OnHostObserverConnected();
                    break;
                case NetEventKind.ObserverPacket:
                    if (_isHost && ev.Packet != null) HandleHostObserverPacket(ev.Packet);
                    break;
                case NetEventKind.ObserverDisconnected:
                    _observerAuthPending = false;
                    _observerAuthAttempts = 0;
                    _observerStarted = false;
                    break;
                case NetEventKind.Error:
                    HandleNetworkLoss(string.IsNullOrEmpty(ev.Message) ? "Сетевая ошибка." : ev.Message, true);
                    break;
                case NetEventKind.Disconnected:
                    HandleNetworkLoss(string.IsNullOrEmpty(ev.Message) ? "Соединение потеряно." : ev.Message, true);
                    break;
            }
        }

        private void HandleHostPacket(NetPacket packet)
        {
            if (packet.Type == Protocol.AuthAnswer)
            {
                HandleHostAuthAnswer(packet);
                return;
            }
            if (packet.Type == Protocol.Leave && _screen == AppScreen.Lobby && _lobbyNetState == LobbyNetworkState.Hosting)
            {
                HandleNetworkLoss("Гость отменил подключение. Комната закрыта.", false);
                return;
            }
            if (_screen != AppScreen.Game || _engine == null || !_isHost)
            {
                return;
            }
            // Гость мог прислать ход одновременно с истечением времени: сначала фиксируем таймаут.
            UpdateClocks();
            switch (packet.Type)
            {
                case Protocol.Select:
                {
                    if (_engine.SideToMove == (PlayerColor)_localSide)
                    {
                        SendError("Сейчас не ваш ход.");
                        return;
                    }
                    int cell = packet.GetInt(0, -1);
                    if (_engine.Select(cell))
                    {
                        PublishAuthoritativeSnapshot(false, -1);
                    }
                    else
                    {
                        SendError(RemoteSelectError(cell));
                    }
                    break;
                }
                case Protocol.Step:
                {
                    if (_engine.SideToMove == (PlayerColor)_localSide)
                    {
                        SendError("Сейчас не ваш ход.");
                        return;
                    }
                    int from = packet.GetInt(0, -1);
                    int to = packet.GetInt(1, -1);
                    int pieceId = _snapshot != null && BoardGeometry.InBounds(from) ? _snapshot.PieceIds[from] : -1;
                    StepResult result = _engine.TryStep(from, to);
                    if (result == StepResult.Invalid)
                    {
                        SendError("Так ходить нельзя. Фигура возвращена.");
                        return;
                    }
                    PublishAuthoritativeSnapshot(false, pieceId);
                    break;
                }
                case Protocol.Promote:
                {
                    if (_engine.SideToMove == (PlayerColor)_localSide)
                    {
                        SendError("Сейчас не ваш ход.");
                        return;
                    }
                    int raw = packet.GetInt(0, -1);
                    if (raw < 0 || raw > 8 || !_engine.Promote((PieceType)raw))
                    {
                        SendError("Превращение сейчас недоступно.");
                        return;
                    }
                    PublishAuthoritativeSnapshot(false, -1);
                    break;
                }
                case Protocol.Drag:
                {
                    int id = packet.GetInt(0, -1);
                    float x = packet.GetFloat(1, float.NaN);
                    float z = packet.GetFloat(2, float.NaN);
                    if (id > 0 && !float.IsNaN(x) && !float.IsNaN(z)
                        && Mathf.Abs(x) < 7f && Mathf.Abs(z) < 7f)
                    {
                        _board.SetRemoteDragPosition(id, new Vector3(x, 0f, z));
                    }
                    break;
                }
                case Protocol.CatapultLoad:
                {
                    if (_engine.SideToMove == (PlayerColor)_localSide)
                    {
                        SendError("Сейчас не ваш ход.");
                        return;
                    }
                    int cell = packet.GetInt(0, -1);
                    if (!_engine.LoadCatapult(cell))
                    {
                        SendError("Эту шашку нельзя зарядить в катапульту.");
                        return;
                    }
                    PublishAuthoritativeSnapshot(false, -1);
                    break;
                }
                case Protocol.CatapultFire:
                {
                    if (_engine.SideToMove == (PlayerColor)_localSide)
                    {
                        SendError("Сейчас не ваш ход.");
                        return;
                    }
                    int aimedCell = packet.GetInt(0, -1);
                    if (_engine.FireCatapult(aimedCell) == StepResult.Invalid)
                    {
                        SendError("Выстрел недоступен: цель вне поля или вне дальности.");
                        return;
                    }
                    PublishAuthoritativeSnapshot(false, -1);
                    break;
                }
                case Protocol.ChatSend:
                    PublishHostChat(_blackName, packet.Get(0));
                    break;
                case Protocol.Leave:
                    HandleRemoteLeave("Соперник вышел в лобби. Партия завершена.");
                    break;
                case Protocol.Ping:
                    _session?.Send(new NetPacket(Protocol.Pong));
                    break;
            }
        }

        private string RemoteSelectError(int cell)
        {
            Piece? piece = _engine.GetPiece(cell);
            if (!piece.HasValue || piece.Value.Owner != _engine.SideToMove)
            {
                return "Выберите свою фигуру или шашку.";
            }
            return piece.Value.IsChecker
                ? "Эта шашка сейчас не может ходить: её ходы и взятия заблокированы."
                : "Эта фигура сейчас не может ходить: её ходы заблокированы.";
        }

        private void HandleGuestPacket(NetPacket packet)
        {
            switch (packet.Type)
            {
                case Protocol.AuthRequired:
                {
                    if (_screen != AppScreen.Lobby) break;
                    string roomName, error;
                    if (!RoomRules.TryNormalizeRoomName(packet.Get(0), out roomName, out error))
                    {
                        roomName = "Комната";
                    }
                    _pendingRoomName = roomName;
                    _lobby.ShowPasswordPrompt(roomName, string.Empty);
                    break;
                }
                case Protocol.AuthFail:
                {
                    if (_screen != AppScreen.Lobby) break;
                    string message = packet.Get(0);
                    _lobby.ShowPasswordPrompt(_pendingRoomName,
                        string.IsNullOrEmpty(message) ? "Неверный пароль комнаты." : message);
                    break;
                }
                case Protocol.Start:
                {
                    Protocol.StartInfo info = Protocol.ParseStart(packet);
                    if (info == null) break;
                    _pendingHostNick = info.HostNick;
                    _pendingGuestNick = info.GuestNick;
                    _pendingHostSide = info.HostSide;
                    _pendingRoomName = info.RoomName;
                    _pendingTimerTotalMs = info.TimerTotalMs;
                    _pendingIsObserver = info.IsObserver;
                    _pendingBotEnabled = info.BotEnabled;
                    break;
                }
                case Protocol.Snapshot:
                {
                    GameSnapshot snap = Protocol.ParseSnapshot(packet);
                    if (snap == null) break;
                    if (_screen != AppScreen.Game)
                    {
                        EnterGuestGame(snap);
                    }
                    else
                    {
                        ApplyGuestSnapshot(snap, false);
                    }
                    break;
                }
                case Protocol.Error:
                {
                    string message = packet.Get(0);
                    if (_screen == AppScreen.Game)
                    {
                        _hud.ShowToast(string.IsNullOrEmpty(message) ? "Хост отклонил действие." : message, true, 2.6f);
                        if (_lastGuestStepPieceId > 0)
                        {
                            _input.NotifyStepRejected(_lastGuestStepPieceId, _lastGuestStepTo);
                            _lastGuestStepPieceId = -1;
                        }
                        else
                        {
                            _input.NotifyServerResponse();
                        }
                        _promotionRequestPending = false;
                    }
                    break;
                }
                case Protocol.Leave:
                    HandleRemoteLeave("Хост вышел в лобби. Партия завершена.");
                    break;
                case Protocol.Clock:
                {
                    if (_screen != AppScreen.Game) break;
                    long whiteMs = packet.GetLong(0, -1);
                    long blackMs = packet.GetLong(1, -1);
                    if (whiteMs >= 0 && blackMs >= 0)
                    {
                        _timer.SetRemaining(whiteMs, blackMs);
                    }
                    break;
                }
                case Protocol.ChatMsg:
                {
                    if (_screen != AppScreen.Game) break;
                    ChatEntry entry = Protocol.ParseChatMessage(packet);
                    if (entry != null) AddChatEntry(entry);
                    break;
                }
                case Protocol.ChatHistory:
                {
                    if (_screen != AppScreen.Game) break;
                    List<ChatEntry> history = Protocol.ParseChatHistory(packet);
                    if (history != null)
                    {
                        _chatHistory.Clear();
                        _chatHistory.AddRange(history);
                        if (_chatHistory.Count > ChatRules.MaxHistory)
                        {
                            _chatHistory.RemoveRange(0, _chatHistory.Count - ChatRules.MaxHistory);
                        }
                        _hud.SetChatHistory(_chatHistory);
                        // После замены сетевой истории заново подмешиваем журнал ходов.
                        _chatMoveLogCount = 0;
                        SyncMoveLogToChat(_snapshot);
                    }
                    break;
                }
                case Protocol.Drag:
                {
                    if (_screen != AppScreen.Game) break;
                    int id = packet.GetInt(0, -1);
                    float x = packet.GetFloat(1, float.NaN);
                    float z = packet.GetFloat(2, float.NaN);
                    if (id > 0 && !float.IsNaN(x) && !float.IsNaN(z)
                        && Mathf.Abs(x) < 5f && Mathf.Abs(z) < 7f)
                    {
                        _board.SetRemoteDragPosition(id, new Vector3(x, 0f, z));
                    }
                    break;
                }
                case Protocol.Ping:
                    _session?.Send(new NetPacket(Protocol.Pong));
                    break;
            }
        }

        // ───────────────────────── Таймер комнаты ─────────────────────────

        /// <summary>
        /// Часы идут только у стороны, которая должна ходить. На хосте время авторитетно:
        /// при нуле вызывается ничья по времени. Гость лишь плавно показывает остаток,
        /// а окончательное состояние получает снимком от хоста.
        /// </summary>
        private void UpdateClocks()
        {
            if (_snapshot == null || !_timer.Enabled) return;
            float now = Time.unscaledTime;
            double delta = now - _lastClockSampleAt;
            _lastClockSampleAt = now;
            if (delta <= 0.0) return;
            if (delta > 1.0) delta = 1.0;
            if (_snapshot.Phase != GamePhase.Playing) return;

            if (_isLocalMode || (_isNetworkGame && _isHost))
            {
                PlayerColor? loser = _timer.Tick(_snapshot.SideToMove, delta * 1000.0);
                if (loser.HasValue)
                {
                    if (_engine != null && _engine.FinishByTimeout(loser.Value))
                    {
                        PublishAuthoritativeSnapshot(false, -1);
                    }
                    return;
                }
                if (_session != null && now - _lastClockBroadcastAt >= 0.25f)
                {
                    _lastClockBroadcastAt = now;
                    NetPacket clock = Protocol.ClockPacket((long)Math.Max(0.0, _timer.WhiteMs),
                        (long)Math.Max(0.0, _timer.BlackMs));
                    _session.Send(clock);
                    if (_observerStarted && _session.HasObserver) _session.SendToObserver(clock);
                }
            }
            else if (_isNetworkGame && (_isGuest || _isObserver))
            {
                // Только отображение; просрочку зафиксирует хост и пришлёт снимок с результатом.
                _timer.Tick(_snapshot.SideToMove, delta * 1000.0);
            }
        }

        // ───────────────────────── Чат комнаты ─────────────────────────

        /// <summary>Вызывается из HUD при отправке сообщения (Enter или кнопка).</summary>
        public void OnChatSubmitted(string rawText)
        {
            if (_screen != AppScreen.Game) return;
            string text, error;
            if (!ChatRules.TryNormalize(rawText, out text, out error))
            {
                if (!string.IsNullOrWhiteSpace(rawText)) _hud.ShowToast(error, true, 1.8f);
                return;
            }
            if (!_isNetworkGame)
            {
                string sender = _snapshot != null && _snapshot.SideToMove == PlayerColor.Black ? _blackName : _whiteName;
                AddChatEntry(new ChatEntry(sender, text, DateTime.UtcNow.Ticks));
            }
            else if (_isHost)
            {
                PublishHostChat(_whiteName, text);
            }
            else
            {
                _session?.Send(Protocol.ChatSendPacket(text));
            }
        }

        private void AddChatEntry(ChatEntry entry)
        {
            if (entry == null) return;
            _chatHistory.Add(entry);
            if (_chatHistory.Count > ChatRules.MaxHistory)
            {
                _chatHistory.RemoveAt(0);
            }
            _hud.AddChatMessage(entry);
        }

        /// <summary>Убирает из ленты чата записи журнала ходов предыдущей партии.</summary>
        private void ResetMoveLogFeed()
        {
            _chatMoveLogCount = 0;
            _chatHistory.RemoveAll(e => e.IsMoveLog);
            if (_hud != null) _hud.SetChatHistory(_chatHistory);
        }

        /// <summary>Добавляет в чат-ленту новые ходы из журнала подтверждённого снимка.</summary>
        private void SyncMoveLogToChat(GameSnapshot snap)
        {
            if (snap == null) return;
            string[] log = snap.Log ?? new string[0];
            if (log.Length < _chatMoveLogCount) _chatMoveLogCount = 0;
            if (log.Length == _chatMoveLogCount) return;
            for (int i = _chatMoveLogCount; i < log.Length; i++)
            {
                var entry = new ChatEntry("ХОДЫ", (i + 1).ToString() + ". " + (log[i] ?? string.Empty), 0)
                {
                    IsMoveLog = true
                };
                AddChatEntry(entry);
            }
            _chatMoveLogCount = log.Length;
        }

        /// <summary>Хост — единственный источник истории чата: добавляет запись и рассылает её гостю.</summary>
        private void PublishHostChat(string sender, string rawText)
        {
            string text, error;
            if (!ChatRules.TryNormalize(rawText, out text, out error)) return;
            var entry = new ChatEntry(sender ?? "Игрок", text, DateTime.UtcNow.Ticks);
            AddChatEntry(entry);
            if (_isNetworkGame && _session != null)
            {
                _session.Send(Protocol.ChatMessagePacket(entry));
                if (_observerStarted && _session.HasObserver)
                    _session.SendToObserver(Protocol.ChatMessagePacket(entry));
            }
        }

        private void SendError(string message)
        {
            _session?.Send(Protocol.ErrorPacket(message));
        }

        private void HandleRemoteLeave(string message)
        {
            if (_screen == AppScreen.Game)
            {
                LanSession session = _session;
                _session = null;
                if (session != null)
                {
                    try { session.Close(); } catch { }
                    try { session.Dispose(); } catch { }
                }
                StopDiscovery();
                _lobbyNetState = LobbyNetworkState.Idle;
                _isNetworkGame = false;
                _isHost = false;
                _isGuest = false;
                _isObserver = false;
                _engine = null;
                _snapshot = null;
                _hud.Hide();
                _board.ClearBoard();
                _input.ResetInput();
                _stage.ShowMenu();
                _stage.SnapCamera();
                _login.Hide();
                _screen = AppScreen.Lobby;
                _isLocalMode = true;
                _isHost = true;
                _isGuest = false;
                _isObserver = false;
                _lobby.Show(_nickname);
                _lobby.SetNetworkState(LobbyNetworkState.Idle, string.Empty, string.Empty, "Отменить", message, false);
                StartLobbyDiscovery();
            }
            else
            {
                HandleNetworkLoss(message, false);
            }
        }

        private void HandleNetworkLoss(string message, bool error)
        {
            StopNetworking();
            _engine = null;
            _snapshot = null;
            _hud.Hide();
            _board.ClearBoard();
            _input.ResetInput();
            _stage.ShowMenu();
            _stage.SnapCamera();
            _login.Hide();
            _screen = AppScreen.Lobby;
            _isLocalMode = true;
            _isHost = true;
            _isGuest = false;
            _isObserver = false;
            _lobby.Show(_nickname);
            _lobbyNetState = LobbyNetworkState.Idle;
            _lobby.SetNetworkState(LobbyNetworkState.Idle, string.Empty, string.Empty, "Отменить", message, error);
            StartLobbyDiscovery();
        }

        // ───────────────────────── Завершение работы ─────────────────────────

        private void OnApplicationQuit()
        {
            if (_session != null && _session.IsConnected)
            {
                try { _session.Send(Protocol.LeavePacket("Игра закрыта")); } catch { }
            }
            StopDiscovery();
            if (_session != null)
            {
                try { _session.Close(); } catch { }
                try { _session.Dispose(); } catch { }
                _session = null;
            }
        }

        private void OnDestroy()
        {
            StopDiscovery();
            ReleaseAndroidMulticastLock();
            if (_session != null)
            {
                try { _session.Close(); } catch { }
                try { _session.Dispose(); } catch { }
                _session = null;
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus && Application.platform == RuntimePlatform.Android)
            {
                ApplyDisplayMode();
            }
        }
    }
}
