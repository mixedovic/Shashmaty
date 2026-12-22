using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Shashmaty.Core;
using Shashmaty.Net;

namespace Shashmaty.Desktop
{
    public enum LobbyNetworkState
    {
        Idle,
        Hosting,
        Connecting
    }

    /// <summary>
    /// Автономный Windows-клиент шашмат (WPF). Использует то же ядро правил и LAN-протокол,
    /// что и Unity-версия: хост авторитетен, гость отображает подтверждённые снимки.
    /// </summary>
    public partial class MainWindow : Window
    {
        private static bool _smokeClaimed;
        private enum Screen { Login, Lobby, Game }
        private const float MoveSpeed = 4.4f;
        private const float SnapRadius = 0.29f;
        private const float CatapultSnapRadius = 0.55f;

        private Screen _screen = Screen.Login;
        private readonly Stopwatch _clock = new Stopwatch();
        private double _lastTickTime;
        private DispatcherTimer _uiTimer;

        private string _nickname = string.Empty;
        private string _whiteName = "Светлые";
        private string _blackName = "Тёмные";
        private string _modeLabel = "ЛОКАЛЬНАЯ ИГРА";

        private GameEngine _engine;
        private GameSnapshot _snapshot;
        private bool _isLocalMode = true;
        private bool _isNetworkGame;
        private bool _isHost = true;
        private bool _isGuest;
        private bool _isObserver;
        private bool _pendingIsObserver;
        private bool _observerAuthPending;
        private int _observerAuthAttempts;
        private DateTime _botMoveAtUtc = DateTime.MinValue;
        private int _localSide;
        private bool _resultShown;
        private bool _promotionRequestPending;

        private LanSession _session;
        private LanDiscovery _discovery;
        private LobbyNetworkState _lobbyState = LobbyNetworkState.Idle;
        private DateTime _nextDiscoveryRefresh = DateTime.MinValue;
        private string _pendingHostNick;
        private string _pendingGuestNick;
        private int _pendingHostSide;
        private string _pendingRoomName = "Комната";
        private int _pendingTimerTotalMs;

        // Комната, пароль, таймер и чат.
        private RoomSettings _roomSettings;
        private string _roomName = "Комната";
        private RoomSettings _localSettings;
        private bool _hostAuthPending;
        private int _authAttempts;
        private readonly GameTimer _timer = new GameTimer();
        private DateTime _lastClockBroadcastUtc = DateTime.MinValue;
        private readonly List<ChatEntry> _chatHistory = new List<ChatEntry>();
        private int _chatMoveLogCount;
        private string _lastShownScoreEvent = string.Empty;

        private readonly HashSet<Key> _held = new HashSet<Key>();
        private readonly Dictionary<int, Point> _remoteTargets = new Dictionary<int, Point>();
        private bool _hasDrag;
        private int _dragId;
        private double _dragX;
        private double _dragZ;
        private int _stepOrigin = -1;
        private DateTime _inputCooldownUntil = DateTime.MinValue;
        private DateTime _clickCooldownUntil = DateTime.MinValue;
        private DateTime _lastDragSentAt = DateTime.MinValue;
        private bool _waitingForServer;
        private DateTime _waitingSince;
        private int _lastGuestStepFrom = -1;
        private int _lastGuestStepTo = -1;
        private int _lastGuestStepPieceId = -1;

        public MainWindow()
        {
            Title = "Шашматы";
            Width = 1600;
            Height = 900;
            MinWidth = 1280;
            MinHeight = 720;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Ui.Solid("#050913");
            FontFamily = Ui.AppFont;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            LoadDesktopSettings();
            _clock.Start();
            BuildUi();
            _board.SetDefaultZoomPercent(_scalePercent);
            ApplyInterfaceScale();
            SizeChanged += (s, e) => ApplyInterfaceScale();
            Loaded += (s, e) => ApplyInterfaceScale();
            _board.CellClicked += OnBoardCellClicked;
            _board.MouseMove += OnBoardMouseMove;
            _board.MouseLeave += OnBoardMouseLeave;
            _board.MouseWheel += OnBoardMouseWheel;
            PreviewKeyDown += OnPreviewKeyDown;
            PreviewKeyUp += OnPreviewKeyUp;
            Deactivated += (s, e) => _held.Clear();
            Closing += (s, e) => OnClosingCleanup();
            _lobbyIpBox.KeyDown += (s, e) => { if (e.Key == Key.Enter) JoinClicked(); };
            _lobbyPortBox.KeyDown += (s, e) => { if (e.Key == Key.Enter) JoinClicked(); };

            _nickname = LoadNickname();
            _uiTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(15) };
            _uiTimer.Tick += (s, e) => Tick();
            _lastTickTime = _clock.Elapsed.TotalSeconds;
            _uiTimer.Start();
            ShowLogin();
            Loaded += async (s, e) =>
            {
                string[] args = Environment.GetCommandLineArgs();
                int idx = Array.IndexOf(args, "--smoke");
                if (idx >= 0 && idx + 1 < args.Length && !_smokeClaimed)
                {
                    _smokeClaimed = true;
                    await RunSmokeAsync(args[idx + 1]);
                }
            };
        }

        // ───────────────────────── Экраны входа и лобби ─────────────────────────

        private void ShowLogin()
        {
            StopNetworking();
            StopDiscovery();
            HideAllModals();
            CloseCreateRoomForm();
            HideLobbyPasswordPrompt();
            _gameRoot.Visibility = Visibility.Collapsed;
            _lobbyRoot.Visibility = Visibility.Collapsed;
            _loginRoot.Visibility = Visibility.Visible;
            _screen = Screen.Login;
            _engine = null;
            _snapshot = null;
            _previewBoard.SetPreview(GameSnapshot.FromEngine(new GameEngine()));
            if (_settingsOverlay != null) _settingsOverlay.Visibility = Visibility.Collapsed;
            if (_helpOverlay != null) _helpOverlay.Visibility = Visibility.Collapsed;
            _settingsRebindIndex = -1;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_screen == Screen.Login) _board.Focus();
            }), DispatcherPriority.Input);
        }

        private void SubmitLogin()
        {
            string nick, error;
            if (!NicknameRules.TryNormalize(_nickBox.Text, out nick, out error))
            {
                _nickError.Text = error;
                return;
            }
            _nickname = nick;
            SaveNickname(nick);
            ShowLobby(string.Empty, false);
        }

        private static string NickFile
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Shashmaty");
                return Path.Combine(dir, "nickname.txt");
            }
        }

        private static string LoadNickname()
        {
            try
            {
                string path = NickFile;
                if (File.Exists(path))
                {
                    string nick, error;
                    string saved = File.ReadAllText(path).Trim();
                    if (NicknameRules.TryNormalize(saved, out nick, out error)) return nick;
                }
            }
            catch
            {
                // Сохранённый ник — только удобство.
            }
            return "Игрок";
        }

        private static void SaveNickname(string nick)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(NickFile));
                File.WriteAllText(NickFile, nick ?? string.Empty);
            }
            catch
            {
                // Ник не критичен для работы партии.
            }
        }

        private void ShowLobby(string message, bool error)
        {
            StopNetworking();
            StopDiscovery();
            HideAllModals();
            _gameRoot.Visibility = Visibility.Collapsed;
            _loginRoot.Visibility = Visibility.Collapsed;
            _lobbyRoot.Visibility = Visibility.Visible;
            _screen = Screen.Lobby;
            _engine = null;
            _snapshot = null;
            _hasDrag = false;
            _waitingForServer = false;
            _isLocalMode = true;
            _isHost = false;
            _isGuest = false;
            _isObserver = false;
            _pendingIsObserver = false;
            _resultShown = false;
            _lobbyUserText.Text = "Вы: " + _nickname;
            _lobbyState = LobbyNetworkState.Idle;
            SetLobbyNetworkState(LobbyNetworkState.Idle, string.Empty, string.Empty, "Отменить", message, error);
            _lobbyIpBox.Text = string.Empty;
            _lobbyPortBox.Text = LanSession.DefaultPort.ToString();
            StartLobbyDiscovery();
        }

        private void ChangeNickFromLobby()
        {
            StopNetworking();
            StopDiscovery();
            ShowLogin();
        }

        private void StartLobbyDiscovery()
        {
            StopDiscovery();
            try
            {
                _discovery = LanDiscovery.StartListening();
                _lobbyDiscoverEmpty.Text = "Ищем комнаты…";
            }
            catch (Exception ex)
            {
                _discovery = null;
                _lobbyDiscoverEmpty.Text = "Автопоиск недоступен.";
                Debug.WriteLine("LAN discovery unavailable: " + ex.Message);
            }
            _nextDiscoveryRefresh = DateTime.MinValue;
            _discoverySignature = "__reset__";
            UpdateDiscoveredHosts(new List<DiscoveredHost>());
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
            _lobbyState = LobbyNetworkState.Idle;
            _isNetworkGame = false;
            _isHost = false;
            _isGuest = false;
            _isObserver = false;
            _pendingIsObserver = false;
            _observerAuthPending = false;
            _observerAuthAttempts = 0;
            _botMoveAtUtc = DateTime.MinValue;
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
            _lastShownScoreEvent = string.Empty;
            if (_chatHistoryText != null) UpdateChatDisplay();
        }

        private void UpdateDiscoveredHosts(List<DiscoveredHost> hosts)
        {
            hosts = hosts ?? new List<DiscoveredHost>();
            int count = Math.Min(hosts.Count, 4);
            var signature = new StringBuilder();
            for (int i = 0; i < count; i++)
            {
                signature.Append(hosts[i].Key).Append('|').Append(hosts[i].Nick).Append('|').Append(hosts[i].RoomName).Append(';');
            }
            string sig = signature.ToString();
            if (sig == _discoverySignature)
            {
                return;
            }
            _discoverySignature = sig;
            _lobbyDiscoveredRows.Children.Clear();
            _discoveredButtons.Clear();
            _lobbyDiscoverEmpty.Visibility = hosts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            _lobbyDiscoverMore.Text = hosts.Count > 4 ? "И ещё " + (hosts.Count - 4) + " — уточните IP у хоста." : string.Empty;
            for (int i = 0; i < count; i++)
            {
                DiscoveredHost host = hosts[i];
                string roomLabel = string.IsNullOrEmpty(host.RoomName) ? "Комната" : host.RoomName;
                var b = Ui.Button(roomLabel + "   ·   " + host.Nick + "   ·   " + host.Address + ":" + host.Port,
                    () => JoinRoom(host.Address, host.Port), Ui.OutlineButton, 14.5);
                b.MinHeight = 42;
                b.Margin = new Thickness(0, 0, 0, 6);
                b.HorizontalAlignment = HorizontalAlignment.Stretch;
                _discoveredButtons.Add(b);
                _lobbyDiscoveredRows.Children.Add(b);
            }
        }

        private void SetLobbyNetworkState(LobbyNetworkState state, string subtitle, string body, string cancelLabel, string status, bool error,
            string waitTitle = null)
        {
            bool idle = state == LobbyNetworkState.Idle;
            if (!idle) CloseCreateRoomForm();
            _lobbyWaitOverlay.Visibility = idle ? Visibility.Collapsed : Visibility.Visible;
            _hostButton.IsEnabled = idle;
            _joinButton.IsEnabled = idle;
            _lobbyIpBox.IsEnabled = idle;
            _lobbyPortBox.IsEnabled = idle;
            if (!idle)
            {
                _lobbyWaitBadge.Text = state == LobbyNetworkState.Hosting ? "LAN" : "•••";
                _lobbyWaitTitle.Text = !string.IsNullOrEmpty(waitTitle)
                    ? waitTitle
                    : (state == LobbyNetworkState.Hosting ? "Комната открыта" : "Подключение…");
                _lobbyWaitSub.Text = subtitle ?? string.Empty;
                _lobbyWaitBody.Text = body ?? string.Empty;
                _lobbyWaitCancel.Content = cancelLabel ?? "Отменить";
            }
            _lobbyStatus.Text = status ?? string.Empty;
            _lobbyStatus.Foreground = Ui.Solid(error ? Ui.CRose : Ui.CMuted);
        }

        private static List<string> LocalAddresses()
        {
            var result = new List<string>();
            try
            {
                foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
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
            if (result.Count == 0) result.Add("127.0.0.1");
            return result;
        }

        private void StartHosting(RoomSettings requestedSettings)
        {
            if (_screen != Screen.Lobby || _lobbyState != LobbyNetworkState.Idle) return;
            if (requestedSettings == null) return;
            string roomName, password, error;
            if (!RoomRules.TryNormalizeRoomName(requestedSettings.RoomName, out roomName, out error))
            {
                _lobbyStatus.Text = error;
                _lobbyStatus.Foreground = Ui.Solid(Ui.CRose);
                return;
            }
            if (!RoomRules.TryNormalizePassword(requestedSettings.Password, out password, out error))
            {
                _lobbyStatus.Text = error;
                _lobbyStatus.Foreground = Ui.Solid(Ui.CRose);
                return;
            }
            int minutes = RoomRules.IsAllowedTimerMinutes(requestedSettings.TimerMinutes) ? requestedSettings.TimerMinutes : 10;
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
                    Debug.WriteLine("Host start failed: " + ex.Message);
                    break;
                }
            }
            if (session == null)
            {
                _lobbyStatus.Text = "Не удалось открыть комнату: порты 7777–7786 заняты или недоступны."
                                    + (lastError != 0 ? " Код ошибки: " + lastError : string.Empty);
                _lobbyStatus.Foreground = Ui.Solid(Ui.CRose);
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
            _roomSettings = settings;
            _roomName = settings.RoomName;
            _hostAuthPending = false;
            _authAttempts = 0;
            _timer.Configure(0);
            _chatHistory.Clear();
            UpdateChatDisplay();
            _lobbyState = LobbyNetworkState.Hosting;
            try
            {
                LanDiscovery advertiser = LanDiscovery.CreateAdvertiser();
                advertiser.StartAdvertising(_nickname, session.Port, _roomName);
                _discovery = advertiser;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("LAN advertising unavailable: " + ex.Message);
            }
            string body = "Ваш IP: " + string.Join("  ·  ", LocalAddresses().Select(ip => ip + ":" + session.Port))
                          + (settings.HasPassword ? "\nПароль: установлен" : "\nПароль: не требуется")
                          + "\n\nПередайте другу адрес или подождите: комната уже видна в локальной сети.";
            SetLobbyNetworkState(LobbyNetworkState.Hosting, "Ожидание второго игрока…", body, "Отменить комнату",
                "Комната создана. Ожидание гостя…", false, "Комната «" + _roomName + "»");
            if (settings.BotEnabled) StartHostGame();
        }

        private void JoinClicked()
        {
            string ip = (_lobbyIpBox.Text ?? string.Empty).Trim();
            if (ip.Length == 0)
            {
                _lobbyStatus.Text = "Введите IP-адрес хоста — например, 192.168.1.10.";
                _lobbyStatus.Foreground = Ui.Solid(Ui.CRose);
                return;
            }
            int port;
            if (!int.TryParse((_lobbyPortBox.Text ?? string.Empty).Trim(), out port) || port < 1 || port > 65535)
            {
                _lobbyStatus.Text = "Порт должен быть числом от 1 до 65535. По умолчанию используется 7777.";
                _lobbyStatus.Foreground = Ui.Solid(Ui.CRose);
                return;
            }
            JoinRoom(ip, port);
        }

        private void JoinRoom(string ip, int port)
        {
            if (_screen != Screen.Lobby || _lobbyState != LobbyNetworkState.Idle) return;
            StopDiscovery();
            LanSession session;
            try
            {
                session = LanSession.Connect(ip, port, _nickname);
            }
            catch (Exception ex)
            {
                _lobbyStatus.Text = "Не удалось начать подключение: " + ex.Message;
                _lobbyStatus.Foreground = Ui.Solid(Ui.CRose);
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
            UpdateChatDisplay();
            _lobbyState = LobbyNetworkState.Connecting;
            SetLobbyNetworkState(LobbyNetworkState.Connecting, "К " + ip + ":" + port,
                "Устанавливаем соединение с хостом.\nОбычно это занимает меньше секунды.",
                "Отменить подключение", "Подключаемся к " + ip + ":" + port + "…", false);
        }

        private void OnCancelNetworkClicked()
        {
            if (_screen != Screen.Lobby || _lobbyState == LobbyNetworkState.Idle) return;
            bool wasHosting = _lobbyState == LobbyNetworkState.Hosting;
            if (_session != null && _session.IsConnected)
            {
                _session.Send(Protocol.LeavePacket(wasHosting ? "Хост закрыл комнату" : "Гость отменил подключение"));
            }
            HideLobbyPasswordPrompt();
            StopNetworking();
            SetLobbyNetworkState(LobbyNetworkState.Idle, string.Empty, string.Empty, "Отменить",
                wasHosting ? "Комната закрыта." : "Подключение отменено.", false);
            StartLobbyDiscovery();
        }

        // ───────────────────────── Авторизация комнаты по паролю ─────────────────────────

        private void OnPasswordSubmitted(string password)
        {
            if (_screen != Screen.Lobby || _session == null || _isHost || _lobbyState != LobbyNetworkState.Connecting)
            {
                return;
            }
            if (!_session.Send(Protocol.AuthAnswerPacket(password)))
            {
                HideLobbyPasswordPrompt();
                StopNetworking();
                SetLobbyNetworkState(LobbyNetworkState.Idle, string.Empty, string.Empty, "Отменить",
                    "Соединение потеряно. Попробуйте подключиться снова.", true);
                StartLobbyDiscovery();
            }
        }

        private void OnPasswordCancelled()
        {
            HideLobbyPasswordPrompt();
            OnCancelNetworkClicked();
        }

        private void OnHostPeerConnected()
        {
            if (_screen != Screen.Lobby || _lobbyState != LobbyNetworkState.Hosting || _session == null) return;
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
            if (_screen != Screen.Lobby || _lobbyState != LobbyNetworkState.Hosting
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
                ShowLobby("Гость не прошёл проверку пароля. Комната закрыта.", true);
                return;
            }
            _session.Send(Protocol.AuthFailPacket("Неверный пароль комнаты."));
        }

        /// <summary>Третий клиент подключился как наблюдатель (роль уже назначена LanSession).</summary>
        private void OnHostObserverConnected()
        {
            if (_screen == Screen.Game) _observerAuthPending = false;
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
            if (_screen != Screen.Game || !_session.HasObserver) return;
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

        /// <summary>Отправляет наблюдателю START, текущий снимок и историю чата.</summary>
        private void SendStartToObserverIfPossible()
        {
            if (_session == null || !_session.HasObserver || _observerAuthPending
                || _screen != Screen.Game || _snapshot == null) return;
            bool botEnabled = _roomSettings != null && _roomSettings.BotEnabled;
            bool hasPassword = _roomSettings != null && _roomSettings.HasPassword;
            bool catapultEnabled = _roomSettings != null && _roomSettings.CatapultEnabled;
            _session.SendToObserver(Protocol.StartPacket(_nickname, _blackName, PlayerColor.White, _roomName,
                _timer.TotalMs, hasPassword, catapultEnabled, botEnabled, true));
            _session.SendToObserver(Protocol.SnapshotPacket(_snapshot));
            _session.SendToObserver(Protocol.ChatHistoryPacket(_chatHistory.FindAll(e => !e.IsMoveLog)));
        }

        // ───────────────────────── Начало партии ─────────────────────────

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
            if (_screen != Screen.Lobby && _screen != Screen.Login) return;
            StopNetworking();
            if (settings == null) settings = new RoomSettings { RoomName = "Локальная партия", TimerMinutes = 10 };
            _localSettings = settings;
            _isLocalMode = true;
            _isNetworkGame = false;
            _isHost = true;
            _isGuest = false;
            _isObserver = false;
            _localSide = 0;
            _whiteName = _nickname;
            _blackName = settings.BotEnabled ? BotPlayer.Nickname : "Игрок 2";
            _modeLabel = settings.BotEnabled ? "ЛОКАЛЬНАЯ ИГРА · БОТ" : "ЛОКАЛЬНАЯ ИГРА";
            _roomName = "Локальная партия";
            _timer.Configure(settings.TimerEnabled && settings.TimerMinutes > 0 ? settings.TimerMinutes * 60000 : 0);
            _lastClockBroadcastUtc = DateTime.MinValue;
            _chatHistory.Clear();
            UpdateChatDisplay();
            _engine = new GameEngine(GameEngine.StandardPlacement(), PlayerColor.White, 0, 0, settings.CatapultEnabled);
            EnterGameScreen();
            GameSnapshot snap = GameSnapshot.FromEngine(_engine);
            snap.TimerTotalMs = _timer.TotalMs;
            snap.WhiteTimeMs = (long)Math.Max(0.0, _timer.WhiteMs);
            snap.BlackTimeMs = (long)Math.Max(0.0, _timer.BlackMs);
            AdoptSnapshot(snap, true, true);
        }

        private void StartHostGame()
        {
            if (_screen != Screen.Lobby || _lobbyState != LobbyNetworkState.Hosting || _session == null) return;
            bool botEnabled = _roomSettings != null && _roomSettings.BotEnabled;
            string guestNick = botEnabled
                ? BotPlayer.Nickname
                : (string.IsNullOrEmpty(_session.RemoteNick) ? "Гость" : _session.RemoteNick);
            _lobbyState = LobbyNetworkState.Idle;
            if (_roomSettings == null || !_roomSettings.ObserverEnabled) StopDiscovery();
            _isNetworkGame = true;
            _isLocalMode = false;
            _isHost = true;
            _isGuest = false;
            _isObserver = false;
            _localSide = 0;
            _whiteName = _nickname;
            _blackName = guestNick;
            _modeLabel = botEnabled ? "LAN · ХОЗЯИН · БОТ" : "LAN · ХОЗЯИН";
            _hostAuthPending = false;
            _roomName = _roomSettings != null ? _roomSettings.RoomName : "Комната";
            _timer.Configure(_roomSettings != null ? _roomSettings.TimerTotalMs : 0);
            _lastClockBroadcastUtc = DateTime.UtcNow;
            _chatHistory.Clear();
            _lastShownScoreEvent = string.Empty;
            UpdateChatDisplay();
            bool catapultEnabled = _roomSettings != null && _roomSettings.CatapultEnabled;
            _engine = new GameEngine(GameEngine.StandardPlacement(), PlayerColor.White, 0, 0, catapultEnabled);
            EnterGameScreen();
            _session.Send(Protocol.StartPacket(_nickname, guestNick, PlayerColor.White, _roomName,
                _timer.TotalMs, _roomSettings != null && _roomSettings.HasPassword, catapultEnabled, botEnabled, false));
            GameSnapshot snap = GameSnapshot.FromEngine(_engine);
            snap.TimerTotalMs = _timer.TotalMs;
            snap.WhiteTimeMs = (long)Math.Max(0.0, _timer.WhiteMs);
            snap.BlackTimeMs = (long)Math.Max(0.0, _timer.BlackMs);
            _session.Send(Protocol.SnapshotPacket(snap));
            AdoptSnapshot(snap, true, true);
            _session.Send(Protocol.ChatHistoryPacket(_chatHistory.FindAll(e => !e.IsMoveLog)));
            SendStartToObserverIfPossible();
        }
        private void EnterGuestGame(GameSnapshot firstSnapshot)
        {
            if (string.IsNullOrEmpty(_pendingHostNick))
            {
                _pendingHostNick = _session != null && !string.IsNullOrEmpty(_session.RemoteNick) ? _session.RemoteNick : "Хозяин";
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
            _modeLabel = observer ? "LAN · НАБЛЮДАТЕЛЬ" : "LAN · ГОСТЬ";
            _lobbyState = LobbyNetworkState.Idle;
            StopDiscovery();
            _roomName = string.IsNullOrEmpty(_pendingRoomName) ? "Комната" : _pendingRoomName;
            _timer.Configure(_pendingTimerTotalMs);
            _chatHistory.Clear();
            _lastShownScoreEvent = string.Empty;
            UpdateChatDisplay();
            _engine = null;
            _snapshot = null;
            EnterGameScreen();
            AdoptSnapshot(firstSnapshot, true, true);
        }

        private void EnterGameScreen()
        {
            CloseCreateRoomForm();
            HideLobbyPasswordPrompt();
            HideAllModals();
            _resultShown = false;
            _promotionRequestPending = false;
            _hasDrag = false;
            _waitingForServer = false;
            _remoteTargets.Clear();
            _board.ClearTransient();
            _board.ResetZoom();
            _held.Clear();
            _loginRoot.Visibility = Visibility.Collapsed;
            _lobbyRoot.Visibility = Visibility.Collapsed;
            _gameRoot.Visibility = Visibility.Visible;
            _hudWhiteName.Text = _whiteName;
            _hudBlackName.Text = _blackName;
            _hudWhiteRole.Text = "СВЕТЛЫЕ · ИГРОК 1";
            _hudBlackRole.Text = "ТЁМНЫЕ · ИГРОК 2";
            _hudMode.Text = _modeLabel;
            _hudSideMode.Text = _modeLabel;
            _hudRoomName.Text = "«" + _roomName + "»";
            _hudLog.Text = string.Empty;
            UpdateChatDisplay();
            _toast.Visibility = Visibility.Collapsed;
            _screen = Screen.Game;
            Dispatcher.BeginInvoke(new Action(() => { if (_screen == Screen.Game) _board.Focus(); }), DispatcherPriority.Input);
        }

        private void PublishAuthoritative(bool forceNewGame = false)
        {
            if (_engine == null) return;
            GameSnapshot snap = GameSnapshot.FromEngine(_engine);
            snap.TimerTotalMs = _timer.TotalMs;
            snap.WhiteTimeMs = (long)Math.Max(0.0, _timer.WhiteMs);
            snap.BlackTimeMs = (long)Math.Max(0.0, _timer.BlackMs);
            AdoptSnapshot(snap, false, forceNewGame);
            if (_isNetworkGame && _isHost && _session != null)
            {
                _session.Send(Protocol.SnapshotPacket(snap));
                _session.SendToObserver(Protocol.SnapshotPacket(snap));
            }
        }

        /// <summary>Применяет подтверждённое состояние: настраивает доску, ввод и модальные окна.</summary>
        private void AdoptSnapshot(GameSnapshot snap, bool initial, bool forceNewGame)
        {
            if (snap == null) return;
            GameSnapshot previous = _snapshot;
            bool newGame = forceNewGame || (!initial && _snapshot != null
                                             && _snapshot.Phase != GamePhase.Playing && snap.Phase == GamePhase.Playing);
            _snapshot = snap;
            if (initial || newGame)
            {
                ResetMoveLogFeed();
            }
            _timer.Configure(snap.TimerTotalMs);
            if (snap.TimerTotalMs > 0)
            {
                _timer.SetRemaining(snap.WhiteTimeMs, snap.BlackTimeMs);
            }
            _promotionRequestPending = false;
            _waitingForServer = false;
            foreach (Button b in _promoButtons) b.IsEnabled = true;
            if (initial || newGame)
            {
                _lastShownScoreEvent = string.Empty;
                _resultShown = false;
                _resultModal.Visibility = Visibility.Collapsed;
                _promotionModal.Visibility = Visibility.Collapsed;
                UpdateModalLayer();
                _hasDrag = false;
                _stepOrigin = -1;
                _board.ClearTransient();
                // Новая партия/реванш (в том числе по сети): возвращаем масштаб поля к 45°.
                _board.ResetZoom();
            }
            _stepOrigin = snap.SelectedIndex;
            bool myTurn = !_isObserver && !IsBotSide(snap.SideToMove)
                          && (_isLocalMode || snap.SideToMove == (PlayerColor)_localSide);
            _hasDrag = snap.SelectedIndex >= 0 && myTurn && snap.Phase == GamePhase.Playing && snap.PromotionSquare < 0;
            _remoteTargets.Clear();
            _board.ClearRemoteOverrides();
            _board.SetCatapultAim(-1);
            if (_hasDrag)
            {
                _dragId = snap.PieceIds[snap.SelectedIndex];
                _dragX = BoardGeometry.X(snap.SelectedIndex) - 3.5;
                _dragZ = BoardGeometry.Y(snap.SelectedIndex) - 5.5;
                _board.SetDrag(_dragId, _dragX, _dragZ);
            }
            else
            {
                _board.ClearDrag();
            }
            _board.SetState(snap, _localSide == 1, _localSide, _isLocalMode, CanActNow());
            if (previous != null && previous.CatapultEnabled && snap.CatapultEnabled && !initial)
            {
                for (int s = 0; s < 2; s++)
                {
                    PlayerColor shooter = (PlayerColor)s;
                    int oldCode = CatapultRules.LoadedCode(previous, shooter);
                    if (oldCode == 0 || CatapultRules.LoadedCode(snap, shooter) != 0) continue;
                    if (previous.SideToMove != shooter || snap.SideToMove == shooter) continue;
                    if (snap.LastFrom != -1 || snap.LastTo < 0) continue;
                    int projectileId = CatapultRules.LoadedId(previous, shooter);
                    if (projectileId <= 0) continue;
                    bool destroyed = snap.PieceIds[snap.LastTo] != projectileId;
                    _board.PlayCatapultShot(oldCode, projectileId, snap.LastTo, destroyed, shooter);
                    break;
                }
            }
            UpdateHud();
            SyncMoveLogFeed(snap);
            NotifyScoreEvent(snap);
            UpdateClockDisplay();
            UpdatePromotionModal();
            if (snap.Phase != GamePhase.Playing)
            {
                ShowResultFor(snap);
            }
            else if (newGame || initial)
            {
                _resultShown = false;
            }
        }

        private bool IsModalOpen
        {
            get
            {
                return _promotionModal.Visibility == Visibility.Visible
                       || _resultModal.Visibility == Visibility.Visible
                       || _exitModal.Visibility == Visibility.Visible;
            }
        }

        private bool ModalOrExitOpen
        {
            get { return IsModalOpen; }
        }

        private bool CanActNow()
        {
            if (_screen != Screen.Game || _snapshot == null || IsModalOpen) return false;
            if (_isObserver) return false;
            if (IsBotSide(_snapshot.SideToMove)) return false;
            if (!(_isLocalMode || _snapshot.SideToMove == (PlayerColor)_localSide)) return false;
            return _snapshot.Phase == GamePhase.Playing && _snapshot.PromotionSquare < 0;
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

        private void UpdatePromotionModal()
        {
            bool show = _screen == Screen.Game && _snapshot != null && _snapshot.PromotionSquare >= 0
                        && _snapshot.Phase == GamePhase.Playing
                        && !_isObserver && !IsBotSide(_snapshot.SideToMove)
                        && (_isLocalMode || _snapshot.SideToMove == (PlayerColor)_localSide);
            _promotionModal.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (!show && _promotionRequestPending)
            {
                _promotionRequestPending = false;
                foreach (Button b in _promoButtons) b.IsEnabled = true;
            }
            UpdateModalLayer();
        }

        private void HideAllModals()
        {
            if (_promotionModal != null) _promotionModal.Visibility = Visibility.Collapsed;
            if (_resultModal != null) _resultModal.Visibility = Visibility.Collapsed;
            if (_exitModal != null) _exitModal.Visibility = Visibility.Collapsed;
            if (_modalLayer != null) _modalLayer.Visibility = Visibility.Collapsed;
        }

        // ───────────────────────── HUD ─────────────────────────

        /// <summary>Показывает сообщение о новом начислении очков один раз (по тексту события из снимка).</summary>
        private void NotifyScoreEvent(GameSnapshot snap)
        {
            if (snap == null) return;
            if (string.IsNullOrEmpty(snap.LastScoreEvent) || snap.LastScoreEvent == _lastShownScoreEvent) return;
            _lastShownScoreEvent = snap.LastScoreEvent;
            ShowToast(snap.LastScoreEvent, false, 4.2);
        }

        private void UpdateHud()
        {
            GameSnapshot s = _snapshot;
            if (s == null) return;
            bool over = s.Phase != GamePhase.Playing;
            bool active = s.Phase == GamePhase.Playing;
            string sideName = s.SideToMove == PlayerColor.White ? _whiteName : _blackName;
            Color sideColor = s.SideToMove == PlayerColor.White ? Ui.Hex("#EFE4D0") : Ui.Hex("#6FD3E3");
            _hudTurnDot.Fill = Ui.Solid(sideColor);

            SetHudPlayerCard(_hudWhiteCard, _hudWhiteTag, s, PlayerColor.White, active);
            SetHudPlayerCard(_hudBlackCard, _hudBlackTag, s, PlayerColor.Black, active);
            _hudWhiteRole.Text = "СВЕТЛЫЕ · " + s.PointsWhite + "/2";
            _hudBlackRole.Text = "ТЁМНЫЕ · " + s.PointsBlack + "/2";

            if (active)
            {
                _hudTurn.Text = s.PromotionSquare >= 0 ? "Превращение пешки" : "Ход: " + sideName;
                string sub = _isLocalMode ? "ЛОКАЛЬНАЯ ПАРТИЯ" : (s.SideToMove == (PlayerColor)_localSide ? "ВАШ ХОД" : "ХОД СОПЕРНИКА");
                if (s.InCheck) sub += "  ·  ШАХ";
                _hudTurnSub.Text = sub;
                _hudTurnSub.Foreground = Ui.Solid(s.InCheck ? Ui.CRose : Ui.CGoldBright);
            }
            else
            {
                _hudTurn.Text = "Партия окончена";
                _hudTurnSub.Text = s.Phase == GamePhase.Checkmate ? "МАТ"
                    : s.Phase == GamePhase.Stalemate ? "НИЧЬЯ"
                    : s.Phase == GamePhase.PointsWin ? "ПОБЕДА ПО ОЧКАМ"
                    : s.Phase == GamePhase.PointsDraw ? "НИЧЬЯ 1 : 1"
                    : s.Phase == GamePhase.Timeout ? "ВРЕМЯ ВЫШЛО"
                    : (s.Winner == _localSide ? "ПОБЕДА" : "ПОРАЖЕНИЕ");
                _hudTurnSub.Foreground = Ui.Solid(Ui.CGoldBright);
            }

            // Плашка счёта всегда видна; при шахе подпись и рамка меняются на «ШАХ!».
            _hudCheckBadge.Visibility = Visibility.Visible;
            _hudCheckText.Text = s.PointsWhite + "/2 · " + s.PointsBlack + "/2";
            if (s.Phase == GamePhase.Checkmate)
            {
                _hudCheckCaption.Text = "МАТ!";
                _hudCheckCaption.Foreground = Ui.Solid(Ui.CGold);
                _hudCheckText.Foreground = Ui.Solid(Ui.CGoldBright);
                _hudCheckBadge.BorderBrush = Ui.Solid(Ui.CGold, 0.9);
                _hudCheckBadge.Background = Ui.Solid("#2A2414");
            }
            else if (s.Phase == GamePhase.PointsWin || s.Phase == GamePhase.PointsDraw || s.Phase == GamePhase.Timeout)
            {
                _hudCheckCaption.Text = s.Phase == GamePhase.PointsWin ? "ПОБЕДА" : "НИЧЬЯ";
                _hudCheckCaption.Foreground = Ui.Solid(Ui.CGold);
                _hudCheckText.Foreground = Ui.Solid(Ui.CGoldBright);
                _hudCheckBadge.BorderBrush = Ui.Solid(Ui.CGold, 0.9);
                _hudCheckBadge.Background = Ui.Solid("#2A2414");
            }
            else if (active && s.InCheck)
            {
                _hudCheckCaption.Text = "ШАХ!";
                _hudCheckCaption.Foreground = Ui.Solid(Ui.CRose);
                _hudCheckText.Foreground = Ui.Solid(Ui.CGoldBright);
                _hudCheckBadge.BorderBrush = Ui.Solid(Ui.CRose, 0.9);
                _hudCheckBadge.Background = Ui.Solid("#3B1720");
            }
            else
            {
                _hudCheckCaption.Text = "СЧЁТ";
                _hudCheckCaption.Foreground = Ui.Solid(Ui.CGold);
                _hudCheckText.Foreground = Ui.Solid(Ui.CGoldBright);
                _hudCheckBadge.BorderBrush = Ui.Solid(Ui.CGold, 0.55);
                _hudCheckBadge.Background = Ui.Solid("#10233A");
            }

            if (over)
            {
                _hudSideTitle.Text = "Партия завершена";
                if (s.Phase == GamePhase.Checkmate)
                {
                    _hudStatusTitle.Text = "Мат!";
                    _hudStatusTitle.Foreground = Ui.Solid(Ui.CGoldBright);
                    _hudStatusSub.Text = "Мат: король пал — +1 очко стороне, у которой король остался. Побеждает первый, набравший 2 очка; при 1:1 — ничья.";
                }
                else if (s.Phase == GamePhase.Stalemate)
                {
                    _hudStatusTitle.Text = "Пат — ничья";
                    _hudStatusTitle.Foreground = Ui.Solid(Ui.CText);
                    _hudStatusSub.Text = "У стороны нет законных ходов, но король не под шахом.";
                }
                else if (s.Phase == GamePhase.PointsWin)
                {
                    string winner = s.Winner == 1 ? _blackName : _whiteName;
                    _hudStatusTitle.Text = "Победа по очкам";
                    _hudStatusTitle.Foreground = Ui.Solid(Ui.CGoldBright);
                    _hudStatusSub.Text = "Счёт " + s.PointsWhite + ":" + s.PointsBlack + ". " + winner + " первым набрал 2 очка.";
                }
                else if (s.Phase == GamePhase.PointsDraw)
                {
                    _hudStatusTitle.Text = "Ничья 1 : 1";
                    _hudStatusTitle.Foreground = Ui.Solid(Ui.CText);
                    _hudStatusSub.Text = "У обоих по 1 очку — партия окончена вничью.";
                }
                else if (s.Phase == GamePhase.Timeout)
                {
                    _hudStatusTitle.Text = "Время вышло — ничья";
                    _hudStatusTitle.Foreground = Ui.Solid(Ui.CText);
                    _hudStatusSub.Text = "Время одного из игроков истекло. По правилам партия окончена вничью.";
                }
                else
                {
                    string loser = s.Winner == 1 ? _whiteName : _blackName;
                    bool localWon = s.Winner == _localSide;
                    _hudStatusTitle.Text = localWon ? "Победа" : "Поражение";
                    _hudStatusTitle.Foreground = Ui.Solid(localWon ? Ui.CGoldBright : Ui.CRose);
                    _hudStatusSub.Text = "Потеря короля приносит сопернику +1 очко; побеждает первый, набравший 2 очка, при 1:1 — ничья.";
                }
                _hudHint.Text = "Партия окончена. Изучите результат или начните реванш.";
            }
            else
            {
                _hudSideTitle.Text = "Ход партии";
                if (s.PromotionSquare >= 0 && !_isObserver && !IsBotSide(s.SideToMove))
                {
                    _hudStatusTitle.Text = "Превращение";
                    _hudStatusTitle.Foreground = Ui.Solid(Ui.CGoldBright);
                    _hudStatusSub.Text = "Пешка дошла до последнего ряда. Выберите ферзя, ладью, слона или коня.";
                    _hudHint.Text = "Выберите фигуру превращения в окне — ход завершится сразу после выбора.";
                }
                else if (s.CatapultEnabled && CatapultRules.LoadedCode(s, s.SideToMove) != 0)
                {
                    bool mine = _isLocalMode || s.SideToMove == (PlayerColor)_localSide;
                    string catapultSide = s.SideToMove == PlayerColor.White ? "Светлые" : "Тёмные";
                    if (mine)
                    {
                        _hudStatusTitle.Text = "Прицеливание";
                        _hudStatusTitle.Foreground = Ui.Solid(Ui.CGoldBright);
                        _hudStatusSub.Text = "Шашка заряжена в катапульту. Наведите мышь на клетку — трейсер покажет дугу и точку приземления. Клик мышью — выстрел.";
                        _hudHint.Text = "Клик мышью по клетке — выстрел (дальность до 8 клеток). Попадание в фигуру противника уничтожит обе; в свою — приземление перед ней.";
                    }
                    else
                    {
                        _hudStatusTitle.Text = "Катапульта соперника";
                        _hudStatusTitle.Foreground = Ui.Solid(Ui.CMint);
                        _hudStatusSub.Text = catapultSide + " зарядили шашку и прицеливаются. Дождитесь выстрела.";
                        _hudHint.Text = "Соперник целится из катапульты. После выстрела ход перейдёт к вам.";
                    }
                }
                else if (s.InCheck)
                {
                    _hudStatusTitle.Text = "Шах!";
                    _hudStatusTitle.Foreground = Ui.Solid(Ui.CRose);
                    _hudStatusSub.Text = "Шах! Отведите короля, закройте линию или возьмите атакующую фигуру. Ходы, оставляющие короля под боем, недоступны. Мат принесёт очко за короля.";
                    _hudHint.Text = "Шах! Выбирайте только ходы, снимающие шах. Король не может идти под бой; рокировка при шахе запрещена.";
                }
                else if (s.SelectedIndex >= 0 && !_isObserver && !IsBotSide(s.SideToMove))
                {
                    bool onlyCaptures = s.CaptureAllowed != null && s.CaptureAllowed.Length > 0
                                        && s.CaptureAllowed.Length == s.Allowed.Length;
                    _hudStatusTitle.Text = "Фигура выбрана";
                    _hudStatusTitle.Foreground = Ui.Solid(Ui.CGoldBright);
                    _hudStatusSub.Text = onlyCaptures
                        ? "Доступно только взятие — двигайтесь к красной метке."
                        : "Ведите фигуру к подсвеченной клетке. Отменить выбор уже нельзя.";
                    if (onlyCaptures)
                        _hudHint.Text = "Обязательное взятие: ведите фигуру к красной клетке. Серия взятий продолжается до конца.";
                    else if (s.CaptureAllowed != null && s.CaptureAllowed.Length > 0)
                        _hudHint.Text = "Красные клетки — взятия, зелёные — обычные ходы. W A S D ведут выбранную фигуру.";
                    else
                        _hudHint.Text = "W A S D — свободно вести фигуру по полю. Магнит сработает только у подсвеченной клетки; на остальных фигура остаётся, выбор сохраняется.";
                }
                else
                {
                    _hudStatusTitle.Text = "Ход " + sideName;
                    _hudStatusTitle.Foreground = Ui.Solid(Ui.CText);
                    if (_isObserver)
                    {
                        _hudStatusTitle.Text = "Наблюдение за партией";
                        _hudStatusTitle.Foreground = Ui.Solid(Ui.CGoldBright);
                        _hudStatusSub.Text = "Сейчас ходят " + sideName + ". Вы видите партию в реальном времени и можете писать в чат.";
                        _hudHint.Text = string.Empty;
                    }
                    else if (IsBotSide(s.SideToMove))
                    {
                        _hudStatusTitle.Text = "Ход бота";
                        _hudStatusTitle.Foreground = Ui.Solid(Ui.CMint);
                        _hudStatusSub.Text = "Компьютер выбирает ход…";
                        _hudHint.Text = string.Empty;
                    }
                    else if (_isLocalMode)
                    {
                        _hudStatusSub.Text = "Выберите фигуру или шашку. Шашка или дамка с доступным взятием обязана бить; остальные шашки и шахматные фигуры ходят как обычно.";
                        _hudHint.Text = "Обязательное взятие действует только для той шашки или дамки, у которой есть своё взятие. Остальные фигуры выбираются и ходят как обычно.";
                    }
                    else if (s.SideToMove == (PlayerColor)_localSide)
                    {
                        _hudStatusSub.Text = "Ваш ход. Выберите фигуру или шашку на поле.";
                        _hudHint.Text = "Обязательное взятие действует только для той шашки или дамки, у которой есть своё взятие. Остальные фигуры выбираются и ходят как обычно.";
                    }
                    else
                    {
                        _hudStatusSub.Text = "Соперник выбирает фигуру. Его перемещение видно на поле.";
                        _hudHint.Text = "Ход соперника. Наблюдайте за его фигурой — ходы синхронизируются в реальном времени.";
                    }
                }
                if (s.Round > 1)
                {
                    _hudSideTitle.Text = "Ход партии · раунд " + s.Round;
                }
            }
            // Журнал: последние четыре полухода (компактный блок рядом с чатом).
            if (s.Log == null || s.Log.Length == 0)
            {
                _hudLog.Text = "Партия только начинается.\nПервый ход — за светлыми.";
                _hudLog.Foreground = Ui.Solid(Ui.CMuted);
            }
            else
            {
                int take = Math.Min(4, s.Log.Length);
                int start = s.Log.Length - take;
                var sb = new StringBuilder();
                for (int i = start; i < s.Log.Length; i++)
                {
                    if (i > start) sb.AppendLine();
                    sb.Append((i + 1).ToString().PadLeft(2, ' ')).Append(".  ").Append(s.Log[i] ?? string.Empty);
                }
                _hudLog.Text = sb.ToString();
                _hudLog.Foreground = Ui.Solid(Ui.CTextSoft);
            }
        }

        private void SetHudPlayerCard(Border card, TextBlock tag, GameSnapshot s, PlayerColor side, bool active)
        {
            bool isTurn = active && s.SideToMove == side;
            bool isWinner = s.Phase != GamePhase.Playing && s.Winner == (int)side;
            card.BorderBrush = isTurn || isWinner ? Ui.Solid(Ui.CGoldBright, 0.95) : Ui.Solid(Ui.CBorder, 0.85);
            card.Background = isTurn ? Ui.Solid("#1A2D4B") : isWinner ? Ui.Solid("#1A2A3E") : Ui.Solid("#121F35");
            tag.Text = isTurn ? "ХОДИТ" : isWinner ? "ПОБЕДА" : string.Empty;
            if (s.Phase == GamePhase.PointsDraw)
            {
                tag.Text = "НИЧЬЯ";
            }
            tag.Foreground = Ui.Solid(isWinner ? Ui.CGoldBright : Ui.CGold);
        }

        /// <summary>Остаток времени в карточках игроков; при выключенном таймере поля пустые.</summary>
        private void UpdateClockDisplay()
        {
            if (_hudWhiteTime == null || _hudBlackTime == null) return;
            if (!_timer.Enabled || _snapshot == null)
            {
                _hudWhiteTime.Text = string.Empty;
                _hudBlackTime.Text = string.Empty;
                return;
            }
            _hudWhiteTime.Text = FormatClock(_timer.WhiteMs / 1000.0);
            _hudBlackTime.Text = FormatClock(_timer.BlackMs / 1000.0);
            _hudWhiteTime.Foreground = Ui.Solid(_timer.WhiteMs <= 10000.0 ? Ui.CRose : Ui.CGoldBright);
            _hudBlackTime.Foreground = Ui.Solid(_timer.BlackMs <= 10000.0 ? Ui.CRose : Ui.CGoldBright);
        }

        private static string FormatClock(double seconds)
        {
            int total = (int)Math.Ceiling(Math.Max(0.0, seconds));
            return (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
        }

        private void ShowToast(string message, bool error = false, double seconds = 2.2)
        {
            if (string.IsNullOrEmpty(message)) return;
            _toastText.Text = message;
            _toastText.Foreground = Ui.Solid(error ? Ui.Hex("#FFD5D9") : Ui.CText);
            _toast.BorderBrush = Ui.Solid(error ? Ui.CDanger : Ui.CGold, error ? 0.92 : 0.8);
            _toast.Visibility = Visibility.Visible;
            _toastUntil = DateTime.UtcNow.AddSeconds(seconds);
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
                detail = "У одного из игроков истекло время. По правилам таймер истечение времени приносит ничью.";
                danger = false;
            }
            else
            {
                bool localWon = s.Winner == _localSide;
                title = _isObserver ? "ПАРТИЯ ОКОНЧЕНА" : (localWon ? "ПОБЕДА" : "ПОРАЖЕНИЕ");
                subtitle = _isObserver ? "Победили: " + winner : "Победа: " + winner;
                detail = "Потеря короля приносит сопернику +1 очко; побеждает первый, набравший 2 очка, при 1:1 — ничья.";
                danger = !_isObserver && !localWon;
            }
            if (!canRematch) detail += "\nХозяин стола может начать реванш.";
            _resultTitle.Text = title;
            _resultTitle.Foreground = Ui.Solid(danger ? Ui.CRose : Ui.CGoldBright);
            _resultSubtitle.Text = subtitle;
            _resultDetail.Text = detail;
            _rematchAction = canRematch ? new Action(OnRematch) : null;
            _resultLobbyAction = new Action(OnLeaveToLobbyFromResult);
            _resultRematchButton.Visibility = canRematch ? Visibility.Visible : Visibility.Collapsed;
            _resultRematchButton.Margin = canRematch ? new Thickness(0, 0, 12, 0) : new Thickness(0);
            _resultLobbyButton.Width = canRematch ? 210 : 260;
            _held.Clear();
            _toast.Visibility = Visibility.Collapsed;
            _resultModal.Visibility = Visibility.Visible;
            UpdateModalLayer();
        }

        private void OnRematch()
        {
            if (_screen != Screen.Game || (_isNetworkGame && !_isHost)) return;
            RoomSettings activeSettings = _isLocalMode ? _localSettings : (_isNetworkGame && _isHost ? _roomSettings : null);
            bool catapultEnabled = activeSettings != null && activeSettings.CatapultEnabled;
            int timerTotalMs = activeSettings != null && activeSettings.TimerEnabled ? activeSettings.TimerMinutes * 60000 : 0;
            _engine = new GameEngine(GameEngine.StandardPlacement(), PlayerColor.White, 0, 0, catapultEnabled);
            _snapshot = null;
            _resultShown = false;
            _promotionRequestPending = false;
            _resultModal.Visibility = Visibility.Collapsed;
            _hasDrag = false;
            _waitingForServer = false;
            if (_isLocalMode) _timer.Configure(timerTotalMs);
            else _timer.Reset();
            _lastShownScoreEvent = string.Empty;
            _lastClockBroadcastUtc = DateTime.UtcNow;
            _board.ClearTransient();
            PublishAuthoritative(true);
            if (_screen == Screen.Game) _board.Focus();
        }

        private void OnLeaveToLobbyFromResult()
        {
            LeaveGameToLobby(true);
        }

        private void OnPromotionChosen(PieceType choice)
        {
            if (_screen != Screen.Game || _snapshot == null || _snapshot.PromotionSquare < 0) return;
            if (_promotionRequestPending && !(_isLocalMode || _isHost)) return;
            if (_isLocalMode || _isHost)
            {
                if (_engine == null || !_engine.Promote(choice))
                {
                    ShowToast("Превращение сейчас недоступно.", true);
                    return;
                }
                PublishAuthoritative();
            }
            else if (_session != null)
            {
                _promotionRequestPending = true;
                foreach (Button b in _promoButtons) b.IsEnabled = false;
                _session.Send(Protocol.PromotePacket(choice));
            }
        }

        private void ShowExitConfirm()
        {
            if (_screen != Screen.Game) return;
            _held.Clear();
            _exitSubtitle.Text = _isLocalMode
                ? "Текущая партия будет завершена.\nВы вернётесь в главное меню."
                : "Партия будет завершена.\nВы вернётесь в главное меню.";
            _exitModal.Visibility = Visibility.Visible;
            UpdateModalLayer();
        }

        private void OnExitConfirmed()
        {
            if (_screen == Screen.Game)
            {
                LeaveGameToLobby(true);
            }
        }

        private void LeaveGameToLobby(bool sendLeave)
        {
            if (_screen != Screen.Game) return;
            if (sendLeave && _isNetworkGame && _session != null && _session.IsConnected)
            {
                _session.Send(Protocol.LeavePacket("Соперник вышел в лобби"));
            }
            StopNetworking();
            HideAllModals();
            _engine = null;
            _snapshot = null;
            _hasDrag = false;
            _waitingForServer = false;
            _remoteTargets.Clear();
            _board.ClearTransient();
            _held.Clear();
            ShowLogin();
        }

        // ───────────────────────── Мышь и клавиатура ─────────────────────────

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (HandleSettingsKeyDown(e)) return;
            if (_screen != Screen.Game) return;
            // Пока фокус в поле чата, буквы W/A/S/D идут в текст, а не в движение фигуры.
            if (_chatBox != null && _chatBox.IsKeyboardFocused)
            {
                if (e.Key == Key.Enter)
                {
                    SendChat();
                    e.Handled = true;
                }
                else if (e.Key == Key.Escape)
                {
                    _board.Focus();
                    e.Handled = true;
                }
                return;
            }
            if (e.Key == _keyShift)
            {
                _held.Add(e.Key);
                return;
            }
            if (e.Key == _keyUp || e.Key == _keyDown || e.Key == _keyLeft || e.Key == _keyRight)
            {
                _held.Add(e.Key);
                e.Handled = true;
            }
        }

        private void OnPreviewKeyUp(object sender, KeyEventArgs e)
        {
            _held.Remove(e.Key);
        }

        private bool ShiftHeld()
        {
            return _held.Contains(_keyShift) || Keyboard.IsKeyDown(_keyShift);
        }

        private void OnBoardCellClicked(int cell)
        {
            if (_screen == Screen.Game && _snapshot != null && IsOurCatapultAiming())
            {
                if (IsModalOpen || _waitingForServer || DateTime.UtcNow < _clickCooldownUntil) return;
                int landing;
                if (!CatapultRules.TryResolveLanding(_snapshot.PieceCodes, _snapshot.SideToMove, cell, out landing)) return;
                _clickCooldownUntil = DateTime.UtcNow.AddMilliseconds(180);
                RequestCatapultFire(cell);
                return;
            }
            if (_screen != Screen.Game || _snapshot == null || _snapshot.Phase != GamePhase.Playing
                || _snapshot.PromotionSquare >= 0 || IsModalOpen || !CanActNow())
            {
                return;
            }
            if (_snapshot.SelectedIndex >= 0) return; // отменить выбор нельзя
            if (DateTime.UtcNow < _clickCooldownUntil) return;
            // Клик по пустой клетке игнорируется: ни выбора, ни сообщения, ни сетевого запроса.
            if (!BoardGeometry.InBounds(cell) || _snapshot.PieceCodes[cell] == 0) return;
            _clickCooldownUntil = DateTime.UtcNow.AddMilliseconds(120);
            RequestSelect(cell);
        }

        /// <summary>Наш ход и наша шашка уже заряжена: мышь наводит, клик стреляет.</summary>
        private bool IsOurCatapultAiming()
        {
            if (_screen != Screen.Game || _snapshot == null || !_snapshot.CatapultEnabled
                || _snapshot.Phase != GamePhase.Playing || _snapshot.PromotionSquare >= 0) return false;
            if (!(_isLocalMode || _snapshot.SideToMove == (PlayerColor)_localSide)) return false;
            return CatapultRules.LoadedCode(_snapshot, _snapshot.SideToMove) != 0;
        }

        private void OnBoardMouseMove(object sender, MouseEventArgs e)
        {
            if (!IsOurCatapultAiming() || IsModalOpen || _waitingForServer)
            {
                _board.SetCatapultAim(-1);
                return;
            }
            int aimed = _board.GetCellAtScreen(e.GetPosition(_board));
            int landing;
            if (aimed >= 0 && CatapultRules.TryResolveLanding(_snapshot.PieceCodes, _snapshot.SideToMove, aimed, out landing))
            {
                _board.SetCatapultAim(aimed, landing);
            }
            else
            {
                _board.SetCatapultAim(-1);
            }
        }

        private void OnBoardMouseLeave(object sender, MouseEventArgs e)
        {
            _board.SetCatapultAim(-1);
        }

        private void OnBoardMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (_screen != Screen.Game || _snapshot == null) return;
            _board.ZoomBy(e.Delta > 0 ? 1.1 : 1.0 / 1.1);
            e.Handled = true;
        }

        private void RequestCatapultFire(int aimedCell)
        {
            if (!IsOurCatapultAiming()) return;
            if (_isLocalMode || _isHost)
            {
                if (_engine == null) return;
                if (_engine.FireCatapult(aimedCell) == StepResult.Invalid)
                {
                    ShowToast("Выстрел недоступен: цель вне поля или вне дальности.", true, 2.2);
                    return;
                }
                _board.SetCatapultAim(-1);
                PublishAuthoritative();
            }
            else
            {
                if (_session == null) return;
                if (!_session.Send(Protocol.CatapultFirePacket(aimedCell)))
                {
                    ShowToast("Соединение потеряно.", true);
                    return;
                }
                _board.SetCatapultAim(-1);
                _waitingForServer = true;
                _waitingSince = DateTime.UtcNow;
                _lastGuestStepPieceId = -1;
            }
        }

        private void RequestSelect(int cell)
        {
            if (_screen != Screen.Game || _snapshot == null || _snapshot.Phase != GamePhase.Playing) return;
            if (!BoardGeometry.InBounds(cell) || _snapshot.PieceCodes[cell] == 0) return;
            if (_isLocalMode || _isHost)
            {
                if (_engine == null) return;
                if (!(_isLocalMode || _engine.SideToMove == (PlayerColor)_localSide))
                {
                    ShowToast("Сейчас ход соперника.", true);
                    return;
                }
                if (_engine.Select(cell))
                {
                    PublishAuthoritative();
                }
                else
                {
                    Piece? piece = _engine.GetPiece(cell);
                    if (!piece.HasValue || piece.Value.Owner != _engine.SideToMove)
                        ShowToast("Выберите свою фигуру или шашку.", true, 1.8);
                    else
                        ShowToast(piece.Value.IsChecker
                            ? "Эта шашка сейчас не может ходить: её ходы и взятия заблокированы."
                            : "Эта фигура сейчас не может ходить: её ходы заблокированы.", true, 2.6);
                }
            }
            else
            {
                _session?.Send(Protocol.SelectPacket(cell));
            }
        }

        // ───────────────────────── Игровой цикл и движение ─────────────────────────

        private void Tick()
        {
            double now = _clock.Elapsed.TotalSeconds;
            double realDt = Math.Max(0.0, now - _lastTickTime);
            double dt = Math.Min(0.05, Math.Max(0.001, realDt));
            _lastTickTime = now;

            if (_screen == Screen.Game)
            {
                // Сначала часы (мог истечь таймаут), затем обработка пакетов и ввод.
                UpdateClocks(realDt);
                UpdateClockDisplay();
            }
            PollSession();
            if (_screen == Screen.Lobby && _lobbyState == LobbyNetworkState.Idle && _discovery != null
                && DateTime.UtcNow >= _nextDiscoveryRefresh)
            {
                _nextDiscoveryRefresh = DateTime.UtcNow.AddMilliseconds(250);
                UpdateDiscoveredHosts(_discovery.GetHosts());
            }
            if (_screen == Screen.Game)
            {
                GameTick(dt);
                UpdateBot();
            }
            if (_toast.Visibility == Visibility.Visible && DateTime.UtcNow >= _toastUntil)
            {
                _toast.Visibility = Visibility.Collapsed;
            }
            if (_snapshot != null && _board.InvalidCell >= 0)
            {
                _board.InvalidateVisual();
            }
        }

        private void GameTick(double dt)
        {
            if (_snapshot == null) return;
            if (IsModalOpen) return;
            if (_waitingForServer)
            {
                if ((DateTime.UtcNow - _waitingSince).TotalSeconds > 2.2)
                {
                    RestoreAfterRejection(-1);
                }
                return;
            }
            if (_chatBox != null && _chatBox.IsKeyboardFocused)
            {
                _held.Clear();
                return;
            }
            if (!CanActNow() || _snapshot.SelectedIndex < 0 || !_hasDrag) return;
            if (DateTime.UtcNow < _inputCooldownUntil) return;
            DriveSelection(dt);
        }

        /// <summary>Планирует и выполняет ход компьютера (чёрные) в оффлайн- и LAN-играх.</summary>
        private void UpdateBot()
        {
            if (_screen != Screen.Game || _engine == null || _snapshot == null || _isObserver
                || !BotEnabledForCurrentGame || _snapshot.Phase != GamePhase.Playing
                || _snapshot.SideToMove != PlayerColor.Black)
            {
                _botMoveAtUtc = DateTime.MinValue;
                return;
            }
            if (IsModalOpen) return;
            if (_botMoveAtUtc == DateTime.MinValue)
            {
                _botMoveAtUtc = DateTime.UtcNow.AddMilliseconds(650);
                return;
            }
            if (DateTime.UtcNow < _botMoveAtUtc) return;
            _botMoveAtUtc = DateTime.MinValue;
            if (BotPlayer.TryPlayTurn(_engine))
            {
                PublishAuthoritative();
            }
        }

        private void DriveSelection(double dt)
        {
            double h = (_held.Contains(_keyRight) ? 1 : 0) - (_held.Contains(_keyLeft) ? 1 : 0);
            double v = (_held.Contains(_keyUp) ? 1 : 0) - (_held.Contains(_keyDown) ? 1 : 0);
            if (h != 0 || v != 0)
            {
                double sign = _localSide == 1 ? -1.0 : 1.0;
                double dx = h * sign;
                double dz = v * sign;
                double len = Math.Sqrt(dx * dx + dz * dz);
                if (len > 0)
                {
                    dx /= len;
                    dz /= len;
                    // Свободное движение по всей плоскости поля (край клеток — ±4 по X и ±6 по Z).
                    // С модификатором «Катапульта» правая граница расширена, чтобы довести
                    // выбранную шашку до своей катапульты за полем (клетки правил это не меняет).
                    double maxX = _snapshot.CatapultEnabled ? 6.05 : 3.67;
                    _dragX = Math.Clamp(_dragX + dx * MoveSpeed * dt, -3.67, maxX);
                    // Катапульта теперь снизу/сверху по центру: расширяем границу по Z до неё
                    // (правая граница X остаётся расширенной, как раньше).
                    double maxZ = _snapshot.CatapultEnabled ? CatapultRules.LaunchZ + 0.25 : 5.67;
                    _dragZ = Math.Clamp(_dragZ + dz * MoveSpeed * dt, -maxZ, maxZ);
                    _hasDrag = true;
                    _board.SetDrag(_dragId, _dragX, _dragZ);
                    SendDragThrottled(false);
                }
            }
            // Заряжание в СВОЮ катапульту: срабатывает при доведении выбранной шашки до неё.
            // Чужая катапульта не принимает шашку — просто проходим сквозь (здесь только своя).
            if (TryLoadCatapultFromDrag()) return;
            // Пока зажат Shift, магнит отключён: фигура свободно проходит доступные клетки.
            // Отпустили Shift — на этом же кадре (без нажатия WASD) сработает обычный снап.
            if (ShiftHeld()) return;

            // Снап возможен только к одной из допустимых клеток и только в пределах радиуса.
            // На недопустимой клетке ничего не происходит: фигура остаётся там, где остановилась,
            // выбор сохраняется, и игрок может продолжать вести её дальше.
            if (_snapshot.Allowed == null || _snapshot.Allowed.Length == 0) return;
            int targetCell = -1;
            double bestDistance = SnapRadius;
            foreach (int cell in _snapshot.Allowed)
            {
                if (cell == _stepOrigin) continue;
                double ccx = BoardGeometry.X(cell) - 3.5;
                double ccz = BoardGeometry.Y(cell) - 5.5;
                double dist = Math.Sqrt((_dragX - ccx) * (_dragX - ccx) + (_dragZ - ccz) * (_dragZ - ccz));
                if (dist <= bestDistance)
                {
                    bestDistance = dist;
                    targetCell = cell;
                }
            }
            if (targetCell < 0) return;
            SnapToCell(targetCell);
        }

        private bool TryLoadCatapultFromDrag()
        {
            if (_snapshot == null || !_snapshot.CatapultEnabled || _snapshot.Phase != GamePhase.Playing
                || _snapshot.PromotionSquare >= 0) return false;
            if (!(_isLocalMode || _snapshot.SideToMove == (PlayerColor)_localSide)) return false;
            PlayerColor side = _snapshot.SideToMove;
            if (CatapultRules.LoadedCode(_snapshot, side) != 0) return false;
            if (!CatapultRules.CanLoadFromSnapshot(_snapshot, side)) return false;
            float lx, lz;
            CatapultRules.LaunchPoint(side, out lx, out lz);
            double dx = _dragX - lx;
            double dz = _dragZ - lz;
            if (Math.Sqrt(dx * dx + dz * dz) > CatapultSnapRadius) return false;
            int cell = _snapshot.SelectedIndex;
            if (_isLocalMode || _isHost)
            {
                if (_engine == null || !_engine.LoadCatapult(cell)) return false;
                _hasDrag = false;
                _board.ClearDrag();
                _board.SetCatapultAim(-1);
                _inputCooldownUntil = DateTime.UtcNow.AddMilliseconds(180);
                PublishAuthoritative();
                return true;
            }
            if (_session == null) return false;
            if (!_session.Send(Protocol.CatapultLoadPacket(cell)))
            {
                ShowToast("Соединение потеряно.", true);
                return false;
            }
            _hasDrag = false;
            _board.ClearDrag();
            _waitingForServer = true;
            _waitingSince = DateTime.UtcNow;
            _lastGuestStepPieceId = -1;
            return true;
        }

        private void SnapToCell(int cell)
        {
            _dragX = BoardGeometry.X(cell) - 3.5;
            _dragZ = BoardGeometry.Y(cell) - 5.5;
            _board.SetDrag(_dragId, _dragX, _dragZ);
            SendDragThrottled(true);
            _inputCooldownUntil = DateTime.UtcNow.AddMilliseconds(140);
            if (_isLocalMode || _isHost)
            {
                if (_engine == null) return;
                StepResult result = _engine.TryStep(_stepOrigin, cell);
                if (result == StepResult.Invalid)
                {
                    ShowToast("Так ходить нельзя.", true);
                    RestoreAfterRejection(cell);
                    return;
                }
                PublishAuthoritative();
            }
            else
            {
                if (_session == null)
                {
                    RestoreAfterRejection(cell);
                    return;
                }
                bool sent = _session.Send(Protocol.StepPacket(_stepOrigin, cell));
                if (!sent)
                {
                    ShowToast("Соединение потеряно.", true);
                    RestoreAfterRejection(cell);
                    return;
                }
                _lastGuestStepFrom = _stepOrigin;
                _lastGuestStepTo = cell;
                _lastGuestStepPieceId = _dragId;
                _waitingForServer = true;
                _waitingSince = DateTime.UtcNow;
            }
        }

        /// <summary>
        /// Мгновенно возвращает вид фигуры к подтверждённой исходной клетке после отклонения шага
        /// сервером/движком. Это не часть свободного движения по полю и не анимация возврата.
        /// </summary>
        private void RestoreAfterRejection(int attemptedCell)
        {
            _waitingForServer = false;
            if (!_hasDrag || _stepOrigin < 0) return;
            _dragX = BoardGeometry.X(_stepOrigin) - 3.5;
            _dragZ = BoardGeometry.Y(_stepOrigin) - 5.5;
            _board.SetDrag(_dragId, _dragX, _dragZ);
            if (attemptedCell >= 0) _board.FlashInvalid(attemptedCell);
            _inputCooldownUntil = DateTime.UtcNow.AddMilliseconds(180);
            SendDragThrottled(true);
        }

        private void SendDragThrottled(bool force)
        {
            if (!_isNetworkGame || _session == null || _dragId <= 0) return;
            DateTime now = DateTime.UtcNow;
            if (!force && (now - _lastDragSentAt).TotalMilliseconds < 50) return;
            _lastDragSentAt = now;
            _session.Send(Protocol.DragPacket(_dragId, (float)_dragX, (float)_dragZ));
        }

        // ───────────────────────── Таймер комнаты ─────────────────────────

        /// <summary>
        /// Идут только часы ходящей стороны. Хост авторитетно списывает время и при нуле
        /// объявляет ничью по времени; гость плавно отображает остаток и получает
        /// итог снимком от хоста.
        /// </summary>
        private void UpdateClocks(double realDelta)
        {
            if (_screen != Screen.Game || _snapshot == null || !_timer.Enabled || _snapshot.Phase != GamePhase.Playing) return;
            double deltaMs = Math.Min(1.0, Math.Max(0.0, realDelta)) * 1000.0;
            if (deltaMs <= 0) return;
            if (_isLocalMode || (_isNetworkGame && _isHost))
            {
                PlayerColor? loser = _timer.Tick(_snapshot.SideToMove, deltaMs);
                if (loser.HasValue)
                {
                    if (_engine != null && _engine.FinishByTimeout(loser.Value))
                    {
                        PublishAuthoritative();
                    }
                    return;
                }
                if (_session != null && (DateTime.UtcNow - _lastClockBroadcastUtc).TotalMilliseconds >= 250)
                {
                    _lastClockBroadcastUtc = DateTime.UtcNow;
                    NetPacket clock = Protocol.ClockPacket((long)Math.Max(0.0, _timer.WhiteMs), (long)Math.Max(0.0, _timer.BlackMs));
                    _session.Send(clock);
                    _session.SendToObserver(clock);
                }
            }
            else if (_isNetworkGame && (_isGuest || _isObserver))
            {
                // Только отображение: просрочку зафиксирует хост и пришлёт снимок с результатом.
                _timer.Tick(_snapshot.SideToMove, deltaMs);
            }
        }

        // ───────────────────────── Чат комнаты ─────────────────────────

        /// <summary>Отправка из поля ввода: Enter или кнопка «→».</summary>
        private void SendChat()
        {
            if (_screen != Screen.Game || _chatBox == null) return;
            string raw = _chatBox.Text;
            _chatBox.Text = string.Empty;
            if (_chatPlaceholder != null) _chatPlaceholder.Visibility = Visibility.Visible;
            _board.Focus();
            if (!string.IsNullOrWhiteSpace(raw)) HandleChatSubmitted(raw);
        }

        private void HandleChatSubmitted(string raw)
        {
            if (_screen != Screen.Game) return;
            string text, error;
            if (!ChatRules.TryNormalize(raw, out text, out error))
            {
                if (!string.IsNullOrWhiteSpace(raw)) ShowToast(error, true, 1.8);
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
            if (_chatHistory.Count > ChatRules.MaxHistory) _chatHistory.RemoveAt(0);
            UpdateChatDisplay();
        }

        /// <summary>Убирает из чата записи журнала предыдущей партии (обычные сообщения остаются).</summary>
        private void ResetMoveLogFeed()
        {
            _chatMoveLogCount = 0;
            bool changed = false;
            for (int i = _chatHistory.Count - 1; i >= 0; i--)
            {
                if (!_chatHistory[i].IsMoveLog) continue;
                _chatHistory.RemoveAt(i);
                changed = true;
            }
            if (changed) UpdateChatDisplay();
        }

        /// <summary>Добавляет в ленту чата новые ходы из журнала подтверждённого снимка.</summary>
        private void SyncMoveLogFeed(GameSnapshot snap)
        {
            if (snap == null) return;
            string[] log = snap.Log ?? Array.Empty<string>();
            if (log.Length < _chatMoveLogCount) _chatMoveLogCount = 0;
            if (log.Length == _chatMoveLogCount) return;
            for (int i = _chatMoveLogCount; i < log.Length; i++)
            {
                var entry = new ChatEntry("ХОДЫ",
                    (i + 1).ToString() + ". " + (log[i] ?? string.Empty), 0) { IsMoveLog = true };
                AddChatEntry(entry);
            }
            _chatMoveLogCount = log.Length;
        }

        /// <summary>Хост добавляет сообщение в историю и рассылает его гостю.</summary>
        private void PublishHostChat(string sender, string rawText)
        {
            string text, error;
            if (!ChatRules.TryNormalize(rawText, out text, out error)) return;
            var entry = new ChatEntry(sender ?? "Игрок", text, DateTime.UtcNow.Ticks);
            AddChatEntry(entry);
            if (_isNetworkGame && _session != null)
            {
                _session.Send(Protocol.ChatMessagePacket(entry));
                _session.SendToObserver(Protocol.ChatMessagePacket(entry));
            }
        }

        private void UpdateChatDisplay()
        {
            if (_chatHistoryText == null) return;
            if (_chatHistory.Count == 0)
            {
                _chatHistoryText.Text = "Сообщений пока нет. Напишите первым — Enter отправит.";
                _chatHistoryText.Foreground = Ui.Solid(Ui.CMuted);
            }
            else
            {
                var sb = new StringBuilder();
                foreach (ChatEntry entry in _chatHistory)
                {
                    if (sb.Length > 0) sb.AppendLine();
                    if (entry.IsMoveLog)
                    {
                        sb.Append("♞ ").Append(entry.Text);
                        continue;
                    }
                    string time = entry.LocalTimeLabel();
                    if (!string.IsNullOrEmpty(time)) sb.Append('[').Append(time).Append("] ");
                    sb.Append(entry.Sender).Append(": ").Append(entry.Text);
                }
                _chatHistoryText.Text = sb.ToString();
                _chatHistoryText.Foreground = Ui.Solid(Ui.CTextSoft);
            }
            if (_chatScroll != null)
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_chatScroll != null) _chatScroll.ScrollToEnd();
                }), DispatcherPriority.Background);
            }
        }

        // ───────────────────────── Сеть ─────────────────────────

        private void PollSession()
        {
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

        private void HandleSessionEvent(NetEvent ev)
        {
            if (ev == null) return;
            switch (ev.Kind)
            {
                case NetEventKind.Listening:
                    break;
                case NetEventKind.Connected:
                    if (_isHost && _screen == Screen.Lobby && _lobbyState == LobbyNetworkState.Hosting)
                    {
                        OnHostPeerConnected();
                    }
                    else if (!_isHost && _screen == Screen.Lobby && _lobbyState == LobbyNetworkState.Connecting)
                    {
                        SetLobbyNetworkState(LobbyNetworkState.Connecting, "Соединение установлено",
                            "Ожидаем начала партии от хозяина стола…", "Отменить подключение",
                            "Соединение установлено. Ожидание старта…", false);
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
                    break;
                case NetEventKind.Error:
                    ShowLobby(string.IsNullOrEmpty(ev.Message) ? "Сетевая ошибка." : ev.Message, true);
                    break;
                case NetEventKind.Disconnected:
                    ShowLobby(string.IsNullOrEmpty(ev.Message) ? "Соединение потеряно." : ev.Message, true);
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
            if (packet.Type == Protocol.Leave && _screen == Screen.Lobby && _lobbyState == LobbyNetworkState.Hosting)
            {
                ShowLobby("Гость отменил подключение. Комната закрыта.", false);
                return;
            }
            if (_screen != Screen.Game || _engine == null || !_isHost) return;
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
                    if (_engine.Select(cell)) PublishAuthoritative();
                    else
                    {
                        Piece? p = _engine.GetPiece(cell);
                        SendError(!p.HasValue || p.Value.Owner != _engine.SideToMove
                            ? "Выберите свою фигуру или шашку."
                            : p.Value.IsChecker
                                ? "Эта шашка сейчас не может ходить: её ходы и взятия заблокированы."
                                : "Эта фигура сейчас не может ходить: её ходы заблокированы.");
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
                    // После хода с превращением нужен снимок с окном выбора.
                    if (result == StepResult.AwaitingPromotion || result == StepResult.TurnContinues || result == StepResult.TurnEnded || result == StepResult.GameOver)
                    {
                        PublishAuthoritative();
                    }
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
                    PublishAuthoritative();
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
                    PublishAuthoritative();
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
                    PublishAuthoritative();
                    break;
                }
                case Protocol.Drag:
                {
                    int id = packet.GetInt(0, -1);
                    float x = packet.GetFloat(1, float.NaN);
                    float z = packet.GetFloat(2, float.NaN);
                    if (id > 0 && !float.IsNaN(x) && !float.IsNaN(z) && Math.Abs(x) < 7 && Math.Abs(z) < 7)
                    {
                        _remoteTargets[id] = new Point(x, z);
                        _board.SetRemoteOverride(id, x, z);
                    }
                    break;
                }
                case Protocol.ChatSend:
                    PublishHostChat(_blackName, packet.Get(0));
                    break;
                case Protocol.Leave:
                    ShowLobby("Соперник вышел в лобби. Партия завершена.", false);
                    break;
                case Protocol.Ping:
                    _session?.Send(new NetPacket(Protocol.Pong));
                    break;
            }
        }

        private void HandleGuestPacket(NetPacket packet)
        {
            switch (packet.Type)
            {
                case Protocol.AuthRequired:
                {
                    if (_screen != Screen.Lobby) break;
                    string roomName, error;
                    if (!RoomRules.TryNormalizeRoomName(packet.Get(0), out roomName, out error))
                    {
                        roomName = "Комната";
                    }
                    _pendingRoomName = roomName;
                    ShowLobbyPasswordPrompt(roomName, string.Empty);
                    break;
                }
                case Protocol.AuthFail:
                {
                    if (_screen != Screen.Lobby) break;
                    string message = packet.Get(0);
                    ShowLobbyPasswordPrompt(_pendingRoomName,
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
                    break;
                }
                case Protocol.Snapshot:
                {
                    GameSnapshot snap = Protocol.ParseSnapshot(packet);
                    if (snap == null) break;
                    if (_screen != Screen.Game) EnterGuestGame(snap);
                    else AdoptSnapshot(snap, false, false);
                    break;
                }
                case Protocol.Error:
                {
                    if (_screen != Screen.Game) break;
                    string message = packet.Get(0);
                    ShowToast(string.IsNullOrEmpty(message) ? "Хост отклонил действие." : message, true, 2.6);
                    _promotionRequestPending = false;
                    foreach (Button b in _promoButtons) b.IsEnabled = true;
                    if (_lastGuestStepPieceId > 0 && _snapshot != null && _snapshot.SelectedIndex >= 0)
                    {
                        RestoreAfterRejection(_lastGuestStepTo);
                        _lastGuestStepPieceId = -1;
                    }
                    break;
                }
                case Protocol.Leave:
                    ShowLobby("Хост вышел в лобби. Партия завершена.", false);
                    break;
                case Protocol.Clock:
                {
                    if (_screen != Screen.Game) break;
                    long whiteMs = packet.GetLong(0, -1);
                    long blackMs = packet.GetLong(1, -1);
                    if (whiteMs >= 0 && blackMs >= 0) _timer.SetRemaining(whiteMs, blackMs);
                    break;
                }
                case Protocol.ChatMsg:
                {
                    if (_screen != Screen.Game) break;
                    ChatEntry entry = Protocol.ParseChatMessage(packet);
                    if (entry != null) AddChatEntry(entry);
                    break;
                }
                case Protocol.ChatHistory:
                {
                    if (_screen != Screen.Game) break;
                    List<ChatEntry> history = Protocol.ParseChatHistory(packet);
                    if (history != null)
                    {
                        _chatHistory.Clear();
                        _chatHistory.AddRange(history);
                        if (_chatHistory.Count > ChatRules.MaxHistory)
                        {
                            _chatHistory.RemoveRange(0, _chatHistory.Count - ChatRules.MaxHistory);
                        }
                        // После замены истории заново подмешиваем журнал ходов из текущего снимка.
                        _chatMoveLogCount = 0;
                        SyncMoveLogFeed(_snapshot);
                        UpdateChatDisplay();
                    }
                    break;
                }
                case Protocol.Drag:
                {
                    if (_screen != Screen.Game) break;
                    int id = packet.GetInt(0, -1);
                    float x = packet.GetFloat(1, float.NaN);
                    float z = packet.GetFloat(2, float.NaN);
                    if (id > 0 && !float.IsNaN(x) && !float.IsNaN(z) && Math.Abs(x) < 5 && Math.Abs(z) < 7)
                    {
                        _remoteTargets[id] = new Point(x, z);
                        _board.SetRemoteOverride(id, x, z);
                    }
                    break;
                }
                case Protocol.Ping:
                    _session?.Send(new NetPacket(Protocol.Pong));
                    break;
            }
        }

        private void SendError(string message)
        {
            _session?.Send(Protocol.ErrorPacket(message));
        }

        private void OnClosingCleanup()
        {
            if (_uiTimer != null) _uiTimer.Stop();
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
    }
}
