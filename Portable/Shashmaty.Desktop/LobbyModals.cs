using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Shashmaty.Net;

namespace Shashmaty.Desktop
{
    public partial class MainWindow
    {
        private bool _setupOnline;
        private TextBlock _setupOverline;
        private TextBlock _setupTitle;
        private Button _setupActionButton;
        private StackPanel _roomFieldsPanel;

        // ───────────────────────── Форма «Создать комнату» ─────────────────────────

        private void BuildLobbyModals(Grid lobbyRoot)
        {
            // Оверлей формы создания комнаты.
            _createRoomModal = new Grid { Background = Ui.Solid("#02050B", 0.72), Visibility = Visibility.Collapsed };
            Grid.SetRowSpan(_createRoomModal, 3);
            Panel.SetZIndex(_createRoomModal, 80);
            lobbyRoot.Children.Add(_createRoomModal);

            _createRoomCard = new Border
            {
                Width = 580, Background = Ui.Solid("#0D1A2E"), BorderBrush = Ui.Solid(Ui.CGold, 0.86),
                BorderThickness = new Thickness(1.6), CornerRadius = new CornerRadius(20), Padding = new Thickness(28, 22, 28, 20),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            _createRoomModal.Children.Add(_createRoomCard);
            var form = new StackPanel();
            _createRoomCard.Child = form;
            _setupOverline = Ui.GoldLabel("СОЗДАТЬ КОМНАТУ", 11.5);
            form.Children.Add(_setupOverline);
            _setupTitle = Ui.Text("Новая комната", 26, Ui.CText, FontWeights.Bold);
            _setupTitle.Margin = new Thickness(0, 3, 0, 8);
            form.Children.Add(_setupTitle);

            _roomFieldsPanel = new StackPanel();
            form.Children.Add(_roomFieldsPanel);
            _roomFieldsPanel.Children.Add(Ui.GoldLabel("НАЗВАНИЕ КОМНАТЫ (НЕОБЯЗАТЕЛЬНО)", 11));
            _roomNameBox = Ui.TextBox(string.Empty, RoomRules.MaxRoomNameLength, 16);
            _roomNameBox.MinHeight = 38;
            _roomNameBox.Margin = new Thickness(0, 3, 0, 0);
            _roomNameBox.KeyDown += (s, e) => { if (e.Key == Key.Enter) { ConfirmCreateRoomForm(); e.Handled = true; } };
            _roomFieldsPanel.Children.Add(_roomNameBox);

            var passLabel = Ui.GoldLabel("ПАРОЛЬ КОМНАТЫ (НЕОБЯЗАТЕЛЬНО)", 11);
            passLabel.Margin = new Thickness(0, 8, 0, 0);
            _roomFieldsPanel.Children.Add(passLabel);
            _roomPasswordBox = Ui.TextBox(string.Empty, RoomRules.MaxPasswordLength, 16);
            _roomPasswordBox.MinHeight = 38;
            _roomPasswordBox.Margin = new Thickness(0, 3, 0, 0);
            _roomPasswordBox.KeyDown += (s, e) => { if (e.Key == Key.Enter) { ConfirmCreateRoomForm(); e.Handled = true; } };
            _roomFieldsPanel.Children.Add(_roomPasswordBox);

            var modLabel = Ui.GoldLabel("МОДИФИКАТОРЫ", 11);
            modLabel.Margin = new Thickness(0, 10, 0, 0);
            form.Children.Add(modLabel);
            _createRoomModifiersPanel = new Border
            {
                Background = Ui.Solid(Ui.Hex("#16263F"), 0.80), BorderBrush = Ui.Solid(Ui.CBorder, 0.82), BorderThickness = new Thickness(1.1),
                CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 9, 14, 9), Margin = new Thickness(0, 5, 0, 0)
            };
            var modStack = new StackPanel();
            _createRoomModifiersPanel.Child = modStack;

            // Каждый модификатор — отдельная строка [галочка] Название; его настройки
            // раскрываются сразу под этой строкой только при включении галочки.
            _timerCheck = new CheckBox
            {
                Content = "Таймер", FontFamily = Ui.AppFont, FontSize = 15, FontWeight = FontWeights.SemiBold,
                Foreground = Ui.Solid(Ui.CText), VerticalContentAlignment = VerticalAlignment.Center
            };
            _timerCheck.Checked += (s, e) => CreateRoomModifiersToggled();
            _timerCheck.Unchecked += (s, e) => CreateRoomModifiersToggled();
            modStack.Children.Add(_timerCheck);
            _timerSettingsPanel = new Border
            {
                Background = Ui.Solid("#11203A", 0.85), CornerRadius = new CornerRadius(9),
                Padding = new Thickness(12, 7, 12, 8), Margin = new Thickness(0, 5, 0, 9), Visibility = Visibility.Collapsed
            };
            var timerSettings = new StackPanel();
            _timerSettingsPanel.Child = timerSettings;
            timerSettings.Children.Add(Ui.GoldLabel("ДЛИТЕЛЬНОСТЬ ТАЙМЕРА", 10));
            var radios = new StackPanel { Orientation = Orientation.Horizontal };
            _timer5Radio = MakeTimerRadio("5 минут", "RoomTimer");
            _timer10Radio = MakeTimerRadio("10 минут", "RoomTimer");
            _timer15Radio = MakeTimerRadio("15 минут", "RoomTimer");
            _timer20Radio = MakeTimerRadio("20 минут", "RoomTimer");
            _timer10Radio.IsChecked = true;
            radios.Children.Add(_timer5Radio);
            radios.Children.Add(_timer10Radio);
            radios.Children.Add(_timer15Radio);
            radios.Children.Add(_timer20Radio);
            timerSettings.Children.Add(radios);
            modStack.Children.Add(_timerSettingsPanel);

            _catapultCheck = new CheckBox
            {
                Content = "Катапульта", FontFamily = Ui.AppFont, FontSize = 15, FontWeight = FontWeights.SemiBold,
                Foreground = Ui.Solid(Ui.CText), VerticalContentAlignment = VerticalAlignment.Center
            };
            _catapultCheck.Checked += (s, e) => CreateRoomModifiersToggled();
            _catapultCheck.Unchecked += (s, e) => CreateRoomModifiersToggled();
            modStack.Children.Add(_catapultCheck);
            _catapultSettingsPanel = new Border
            {
                Background = Ui.Solid("#11203A", 0.85), CornerRadius = new CornerRadius(9),
                Padding = new Thickness(12, 7, 12, 8), Margin = new Thickness(0, 5, 0, 1), Visibility = Visibility.Collapsed
            };
            _catapultSettingsPanel.Child = new StackPanel();
            modStack.Children.Add(_catapultSettingsPanel);

            _botCheck = new CheckBox
            {
                Content = "Бот", FontFamily = Ui.AppFont, FontSize = 15, FontWeight = FontWeights.SemiBold,
                Foreground = Ui.Solid(Ui.CText), VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 7, 0, 0)
            };
            modStack.Children.Add(_botCheck);
            _observerCheck = new CheckBox
            {
                Content = "Наблюдатель", FontFamily = Ui.AppFont, FontSize = 15, FontWeight = FontWeights.SemiBold,
                Foreground = Ui.Solid(Ui.CText), VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 7, 0, 0)
            };
            modStack.Children.Add(_observerCheck);
            form.Children.Add(_createRoomModifiersPanel);

            _createRoomError = Ui.Text(string.Empty, 12.5, Ui.CRose, wrap: true);
            _createRoomError.MinHeight = 18;
            _createRoomError.Margin = new Thickness(0, 6, 0, 0);
            form.Children.Add(_createRoomError);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
            var cancel = Ui.Button("Отмена", CloseCreateRoomForm, Ui.SecondaryButton, 15);
            cancel.Width = 150;
            cancel.MinHeight = 42;
            cancel.Margin = new Thickness(0, 0, 10, 0);
            buttons.Children.Add(cancel);
            _setupActionButton = Ui.Button("Создать комнату", ConfirmCreateRoomForm, Ui.PrimaryButton, 17);
            _setupActionButton.Width = 260;
            _setupActionButton.MinHeight = 50;
            buttons.Children.Add(_setupActionButton);
            form.Children.Add(buttons);

            // Оверлей запроса пароля.
            _passwordModal = new Grid { Background = Ui.Solid("#02050B", 0.76), Visibility = Visibility.Collapsed };
            Grid.SetRowSpan(_passwordModal, 3);
            Panel.SetZIndex(_passwordModal, 90);
            lobbyRoot.Children.Add(_passwordModal);
            var passCard = new Border
            {
                Width = 500, Height = 330, Background = Ui.Solid("#0D1A2E"), BorderBrush = Ui.Solid(Ui.CGold, 0.86),
                BorderThickness = new Thickness(1.6), CornerRadius = new CornerRadius(20), Padding = new Thickness(28, 22, 28, 22),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            _passwordModal.Children.Add(passCard);
            var pstack = new StackPanel();
            passCard.Child = pstack;
            var pov = Ui.GoldLabel("ЗАКРЫТАЯ КОМНАТА", 11.5);
            pov.HorizontalAlignment = HorizontalAlignment.Center;
            pstack.Children.Add(pov);
            var ptitle = Ui.Text("Комната защищена паролем", 23, Ui.CText, FontWeights.Bold, align: TextAlignment.Center);
            ptitle.HorizontalAlignment = HorizontalAlignment.Center;
            ptitle.Margin = new Thickness(0, 3, 0, 0);
            pstack.Children.Add(ptitle);
            _passwordRoomLabel = Ui.Text("Комната «Комната»", 15, Ui.CGoldBright, FontWeights.SemiBold, wrap: true, align: TextAlignment.Center);
            _passwordRoomLabel.HorizontalAlignment = HorizontalAlignment.Center;
            _passwordRoomLabel.Margin = new Thickness(0, 4, 0, 8);
            pstack.Children.Add(_passwordRoomLabel);
            pstack.Children.Add(Ui.GoldLabel("ПАРОЛЬ КОМНАТЫ", 11));
            _passwordBox = new PasswordBox
            {
                FontFamily = Ui.AppFont, FontSize = 17, Foreground = Ui.Solid(Ui.CText), Background = Ui.Solid("#0D1729"),
                BorderBrush = Ui.Solid(Ui.CBorder), BorderThickness = new Thickness(1.3), Padding = new Thickness(10, 7, 10, 7),
                MinHeight = 40, MaxLength = RoomRules.MaxPasswordLength, Margin = new Thickness(0, 3, 0, 0)
            };
            _passwordBox.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter) { SubmitLobbyPassword(); e.Handled = true; }
                else if (e.Key == Key.Escape) { CancelLobbyPassword(); e.Handled = true; }
            };
            pstack.Children.Add(_passwordBox);
            _passwordError = Ui.Text(string.Empty, 12.5, Ui.CMuted, wrap: true, align: TextAlignment.Center);
            _passwordError.HorizontalAlignment = HorizontalAlignment.Center;
            _passwordError.MinHeight = 18;
            _passwordError.Margin = new Thickness(0, 5, 0, 0);
            pstack.Children.Add(_passwordError);
            var pbuttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0) };
            var login = Ui.Button("Войти", SubmitLobbyPassword, Ui.PrimaryButton, 16);
            login.Width = 190;
            login.MinHeight = 42;
            login.Margin = new Thickness(0, 0, 10, 0);
            pbuttons.Children.Add(login);
            var pcancel = Ui.Button("Отмена", CancelLobbyPassword, Ui.SecondaryButton, 16);
            pcancel.Width = 190;
            pcancel.MinHeight = 42;
            pbuttons.Children.Add(pcancel);
            pstack.Children.Add(pbuttons);
        }

        private static RadioButton MakeTimerRadio(string label, string groupName)
        {
            return new RadioButton
            {
                Content = label, GroupName = groupName, FontFamily = Ui.AppFont, FontSize = 13.5,
                Foreground = Ui.Solid(Ui.CText), Margin = new Thickness(0, 0, 16, 0), VerticalContentAlignment = VerticalAlignment.Center
            };
        }

        private void CreateRoomModifiersToggled()
        {
            if (_timerSettingsPanel != null)
            {
                _timerSettingsPanel.Visibility = _timerCheck != null && _timerCheck.IsChecked == true
                    ? Visibility.Visible : Visibility.Collapsed;
            }
            if (_catapultSettingsPanel != null) _catapultSettingsPanel.Visibility = Visibility.Collapsed;
            if (_createRoomError != null)
            {
                _createRoomError.Text = string.Empty;
            }
        }

        private void OpenCreateRoomForm()
        {
            OpenSetupPage(true);
        }

        private void OpenOfflineSetup()
        {
            OpenSetupPage(false);
        }

        private void OpenSetupPage(bool online)
        {
            if (_createRoomModal == null) return;
            _setupOnline = online;
            _roomNameBox.Text = string.Empty;
            _roomPasswordBox.Text = string.Empty;
            _createRoomError.Text = string.Empty;
            _timerCheck.IsChecked = false;
            _catapultCheck.IsChecked = false;
            _botCheck.IsChecked = false;
            _observerCheck.IsChecked = false;
            _observerCheck.Visibility = online ? Visibility.Visible : Visibility.Collapsed;
            _timer10Radio.IsChecked = true;
            CreateRoomModifiersToggled();
            _roomFieldsPanel.Visibility = online ? Visibility.Visible : Visibility.Collapsed;
            _setupOverline.Text = online ? "СОЗДАТЬ КОМНАТУ" : "ОФФЛАЙН ИГРА";
            _setupTitle.Text = online ? "Создать онлайн игру" : "Оффлайн игра";
            _setupActionButton.Content = online ? "Создать комнату" : "Начать игру";
            _createRoomModal.Visibility = Visibility.Visible;
            if (online) Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_createRoomModal != null && _createRoomModal.Visibility == Visibility.Visible)
                {
                    _roomNameBox.Focus();
                }
            }), System.Windows.Threading.DispatcherPriority.Input);
        }

        private void CloseCreateRoomForm()
        {
            if (_createRoomModal != null) _createRoomModal.Visibility = Visibility.Collapsed;
        }

        private void ConfirmCreateRoomForm()
        {
            string roomName, password, error;
            string rawName = _roomNameBox.Text ?? string.Empty;
            if (!_setupOnline || string.IsNullOrWhiteSpace(rawName))
            {
                rawName = _setupOnline ? "комната " + _nickname : "Локальная игра";
            }
            if (_setupOnline)
            {
                if (!RoomRules.TryNormalizeRoomName(rawName, out roomName, out error))
                {
                    _createRoomError.Text = error;
                    _roomNameBox.Focus();
                    return;
                }
            }
            else
            {
                roomName = "Локальная игра";
            }
            if (!_setupOnline) password = string.Empty;
            else if (!RoomRules.TryNormalizePassword(_roomPasswordBox.Text, out password, out error))
            {
                _createRoomError.Text = error;
                _roomPasswordBox.Focus();
                return;
            }
            int minutes = 10;
            if (_timer5Radio.IsChecked == true) minutes = 5;
            else if (_timer15Radio.IsChecked == true) minutes = 15;
            else if (_timer20Radio.IsChecked == true) minutes = 20;
            var settings = new RoomSettings
            {
                RoomName = roomName,
                Password = password,
                TimerEnabled = _timerCheck.IsChecked == true,
                TimerMinutes = minutes,
                CatapultEnabled = _catapultCheck.IsChecked == true,
                BotEnabled = _botCheck != null && _botCheck.IsChecked == true,
                ObserverEnabled = _setupOnline && _observerCheck != null && _observerCheck.IsChecked == true
            };
            CloseCreateRoomForm();
            if (_setupOnline) StartHosting(settings);
            else StartOfflineGame(settings);
        }

        // ───────────────────────── Запрос пароля при подключении ─────────────────────────

        private void ShowLobbyPasswordPrompt(string roomName, string error)
        {
            if (_passwordModal == null) return;
            _passwordRoomLabel.Text = "Комната «" + (string.IsNullOrEmpty(roomName) ? "Комната" : roomName) + "»";
            _passwordError.Text = error ?? string.Empty;
            _passwordError.Foreground = Ui.Solid(string.IsNullOrEmpty(error) ? Ui.CMuted : Ui.CRose);
            _passwordBox.Password = string.Empty;
            _passwordBox.IsEnabled = true;
            _passwordModal.Visibility = Visibility.Visible;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_passwordModal != null && _passwordModal.Visibility == Visibility.Visible)
                {
                    _passwordBox.Focus();
                }
            }), System.Windows.Threading.DispatcherPriority.Input);
        }

        private void HideLobbyPasswordPrompt()
        {
            if (_passwordModal != null) _passwordModal.Visibility = Visibility.Collapsed;
            if (_passwordBox != null)
            {
                _passwordBox.Password = string.Empty;
                _passwordBox.IsEnabled = true;
            }
            if (_passwordError != null) _passwordError.Text = string.Empty;
        }

        private void SubmitLobbyPassword()
        {
            if (_passwordBox == null || !_passwordBox.IsEnabled) return;
            string password = (_passwordBox.Password ?? string.Empty).Trim();
            if (password.Length == 0)
            {
                _passwordError.Foreground = Ui.Solid(Ui.CRose);
                _passwordError.Text = "Введите пароль комнаты";
                _passwordBox.Focus();
                return;
            }
            _passwordBox.IsEnabled = false;
            _passwordError.Foreground = Ui.Solid(Ui.CMuted);
            _passwordError.Text = "Проверяем пароль…";
            OnPasswordSubmitted(password);
        }

        private void CancelLobbyPassword()
        {
            if (_passwordBox != null) _passwordBox.IsEnabled = true;
            OnPasswordCancelled();
        }
    }
}
