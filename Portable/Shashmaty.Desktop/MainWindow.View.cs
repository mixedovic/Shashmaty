using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using Shashmaty.Core;
using Shashmaty.Net;

namespace Shashmaty.Desktop
{
    public partial class MainWindow
    {
        // Корневые экраны.
        private Grid _root;
        private Grid _loginRoot;
        private Grid _lobbyRoot;
        private Grid _gameRoot;
        private Grid _modalLayer;
        private Grid _networkCardHost;
        private BoardElement _previewBoard;
        private BoardElement _board;

        // Вход.
        private TextBox _nickBox;
        private TextBlock _nickError;

        // Лобби.
        private TextBlock _lobbyUserText;
        private TextBlock _lobbyStatus;
        private TextBox _lobbyIpBox;
        private TextBox _lobbyPortBox;
        private Button _hostButton;
        private Button _joinButton;
        private TextBlock _lobbyDiscoverEmpty;
        private TextBlock _lobbyDiscoverMore;
        private StackPanel _lobbyDiscoveredRows;
        private Border _lobbyWaitOverlay;
        private TextBlock _lobbyWaitBadge;
        private TextBlock _lobbyWaitTitle;
        private TextBlock _lobbyWaitSub;
        private TextBlock _lobbyWaitBody;
        private Button _lobbyWaitCancel;
        private string _discoverySignature = string.Empty;
        private readonly List<Button> _discoveredButtons = new List<Button>();

        // Форма «Создать комнату» и запрос пароля (лобби).
        private Grid _createRoomModal;
        private Border _createRoomCard;
        private Border _createRoomModifiersPanel;
        private TextBox _roomNameBox;
        private TextBox _roomPasswordBox;
        private CheckBox _timerCheck;
        private CheckBox _catapultCheck;
        private CheckBox _botCheck;
        private CheckBox _observerCheck;
        private Border _timerSettingsPanel;
        private Border _catapultSettingsPanel;
        private RadioButton _timer5Radio, _timer10Radio, _timer15Radio, _timer20Radio;
        private TextBlock _createRoomError;
        private Grid _passwordModal;
        private PasswordBox _passwordBox;
        private TextBlock _passwordRoomLabel;
        private TextBlock _passwordError;

        // Игровой HUD.
        private TextBlock _hudTurn;
        private TextBlock _hudTurnSub;
        private Ellipse _hudTurnDot;
        private TextBlock _hudMode;
        private Border _hudWhiteCard;
        private Border _hudBlackCard;
        private TextBlock _hudWhiteName;
        private TextBlock _hudBlackName;
        private TextBlock _hudWhiteRole;
        private TextBlock _hudBlackRole;
        private TextBlock _hudWhiteTag;
        private TextBlock _hudBlackTag;
        private TextBlock _hudRoomName;
        private TextBlock _hudWhiteTime;
        private TextBlock _hudBlackTime;
        private TextBlock _hudStatusTitle;
        private TextBlock _hudStatusSub;
        private TextBlock _hudHint;
        private TextBlock _hudLog;
        private TextBlock _chatHistoryText;
        private TextBox _chatBox;
        private TextBlock _chatPlaceholder;
        private ScrollViewer _chatScroll;
        private TextBlock _hudSideOverline;
        private TextBlock _hudSideMode;
        private TextBlock _hudSideTitle;
        private Border _hudCheckBadge;
        private TextBlock _hudCheckText;
        private TextBlock _hudCheckCaption;
        private Border _toast;
        private TextBlock _toastText;
        private DateTime _toastUntil;

        // Модальные окна.
        private Grid _promotionModal;
        private Grid _resultModal;
        private Grid _exitModal;
        private readonly List<Button> _promoButtons = new List<Button>();
        private TextBlock _resultTitle;
        private TextBlock _resultSubtitle;
        private TextBlock _resultDetail;
        private Button _resultRematchButton;
        private Button _resultLobbyButton;
        private Action _rematchAction;
        private Action _resultLobbyAction;

        // ───────────────────────── Каркас окна ─────────────────────────

        private void BuildUi()
        {
            _root = new Grid { Background = Ui.Solid("#060C17") };
            Content = _root;
            _loginRoot = BuildMainMenuScreen();
            _lobbyRoot = BuildNetworkScreen();
            _gameRoot = BuildGameScreen();
            _modalLayer = new Grid { Visibility = Visibility.Collapsed, IsHitTestVisible = true };
            _root.Children.Add(_loginRoot);
            _root.Children.Add(_lobbyRoot);
            _root.Children.Add(_gameRoot);
            _root.Children.Add(_modalLayer);
            _loginRoot.Visibility = Visibility.Collapsed;
            _lobbyRoot.Visibility = Visibility.Collapsed;
            _gameRoot.Visibility = Visibility.Collapsed;
            BuildModals();
            BuildSettingsAndHelp();
        }

        private Grid BuildLoginScreen()
        {
            var root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(54, GridUnitType.Star) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46, GridUnitType.Star) });

            var left = new Border
            {
                Background = Ui.Linear(Ui.Hex("#091427"), Ui.Hex("#050912"), 90),
                Padding = new Thickness(64, 42, 46, 34)
            };
            Grid.SetColumn(left, 0);
            root.Children.Add(left);

            var stack = new StackPanel();
            left.Child = stack;

            var brand = new StackPanel { Orientation = Orientation.Horizontal };
            brand.Children.Add(new Border
            {
                Width = 38, Height = 38, CornerRadius = new CornerRadius(19), Background = Ui.Solid(Ui.CGoldBright),
                Child = new TextBlock { Text = "Ш", FontSize = 20, FontWeight = FontWeights.Bold, Foreground = Ui.Solid("#111827"),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            });
            var brandText = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            brandText.Children.Add(Ui.Text("ГИБРИДНАЯ НАСТОЛЬНАЯ ИГРА", 12.5, Ui.CGold, FontWeights.Bold));
            brand.Children.Add(brandText);
            stack.Children.Add(brand);

            stack.Children.Add(new TextBlock
            {
                Text = "ШАШМАТЫ", FontFamily = Ui.AppFont, FontSize = 76, FontWeight = FontWeights.Bold,
                Foreground = Ui.Solid(Ui.CText), Margin = new Thickness(-3, 26, 0, -8)
            });
            var accentLine = new Border
            {
                Width = 86, Height = 4, CornerRadius = new CornerRadius(2), Background = Ui.Solid(Ui.CGoldBright),
                HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(2, 10, 0, 16)
            };
            stack.Children.Add(accentLine);
            stack.Children.Add(Ui.Text("Шахматы и шашки. Одно поле. Одна победа.", 25, Ui.CTextSoft, FontWeights.SemiBold));
            var lead = Ui.Text("Поле 8 × 12. Шахматные фигуры бьют только шахматных; обычные шашки — только шашек, а дамка бьёт и шашки, и шахматные фигуры. Побеждает тот, кто первым наберёт 2 очка.",
                15.5, Ui.CMuted, wrap: true);
            lead.Margin = new Thickness(0, 14, 12, 24);
            lead.LineHeight = 23;
            stack.Children.Add(lead);

            var card = new Border
            {
                Background = Ui.Solid("#0C1729", 0.96), BorderBrush = Ui.Solid(Ui.CBorder), BorderThickness = new Thickness(1.3),
                CornerRadius = new CornerRadius(18), Padding = new Thickness(26, 22, 26, 22), MaxWidth = 520,
                HorizontalAlignment = HorizontalAlignment.Left, Width = 500
            };
            var form = new StackPanel();
            card.Child = form;
            form.Children.Add(Ui.GoldLabel("ВАШ НИКНЕЙМ", 12));
            _nickBox = Ui.TextBox(string.Empty, 16, 21);
            _nickBox.Margin = new Thickness(0, 8, 0, 0);
            _nickBox.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter) SubmitLogin(); };
            form.Children.Add(_nickBox);
            var hint = Ui.Text("Только имя. Без пароля, почты и регистрации.", 13, Ui.CMuted);
            hint.Margin = new Thickness(0, 8, 0, 0);
            form.Children.Add(hint);
            _nickError = Ui.Text(string.Empty, 13, Ui.CRose);
            _nickError.Margin = new Thickness(0, 4, 0, 0);
            form.Children.Add(_nickError);
            var enter = Ui.Button("Войти в лобби   →", SubmitLogin, Ui.PrimaryButton, 19);
            enter.Margin = new Thickness(0, 12, 0, 0);
            enter.MinHeight = 50;
            form.Children.Add(enter);
            stack.Children.Add(card);

            var footer = Ui.Text("W A S D — вести фигуру   ·   Shift — не магнитить фигуру к ходу   ·   клик по клетке — выбрать   ·   победа — 2 очка", 13.5, Ui.CTextSoft);
            footer.Margin = new Thickness(0, 22, 0, 0);
            stack.Children.Add(footer);
            var version = Ui.Text("v1.0  ·  Windows  ·  LAN", 12, Ui.CMuted, align: TextAlignment.Left);
            version.Margin = new Thickness(0, 4, 0, 0);
            stack.Children.Add(version);

            // Правая колонка — живая трёхмерная доска-витрина.
            var previewHost = new Grid { Background = Ui.Solid("#050913") };
            _previewBoard = new BoardElement { Decorative = true, IsHitTestVisible = false };
            previewHost.Children.Add(_previewBoard);
            Grid.SetColumn(previewHost, 1);
            root.Children.Add(previewHost);
            return root;
        }

        private Grid BuildLobbyScreen()
        {
            var root = new Grid { Background = Ui.Linear(Ui.Hex("#0A162A"), Ui.Hex("#050912"), 90) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Шапка.
            var header = new Grid { Margin = new Thickness(38, 24, 38, 10) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var headLeft = new StackPanel();
            var brandRow = new StackPanel { Orientation = Orientation.Horizontal };
            brandRow.Children.Add(new Border
            {
                Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Background = Ui.Solid(Ui.CGoldBright),
                Child = new TextBlock { Text = "Ш", FontSize = 18, FontWeight = FontWeights.Bold, Foreground = Ui.Solid("#111827"),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            });
            var bt = Ui.Text("ШАШМАТЫ  /  ЛОББИ", 18, Ui.CText, FontWeights.Bold);
            bt.Margin = new Thickness(11, 0, 0, 0);
            bt.VerticalAlignment = VerticalAlignment.Center;
            brandRow.Children.Add(bt);
            headLeft.Children.Add(brandRow);
            var lobbyTitle = Ui.Text("Игровое лобби", 35, Ui.CText, FontWeights.Bold);
            lobbyTitle.Margin = new Thickness(0, 8, 0, 0);
            headLeft.Children.Add(lobbyTitle);
            var lobbySub = Ui.Text("Выберите формат партии. Сетевая игра — по никнейму: название комнаты, пароль и модификаторы задаёт хозяин.", 15, Ui.CMuted);
            lobbySub.Margin = new Thickness(0, 3, 0, 0);
            headLeft.Children.Add(lobbySub);
            header.Children.Add(headLeft);

            var headRight = new StackPanel { VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Right };
            var userBorder = new Border
            {
                Background = Ui.Solid(Ui.CPanel, 0.95), BorderBrush = Ui.Solid(Ui.CGold, 0.45), BorderThickness = new Thickness(1.1),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 10, 16, 10)
            };
            _lobbyUserText = Ui.Text("Вы: —", 15, Ui.CText, FontWeights.SemiBold);
            userBorder.Child = _lobbyUserText;
            headRight.Children.Add(userBorder);
            var change = Ui.Button("Сменить ник", ChangeNickFromLobby, Ui.GhostButton, 12);
            change.Margin = new Thickness(0, 7, 0, 0);
            change.MinHeight = 30;
            change.Padding = new Thickness(10, 4, 10, 4);
            change.HorizontalAlignment = HorizontalAlignment.Right;
            headRight.Children.Add(change);
            Grid.SetColumn(headRight, 1);
            header.Children.Add(headRight);
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // Карточки.
            var content = new Grid { Margin = new Thickness(38, 4, 38, 8) };
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(430) });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(content, 1);
            root.Children.Add(content);

            // Левая карточка: локальная игра.
            var localCard = new Border
            {
                Background = Ui.Solid("#0D182B", 0.98), BorderBrush = Ui.Solid(Ui.CBorder), BorderThickness = new Thickness(1.3),
                CornerRadius = new CornerRadius(20), Padding = new Thickness(26, 24, 26, 24), Margin = new Thickness(0, 0, 14, 0)
            };
            var localGrid = new Grid();
            localGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            localGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            localGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            localCard.Child = localGrid;
            var localTop = new StackPanel();
            var badgeRow = new StackPanel { Orientation = Orientation.Horizontal };
            badgeRow.Children.Add(new Border
            {
                Width = 58, Height = 58, CornerRadius = new CornerRadius(29), Background = Ui.Solid(Ui.CGold, 0.16),
                Child = new TextBlock { Text = "2P", FontFamily = Ui.AppFont, FontSize = 20, FontWeight = FontWeights.Bold,
                    Foreground = Ui.Solid(Ui.CGoldBright), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            });
            var hotseat = Ui.Text("HOTSEAT", 11.5, Ui.CGold, FontWeights.Bold);
            hotseat.Margin = new Thickness(12, 0, 0, 0);
            hotseat.VerticalAlignment = VerticalAlignment.Center;
            badgeRow.Children.Add(hotseat);
            localTop.Children.Add(badgeRow);
            var lt = Ui.Text("За одним компьютером", 26, Ui.CText, FontWeights.Bold);
            lt.Margin = new Thickness(0, 14, 0, 0);
            localTop.Children.Add(lt);
            var ls = Ui.Text("Горячая партия на одном ПК", 16, Ui.CGold);
            ls.Margin = new Thickness(0, 4, 0, 0);
            localTop.Children.Add(ls);
            var ld = Ui.Text("Игрок 1 играет светлыми, Игрок 2 — тёмными. Ходы по очереди: клик по клетке со своей фигурой и W A S D.",
                15, Ui.CTextSoft, wrap: true);
            ld.Margin = new Thickness(0, 16, 0, 0);
            ld.LineHeight = 23;
            localTop.Children.Add(ld);
            var bullets = Ui.Text("●   Полные правила шашмат\n●   Подсветка ходов и взятий\n●   Журнал ходов и подсказки\n●   Реванш сразу после партии",
                15, Ui.CTextSoft, wrap: false);
            bullets.Margin = new Thickness(0, 22, 0, 0);
            bullets.LineHeight = 30;
            localTop.Children.Add(bullets);
            var boardStrip = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 20, 0, 0) };
            for (int i = 0; i < 8; i++)
            {
                boardStrip.Children.Add(new Border
                {
                    Width = 36, Height = 14, CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 0, 7, 0),
                    Background = i % 2 == 0 ? Ui.Solid(Ui.Hex("#1E9D85")) : Ui.Solid(Ui.CGold, 0.72)
                });
            }
            localTop.Children.Add(boardStrip);
            Grid.SetRow(localTop, 0);
            localGrid.Children.Add(localTop);
            var localBottom = new StackPanel();
            var note = Ui.Text("Победа — 2 очка: король соперника пал (включая мат) или у него не осталось шашек. При 0:0 очко за короля начинает новый раунд. При счёте 1:1 — ничья.", 13, Ui.CMuted, wrap: true);
            note.Margin = new Thickness(0, 0, 0, 12);
            localBottom.Children.Add(note);
            var localBtn = Ui.Button("Начать локальную партию   →", OnStartLocal, Ui.PrimaryButton, 18);
            localBtn.MinHeight = 50;
            localBottom.Children.Add(localBtn);
            Grid.SetRow(localBottom, 2);
            localGrid.Children.Add(localBottom);
            Grid.SetColumn(localCard, 0);
            content.Children.Add(localCard);

            // Правая карточка: сеть.
            var networkHost = new Grid();
            _networkCardHost = networkHost;
            Grid.SetColumn(networkHost, 1);
            content.Children.Add(networkHost);
            var networkCard = new Border
            {
                Background = Ui.Solid("#0D182B", 0.98), BorderBrush = Ui.Solid(Ui.CBorder), BorderThickness = new Thickness(1.3),
                CornerRadius = new CornerRadius(20), Padding = new Thickness(24, 22, 24, 22)
            };
            networkHost.Children.Add(networkCard);
            var netGrid = new Grid();
            netGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(390) });
            netGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            networkCard.Child = netGrid;

            var leftCol = new StackPanel { Margin = new Thickness(0, 0, 22, 0) };
            Grid.SetColumn(leftCol, 0);
            netGrid.Children.Add(leftCol);
            leftCol.Children.Add(Ui.GoldLabel("СЕТЕВАЯ ИГРА", 11.5));
            var hostTitle = Ui.Text("Создать комнату", 23, Ui.CText, FontWeights.Bold);
            hostTitle.Margin = new Thickness(0, 5, 0, 0);
            leftCol.Children.Add(hostTitle);
            var hostDesc = Ui.Text("Вы — хозяин стола (светлые). Второй игрок подключится по IP или найдёт комнату в списке рядом.",
                13.5, Ui.CMuted, wrap: true);
            hostDesc.Margin = new Thickness(0, 5, 0, 9);
            hostDesc.LineHeight = 20;
            leftCol.Children.Add(hostDesc);
            _hostButton = Ui.Button("Создать комнату", OpenCreateRoomForm, Ui.OutlineButton, 17);
            _hostButton.MinHeight = 46;
            leftCol.Children.Add(_hostButton);

            var sep = new Border { Height = 1, Background = Ui.Solid(Ui.CBorder, 0.65), Margin = new Thickness(0, 16, 0, 14) };
            leftCol.Children.Add(sep);
            leftCol.Children.Add(Ui.GoldLabel("ПОДКЛЮЧИТЬСЯ ПО IP", 11.5));
            var ipLabel = Ui.Text("IP-адрес хоста", 12, Ui.CMuted);
            ipLabel.Margin = new Thickness(0, 10, 0, 4);
            leftCol.Children.Add(ipLabel);
            var ipRow = new Grid();
            ipRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ipRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
            _lobbyIpBox = Ui.TextBox(string.Empty, 64, 16);
            _lobbyIpBox.MinHeight = 42;
            ipRow.Children.Add(_lobbyIpBox);
            _lobbyPortBox = Ui.TextBox("7777", 5, 16);
            _lobbyPortBox.MinHeight = 42;
            _lobbyPortBox.Margin = new Thickness(9, 0, 0, 0);
            Grid.SetColumn(_lobbyPortBox, 1);
            ipRow.Children.Add(_lobbyPortBox);
            leftCol.Children.Add(ipRow);
            var portHint = Ui.Text("Порт (по умолчанию 7777)", 11.5, Ui.CMuted, align: TextAlignment.Right);
            portHint.Margin = new Thickness(0, 3, 0, 0);
            leftCol.Children.Add(portHint);
            _joinButton = Ui.Button("Подключиться", JoinClicked, Ui.SecondaryButton, 17);
            _joinButton.MinHeight = 44;
            _joinButton.Margin = new Thickness(0, 10, 0, 0);
            leftCol.Children.Add(_joinButton);
            _lobbyStatus = Ui.Text(string.Empty, 13.5, Ui.CMuted, wrap: true);
            _lobbyStatus.Margin = new Thickness(0, 10, 0, 0);
            _lobbyStatus.LineHeight = 20;
            _lobbyStatus.MinHeight = 44;
            leftCol.Children.Add(_lobbyStatus);
            var portNote = Ui.Text("Хост должен разрешить игре доступ в локальную сеть. Если адрес не виден — уточните его у хоста.",
                12, Ui.CMuted, wrap: true);
            portNote.Margin = new Thickness(0, 6, 0, 0);
            portNote.LineHeight = 18;
            leftCol.Children.Add(portNote);

            var rightCol = new StackPanel { Margin = new Thickness(18, 0, 0, 0) };
            Grid.SetColumn(rightCol, 1);
            netGrid.Children.Add(rightCol);
            rightCol.Children.Add(Ui.GoldLabel("ЛОКАЛЬНАЯ СЕТЬ", 11.5));
            var discTitle = Ui.Text("Комнаты рядом", 23, Ui.CText, FontWeights.Bold);
            discTitle.Margin = new Thickness(0, 5, 0, 0);
            rightCol.Children.Add(discTitle);
            var discSub = Ui.Text("Обнаружение по локальной сети. Комнаты появляются автоматически.", 13.5, Ui.CMuted, wrap: true);
            discSub.Margin = new Thickness(0, 5, 0, 12);
            rightCol.Children.Add(discSub);
            _lobbyDiscoverEmpty = Ui.Text("Ищем комнаты в локальной сети…\nЕсли список пуст, подключитесь по IP вручную.",
                14.5, Ui.CMuted, wrap: true);
            _lobbyDiscoverEmpty.LineHeight = 21;
            rightCol.Children.Add(_lobbyDiscoverEmpty);
            _lobbyDiscoveredRows = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
            rightCol.Children.Add(_lobbyDiscoveredRows);
            _lobbyDiscoverMore = Ui.Text(string.Empty, 13, Ui.CMuted, wrap: true);
            _lobbyDiscoverMore.Margin = new Thickness(0, 6, 0, 0);
            rightCol.Children.Add(_lobbyDiscoverMore);
            var discNote = Ui.Text("Хост и гость должны быть в одной сети. Если автоматическое обнаружение недоступно, подключитесь по IP вручную — это всегда работает.",
                12.5, Ui.CMuted, wrap: true);
            discNote.Margin = new Thickness(0, 22, 0, 0);
            discNote.LineHeight = 19;
            rightCol.Children.Add(discNote);

            // Оверлей ожидания/подключения поверх карточки.
            _lobbyWaitOverlay = new Border
            {
                Background = Ui.Solid("#0D192D"), BorderBrush = Ui.Solid(Ui.CBorder), BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(20), Visibility = Visibility.Collapsed, Padding = new Thickness(30)
            };
            Panel.SetZIndex(_lobbyWaitOverlay, 20);
            var waitStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, MaxWidth = 520 };
            _lobbyWaitOverlay.Child = waitStack;
            _lobbyWaitBadge = new TextBlock
            {
                Text = "LAN", FontFamily = Ui.AppFont, FontSize = 22, FontWeight = FontWeights.Bold, Foreground = Ui.Solid(Ui.CGoldBright),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            waitStack.Children.Add(new Border
            {
                Width = 84, Height = 84, CornerRadius = new CornerRadius(42), Background = Ui.Solid(Ui.CGold, 0.14),
                HorizontalAlignment = HorizontalAlignment.Center, Child = _lobbyWaitBadge
            });
            _lobbyWaitTitle = Ui.Text("Комната открыта", 32, Ui.CText, FontWeights.Bold, align: TextAlignment.Center);
            _lobbyWaitTitle.Margin = new Thickness(0, 20, 0, 0);
            waitStack.Children.Add(_lobbyWaitTitle);
            _lobbyWaitSub = Ui.Text("Ожидание второго игрока…", 18, Ui.CGold, FontWeights.SemiBold, align: TextAlignment.Center);
            _lobbyWaitSub.Margin = new Thickness(0, 5, 0, 0);
            waitStack.Children.Add(_lobbyWaitSub);
            var waitBodyCard = new Border
            {
                Background = Ui.Solid(Ui.CPanelRaised, 0.80), BorderBrush = Ui.Solid(Ui.CBorder, 0.8), BorderThickness = new Thickness(1.1),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(20, 16, 20, 16), Margin = new Thickness(0, 18, 0, 0)
            };
            _lobbyWaitBody = Ui.Text(string.Empty, 15, Ui.CTextSoft, wrap: true, align: TextAlignment.Center);
            _lobbyWaitBody.LineHeight = 23;
            waitBodyCard.Child = _lobbyWaitBody;
            waitStack.Children.Add(waitBodyCard);
            _lobbyWaitCancel = Ui.Button("Отменить", OnCancelNetworkClicked, Ui.GhostButton, 17);
            _lobbyWaitCancel.Width = 240;
            _lobbyWaitCancel.MinHeight = 46;
            _lobbyWaitCancel.Margin = new Thickness(0, 24, 0, 0);
            waitStack.Children.Add(_lobbyWaitCancel);
            networkHost.Children.Add(_lobbyWaitOverlay);

            var footer = Ui.Text("Победа — 2 очка: король соперника пал (включая мат) или у него не осталось шашек. При 0:0 очко за короля начинает новый раунд. При счёте 1:1 — ничья.", 12.5, Ui.CMuted);
            footer.Margin = new Thickness(40, 0, 40, 16);
            Grid.SetRow(footer, 2);
            root.Children.Add(footer);
            BuildLobbyModals(root);
            return root;
        }

        private Grid BuildGameScreen()
        {
            var root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(400) });

            var boardHost = new Grid { Background = Ui.Solid("#050913"), ClipToBounds = true };
            Grid.SetColumn(boardHost, 0);
            root.Children.Add(boardHost);
            _board = new BoardElement();
            boardHost.Children.Add(_board);

            // Верхняя панель поверх доски.
            var topBar = new Border
            {
                Background = Ui.Solid("#081221", 0.93), BorderBrush = Ui.Solid(Ui.CBorder, 0.6), BorderThickness = new Thickness(1.1),
                CornerRadius = new CornerRadius(15), Padding = new Thickness(14, 9, 16, 9), Margin = new Thickness(18, 16, 18, 0),
                VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Stretch
            };
            Panel.SetZIndex(topBar, 10);
            boardHost.Children.Add(topBar);
            topBar.Visibility = Visibility.Collapsed; // В партии оставлены только игроки, статус, чат и поле.
            var topGrid = new Grid();
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topBar.Child = topGrid;

            var brand = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            brand.Children.Add(new Border
            {
                Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Background = Ui.Solid(Ui.CGoldBright),
                Child = new TextBlock { Text = "Ш", FontFamily = Ui.AppFont, FontSize = 18, FontWeight = FontWeights.Bold,
                    Foreground = Ui.Solid("#111827"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            });
            var brandTitles = new StackPanel { Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            brandTitles.Children.Add(Ui.Text("ШАШМАТЫ", 18, Ui.CText, FontWeights.Bold));
            _hudRoomName = Ui.Text("8 × 12  ·  ГИБРИД", 9.5, Ui.CGold, FontWeights.Bold);
            brandTitles.Children.Add(_hudRoomName);
            brand.Children.Add(brandTitles);
            topGrid.Children.Add(brand);

            var turnPill = new Border
            {
                Background = Ui.Solid(Ui.CPanelRaised, 0.94), BorderBrush = Ui.Solid(Ui.CBorder, 0.9), BorderThickness = new Thickness(1.0),
                CornerRadius = new CornerRadius(12), Padding = new Thickness(12, 4, 13, 4), HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center, MinWidth = 330
            };
            var pillGrid = new Grid();
            pillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            pillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _hudTurnDot = new Ellipse { Width = 16, Height = 16, Fill = Ui.Solid("#EFE4D0"), VerticalAlignment = VerticalAlignment.Center };
            pillGrid.Children.Add(_hudTurnDot);
            _hudTurn = Ui.Text("Ход: Светлые", 17, Ui.CText, FontWeights.Bold);
            _hudTurn.Margin = new Thickness(10, 0, 10, 0);
            _hudTurn.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(_hudTurn, 1);
            pillGrid.Children.Add(_hudTurn);
            _hudTurnSub = Ui.Text("ВАШ ХОД", 10.5, Ui.CGoldBright, FontWeights.Bold);
            _hudTurnSub.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(_hudTurnSub, 2);
            pillGrid.Children.Add(_hudTurnSub);
            turnPill.Child = pillGrid;
            Grid.SetColumn(turnPill, 1);
            topGrid.Children.Add(turnPill);

            // Плашка счёта; при шахе её подпись и рамка меняются на «ШАХ!».
            _hudCheckBadge = new Border
            {
                Background = Ui.Solid("#10233A"), BorderBrush = Ui.Solid(Ui.CGold, 0.55), BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(11), Padding = new Thickness(12, 3, 12, 3), Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Visible, MinWidth = 96
            };
            var scoreStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            _hudCheckCaption = Ui.Text("СЧЁТ", 9.5, Ui.CGold, FontWeights.Bold, align: TextAlignment.Center);
            _hudCheckText = Ui.Text("0/2 · 0/2", 17, Ui.CGoldBright, FontWeights.Bold, align: TextAlignment.Center);
            scoreStack.Children.Add(_hudCheckCaption);
            scoreStack.Children.Add(_hudCheckText);
            _hudCheckBadge.Child = scoreStack;
            Grid.SetColumn(_hudCheckBadge, 2);
            topGrid.Children.Add(_hudCheckBadge);

            _hudMode = Ui.Text("ЛОКАЛЬНАЯ ИГРА", 11.5, Ui.CMuted, FontWeights.Bold);
            _hudMode.Margin = new Thickness(14, 0, 0, 0);
            _hudMode.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(_hudMode, 3);
            topGrid.Children.Add(_hudMode);

            // Тост.
            _toast = new Border
            {
                Background = Ui.Solid("#10233A", 0.98), BorderBrush = Ui.Solid(Ui.CGold, 0.8), BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(12), Padding = new Thickness(18, 10, 18, 10), VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(20, 0, 20, 24), Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
            Panel.SetZIndex(_toast, 30);
            _toastText = Ui.Text(string.Empty, 15.5, Ui.CText, FontWeights.SemiBold, align: TextAlignment.Center);
            _toastText.TextWrapping = TextWrapping.Wrap;
            _toast.Child = _toastText;
            boardHost.Children.Add(_toast);

            // Правая панель.
            var side = new Border
            {
                Background = Ui.Solid("#0A1322"), BorderBrush = Ui.Solid(Ui.CGold, 0.5), BorderThickness = new Thickness(1.3, 0, 0, 0),
                Padding = new Thickness(22, 18, 22, 16)
            };
            Grid.SetColumn(side, 1);
            root.Children.Add(side);
            var sideGrid = new Grid();
            sideGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // header
            sideGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // cards
            sideGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // status
            sideGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // hint
            sideGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // log
            sideGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 130 }); // chat
            sideGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // controls
            sideGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // exit
            side.Child = sideGrid;

            // Заголовок сайдбара.
            var sideHeader = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            sideHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            sideHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var overStack = new StackPanel();
            _hudSideOverline = Ui.GoldLabel("ПАРТИЯ", 10.5);
            overStack.Children.Add(_hudSideOverline);
            _hudSideTitle = Ui.Text("Ход партии", 24, Ui.CText, FontWeights.Bold);
            _hudSideTitle.Margin = new Thickness(0, 2, 0, 0);
            overStack.Children.Add(_hudSideTitle);
            sideHeader.Children.Add(overStack);
            _hudSideMode = Ui.Text("ЛОКАЛЬНАЯ ИГРА", 10.5, Ui.CMuted, FontWeights.Bold);
            _hudSideMode.VerticalAlignment = VerticalAlignment.Top;
            _hudSideMode.Margin = new Thickness(0, 3, 0, 0);
            Grid.SetColumn(_hudSideMode, 1);
            sideHeader.Children.Add(_hudSideMode);
            Grid.SetRow(sideHeader, 0);
            sideGrid.Children.Add(sideHeader);
            sideHeader.Visibility = Visibility.Collapsed;

            // Карточки игроков.
            var players = new StackPanel();
            _hudWhiteCard = BuildHudPlayerCard(out _hudWhiteName, out _hudWhiteRole, out _hudWhiteTag, out _hudWhiteTime, "1", "#EBDDC0", "#1A2438");
            _hudBlackCard = BuildHudPlayerCard(out _hudBlackName, out _hudBlackRole, out _hudBlackTag, out _hudBlackTime, "2", "#6FD3E3", "#0E1C2F");
            _hudBlackCard.Margin = new Thickness(0, 7, 0, 0);
            players.Children.Add(_hudWhiteCard);
            players.Children.Add(_hudBlackCard);
            Grid.SetRow(players, 1);
            sideGrid.Children.Add(players);

            // Статус.
            var statusCard = new Border
            {
                Background = Ui.Solid("#101E34", 0.98), BorderBrush = Ui.Solid(Ui.CBorder, 0.8), BorderThickness = new Thickness(1.1),
                CornerRadius = new CornerRadius(13), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 10, 0, 0)
            };
            var st = new StackPanel();
            st.Children.Add(Ui.GoldLabel("СТАТУС", 10.5));
            _hudStatusTitle = Ui.Text("Ход светлых", 22, Ui.CText, FontWeights.Bold);
            _hudStatusTitle.Margin = new Thickness(0, 2, 0, 0);
            st.Children.Add(_hudStatusTitle);
            _hudStatusSub = Ui.Text(string.Empty, 13, Ui.CTextSoft, wrap: true);
            _hudStatusSub.Margin = new Thickness(0, 4, 0, 0);
            _hudStatusSub.LineHeight = 18;
            st.Children.Add(_hudStatusSub);
            statusCard.Child = st;
            _hudStatusSub.Visibility = Visibility.Collapsed;
            Grid.SetRow(statusCard, 2);
            sideGrid.Children.Add(statusCard);

            // Подсказка.
            var hintCard = new Border
            {
                Background = Ui.Solid("#13243C", 0.90), BorderBrush = Ui.Solid(Ui.CGold, 0.42), BorderThickness = new Thickness(1.1),
                CornerRadius = new CornerRadius(12), Padding = new Thickness(13, 9, 13, 9), Margin = new Thickness(0, 8, 0, 0)
            };
            _hudHint = Ui.Text(string.Empty, 12.5, Ui.CTextSoft, wrap: true);
            _hudHint.LineHeight = 18;
            hintCard.Child = _hudHint;
            hintCard.Visibility = Visibility.Collapsed;
            Grid.SetRow(hintCard, 3);
            sideGrid.Children.Add(hintCard);

            // Журнал.
            var journal = new Border
            {
                Background = Ui.Solid("#0F1C31", 0.96), BorderBrush = Ui.Solid(Ui.CBorder, 0.72), BorderThickness = new Thickness(1.1),
                CornerRadius = new CornerRadius(13), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 8, 0, 0),
                Height = 124, VerticalAlignment = VerticalAlignment.Top
            };
            var journalGrid = new Grid();
            journalGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            journalGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            var jLabel = Ui.GoldLabel("ЖУРНАЛ ХОДОВ", 10.5);
            journalGrid.Children.Add(jLabel);
            _hudLog = Ui.Text(string.Empty, 11.5, Ui.CTextSoft, wrap: true);
            _hudLog.LineHeight = 15;
            _hudLog.Margin = new Thickness(0, 4, 0, 0);
            _hudLog.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetRow(_hudLog, 1);
            journalGrid.Children.Add(_hudLog);
            journal.Child = journalGrid;
            journal.Visibility = Visibility.Collapsed;
            Grid.SetRow(journal, 4);
            sideGrid.Children.Add(journal);

            // Чат комнаты: история с прокруткой + поле ввода (Enter — отправить).
            var chat = new Border
            {
                Background = Ui.Solid("#0F1C31", 0.96), BorderBrush = Ui.Solid(Ui.CGold, 0.42), BorderThickness = new Thickness(1.1),
                CornerRadius = new CornerRadius(13), Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 8, 0, 0)
            };
            var chatGrid = new Grid();
            chatGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            chatGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            chatGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var chatHead = new Grid();
            chatHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            chatHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            chatHead.Children.Add(Ui.GoldLabel("ЧАТ КОМНАТЫ", 10.5));
            var chatHint = Ui.Text("Enter — отправить", 9.5, Ui.CMuted, FontWeights.SemiBold, align: TextAlignment.Right);
            chatHint.Visibility = Visibility.Collapsed;
            Grid.SetColumn(chatHint, 1);
            chatHead.Children.Add(chatHint);
            chatGrid.Children.Add(chatHead);
            _chatScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Focusable = false, Margin = new Thickness(0, 4, 0, 3), Padding = new Thickness(0)
            };
            _chatHistoryText = Ui.Text(string.Empty, 12, Ui.CTextSoft, wrap: true);
            _chatHistoryText.LineHeight = 17;
            _chatHistoryText.Margin = new Thickness(0, 0, 4, 0);
            _chatScroll.Content = _chatHistoryText;
            Grid.SetRow(_chatScroll, 1);
            chatGrid.Children.Add(_chatScroll);
            var inputGrid = new Grid { Margin = new Thickness(0, 2, 0, 0) };
            inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var inputHost = new Grid();
            _chatBox = Ui.TextBox(string.Empty, 300, 12.5);
            _chatBox.MinHeight = 32;
            _chatBox.Padding = new Thickness(8, 5, 8, 5);
            _chatBox.VerticalContentAlignment = VerticalAlignment.Center;
            _chatPlaceholder = Ui.Text("Сообщение…", 12.5, Ui.CMuted);
            _chatPlaceholder.Margin = new Thickness(12, 0, 0, 0);
            _chatPlaceholder.VerticalAlignment = VerticalAlignment.Center;
            _chatPlaceholder.IsHitTestVisible = false;
            _chatBox.TextChanged += (s, e) =>
            {
                if (_chatPlaceholder != null) _chatPlaceholder.Visibility = string.IsNullOrEmpty(_chatBox.Text) ? Visibility.Visible : Visibility.Collapsed;
            };
            inputHost.Children.Add(_chatBox);
            inputHost.Children.Add(_chatPlaceholder);
            inputGrid.Children.Add(inputHost);
            var chatSend = Ui.Button("→", SendChat, Ui.OutlineButton, 14);
            chatSend.Width = 42;
            chatSend.MinHeight = 32;
            chatSend.Padding = new Thickness(0, 3, 0, 3);
            chatSend.Margin = new Thickness(6, 0, 0, 0);
            Grid.SetColumn(chatSend, 1);
            inputGrid.Children.Add(chatSend);
            Grid.SetRow(inputGrid, 2);
            chatGrid.Children.Add(inputGrid);
            chat.Child = chatGrid;
            Grid.SetRow(chat, 5);
            sideGrid.Children.Add(chat);

            var controls = Ui.Text("W A S D — вести фигуру   ·   Shift — не магнитить фигуру к ходу   ·   клик по клетке — выбрать", 11.5, Ui.CMuted, wrap: true);
            controls.Margin = new Thickness(0, 7, 0, 6);
            Grid.SetRow(controls, 6);
            sideGrid.Children.Add(controls);
            controls.Visibility = Visibility.Collapsed;

            var exitBtn = Ui.Button("Выйти из партии", ShowExitConfirm, Ui.DangerButton, 15.5);
            exitBtn.MinHeight = 40;
            Grid.SetRow(exitBtn, 7);
            sideGrid.Children.Add(exitBtn);
            return root;
        }

        private Border BuildHudPlayerCard(out TextBlock nameBlock, out TextBlock roleBlock, out TextBlock tagBlock, out TextBlock timeBlock,
            string number, string dotColor, string numberColor)
        {
            var border = new Border
            {
                Background = Ui.Solid("#121F35"), BorderBrush = Ui.Solid(Ui.CBorder, 0.85), BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(13), Padding = new Thickness(11, 8, 11, 8)
            };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var avatar = new Border
            {
                Width = 38, Height = 38, CornerRadius = new CornerRadius(19), Background = Ui.Solid(dotColor),
                Child = new TextBlock { Text = number, FontFamily = Ui.AppFont, FontSize = 17, FontWeight = FontWeights.Bold,
                    Foreground = Ui.Solid(numberColor), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            g.Children.Add(avatar);
            var texts = new StackPanel { Margin = new Thickness(10, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
            nameBlock = Ui.Text("Имя", 16.5, Ui.CText, FontWeights.Bold);
            roleBlock = Ui.Text("СВЕТЛЫЕ", 10.5, Ui.CGold, FontWeights.Bold);
            texts.Children.Add(nameBlock);
            texts.Children.Add(roleBlock);
            Grid.SetColumn(texts, 1);
            g.Children.Add(texts);
            var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
            timeBlock = Ui.Text(string.Empty, 16.5, Ui.CGoldBright, FontWeights.Bold, align: TextAlignment.Right);
            tagBlock = Ui.Text(string.Empty, 9.5, Ui.CGoldBright, FontWeights.Bold, align: TextAlignment.Right);
            right.Children.Add(timeBlock);
            right.Children.Add(tagBlock);
            Grid.SetColumn(right, 2);
            g.Children.Add(right);
            border.Child = g;
            return border;
        }

        // ───────────────────────── Модальные окна ─────────────────────────

        private Grid MakeModalLayer()
        {
            var layer = new Grid { Background = Ui.Solid("#02050B", 0.68), Visibility = Visibility.Collapsed };
            return layer;
        }

        private Border MakeModalCard(double width, double height, string borderColor = "#D4AD6D")
        {
            return new Border
            {
                Width = width, Height = height, Background = Ui.Solid("#0D1A2E"), BorderBrush = Ui.Solid(borderColor),
                BorderThickness = new Thickness(1.6), CornerRadius = new CornerRadius(20), Padding = new Thickness(26, 22, 26, 22),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
        }

        private void BuildModals()
        {
            // Превращение пешки.
            _promotionModal = MakeModalLayer();
            var pc = MakeModalCard(620, 280);
            var ps = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var po = Ui.GoldLabel("ПРЕВРАЩЕНИЕ ПЕШКИ", 11.5);
            po.HorizontalAlignment = HorizontalAlignment.Center;
            ps.Children.Add(po);
            var ptitle = Ui.Text("Выберите новую фигуру", 26, Ui.CText, FontWeights.Bold, align: TextAlignment.Center);
            ptitle.HorizontalAlignment = HorizontalAlignment.Center;
            ptitle.Margin = new Thickness(0, 6, 0, 0);
            ps.Children.Add(ptitle);
            var psub = Ui.Text("Пешка дошла до последнего ряда.", 13.5, Ui.CMuted, align: TextAlignment.Center);
            psub.HorizontalAlignment = HorizontalAlignment.Center;
            psub.Margin = new Thickness(0, 4, 0, 14);
            ps.Children.Add(psub);
            var ug = new UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 10) };
            (string label, PieceType type)[] promos =
            {
                ("Ферзь\nФ", PieceType.Queen), ("Ладья\nЛ", PieceType.Rook),
                ("Слон\nС", PieceType.Bishop), ("Конь\nК", PieceType.Knight)
            };
            foreach (var promo in promos)
            {
                PieceType choice = promo.type;
                var b = Ui.Button(promo.label, () => OnPromotionChosen(choice), Ui.OutlineButton, 15.5);
                b.MinHeight = 66;
                b.Margin = new Thickness(4, 0, 4, 0);
                _promoButtons.Add(b);
                ug.Children.Add(b);
            }
            ps.Children.Add(ug);
            var pfoot = Ui.Text("Превращение — часть того же хода.", 11.5, Ui.CMuted, align: TextAlignment.Center);
            pfoot.HorizontalAlignment = HorizontalAlignment.Center;
            ps.Children.Add(pfoot);
            pc.Child = ps;
            _promotionModal.Children.Add(pc);
            _modalLayer.Children.Add(_promotionModal);

            // Результат партии.
            _resultModal = MakeModalLayer();
            var rc = MakeModalCard(600, 365);
            var rs = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var ro = Ui.GoldLabel("ПАРТИЯ ОКОНЧЕНА", 11.5);
            ro.HorizontalAlignment = HorizontalAlignment.Center;
            rs.Children.Add(ro);
            _resultTitle = Ui.Text("МАТ!", 42, Ui.CGoldBright, FontWeights.Bold, align: TextAlignment.Center);
            _resultTitle.HorizontalAlignment = HorizontalAlignment.Center;
            _resultTitle.Margin = new Thickness(0, 4, 0, 0);
            rs.Children.Add(_resultTitle);
            _resultSubtitle = Ui.Text(string.Empty, 19, Ui.CText, FontWeights.SemiBold, wrap: true, align: TextAlignment.Center);
            _resultSubtitle.HorizontalAlignment = HorizontalAlignment.Center;
            _resultSubtitle.Margin = new Thickness(0, 6, 0, 0);
            rs.Children.Add(_resultSubtitle);
            var rline = new Border { Width = 64, Height = 3, CornerRadius = new CornerRadius(2), Background = Ui.Solid(Ui.CGold), Margin = new Thickness(0, 12, 0, 10) };
            rline.HorizontalAlignment = HorizontalAlignment.Center;
            rs.Children.Add(rline);
            _resultDetail = Ui.Text(string.Empty, 13.5, Ui.CMuted, wrap: true, align: TextAlignment.Center);
            _resultDetail.HorizontalAlignment = HorizontalAlignment.Center;
            _resultDetail.MaxWidth = 520;
            _resultDetail.LineHeight = 19;
            rs.Children.Add(_resultDetail);
            var rbuttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 20, 0, 0) };
            _resultRematchButton = Ui.Button("Реванш", () => { if (_rematchAction != null) _rematchAction(); }, Ui.PrimaryButton, 17);
            _resultRematchButton.Width = 210;
            _resultRematchButton.MinHeight = 46;
            _resultRematchButton.Margin = new Thickness(0, 0, 12, 0);
            rbuttons.Children.Add(_resultRematchButton);
            _resultLobbyButton = Ui.Button("В меню", () => { if (_resultLobbyAction != null) _resultLobbyAction(); }, Ui.SecondaryButton, 17);
            _resultLobbyButton.Width = 210;
            _resultLobbyButton.MinHeight = 46;
            rbuttons.Children.Add(_resultLobbyButton);
            rs.Children.Add(rbuttons);
            rc.Child = rs;
            _resultModal.Children.Add(rc);
            _modalLayer.Children.Add(_resultModal);

            // Подтверждение выхода.
            _exitModal = MakeModalLayer();
            var ec = MakeModalCard(510, 262);
            var es = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var eo = Ui.GoldLabel("ВЫХОД ИЗ ПАРТИИ", 11.5);
            eo.HorizontalAlignment = HorizontalAlignment.Center;
            es.Children.Add(eo);
            var et = Ui.Text("Выйти из партии?", 26, Ui.CText, FontWeights.Bold, align: TextAlignment.Center);
            et.HorizontalAlignment = HorizontalAlignment.Center;
            et.Margin = new Thickness(0, 6, 0, 8);
            es.Children.Add(et);
            var esub = Ui.Text("Текущая партия будет завершена.", 14.5, Ui.CTextSoft, wrap: true, align: TextAlignment.Center);
            esub.HorizontalAlignment = HorizontalAlignment.Center;
            esub.Text = "Текущая партия будет завершена.";
            _exitSubtitle = esub;
            esub.Margin = new Thickness(0, 0, 0, 18);
            es.Children.Add(esub);
            var ebuttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            var stay = Ui.Button("Остаться", () => { _exitModal.Visibility = Visibility.Collapsed; UpdateModalLayer(); }, Ui.SecondaryButton, 16);
            stay.Width = 200;
            stay.MinHeight = 44;
            stay.Margin = new Thickness(0, 0, 10, 0);
            ebuttons.Children.Add(stay);
            var leave = Ui.Button("Выйти", () => { _exitModal.Visibility = Visibility.Collapsed; UpdateModalLayer(); OnExitConfirmed(); }, Ui.DangerButton, 16);
            leave.Width = 200;
            leave.MinHeight = 44;
            ebuttons.Children.Add(leave);
            es.Children.Add(ebuttons);
            ec.Child = es;
            _exitModal.Children.Add(ec);
            _modalLayer.Children.Add(_exitModal);
        }

        private TextBlock _exitSubtitle;

        private void UpdateModalLayer()
        {
            bool any = _promotionModal.Visibility == Visibility.Visible
                       || _resultModal.Visibility == Visibility.Visible
                       || _exitModal.Visibility == Visibility.Visible;
            _modalLayer.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
