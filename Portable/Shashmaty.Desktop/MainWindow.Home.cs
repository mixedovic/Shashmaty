using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Shashmaty.Core;
using Shashmaty.Net;

namespace Shashmaty.Desktop
{
    public partial class MainWindow
    {
        private Grid _settingsOverlay;
        private Grid _helpOverlay;
        private TextBox _settingsNickBox;
        private TextBlock _settingsNickError;
        private TextBlock _settingsScaleValue;
        private Slider _settingsScaleSlider;
        private TextBlock _settingsInterfaceScaleValue;
        private Slider _settingsInterfaceScaleSlider;
        private ScaleTransform _interfaceScaleTransform;
        private readonly Button[] _settingsKeyButtons = new Button[5];
        private int _settingsRebindIndex = -1;
        private int _scalePercent = 100;
        private int _interfaceScalePercent = 100;
        private Key _keyUp = Key.W;
        private Key _keyDown = Key.S;
        private Key _keyLeft = Key.A;
        private Key _keyRight = Key.D;
        private Key _keyShift = Key.LeftShift;
        private static readonly string[] KeyActionNames = { "Вверх", "Вниз", "Влево", "Вправо", "Не магнитить фигуру к ходу" };

        private static string DesktopSettingsFile
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Shashmaty");
                return Path.Combine(dir, "settings.txt");
            }
        }

        private void LoadDesktopSettings()
        {
            try
            {
                if (!File.Exists(DesktopSettingsFile)) return;
                foreach (string line in File.ReadAllLines(DesktopSettingsFile))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    string value = line.Substring(eq + 1).Trim();
                    Key parsed;
                    if (key == "scale" && int.TryParse(value, out int scale))
                    {
                        _scalePercent = Math.Clamp(scale, 80, 130);
                    }
                    else if (key == "uiScale" && int.TryParse(value, out int uiScale))
                    {
                        _interfaceScalePercent = Math.Clamp(uiScale, 80, 130);
                    }
                    else if (Enum.TryParse(value, true, out parsed) && parsed != Key.None)
                    {
                        if (key == "up") _keyUp = parsed;
                        else if (key == "down") _keyDown = parsed;
                        else if (key == "left") _keyLeft = parsed;
                        else if (key == "right") _keyRight = parsed;
                        else if (key == "shift") _keyShift = parsed;
                    }
                }
            }
            catch
            {
                // Настройки — удобство; при ошибке остаются значения по умолчанию.
            }
        }

        private void SaveDesktopSettings()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(DesktopSettingsFile));
                File.WriteAllLines(DesktopSettingsFile, new[]
                {
                    "up=" + _keyUp,
                    "down=" + _keyDown,
                    "left=" + _keyLeft,
                    "right=" + _keyRight,
                    "shift=" + _keyShift,
                    "scale=" + _scalePercent,
                    "uiScale=" + _interfaceScalePercent
                });
            }
            catch
            {
                // Настройки не критичны для партии.
            }
        }

        private Key GetSettingKey(int action)
        {
            switch (action)
            {
                case 0: return _keyUp;
                case 1: return _keyDown;
                case 2: return _keyLeft;
                case 3: return _keyRight;
                default: return _keyShift;
            }
        }

        private void SetSettingKey(int action, Key key)
        {
            switch (action)
            {
                case 0: _keyUp = key; break;
                case 1: _keyDown = key; break;
                case 2: _keyLeft = key; break;
                case 3: _keyRight = key; break;
                default: _keyShift = key; break;
            }
        }

        private static string KeyLabel(Key key)
        {
            switch (key)
            {
                case Key.LeftShift: return "Left Shift";
                case Key.RightShift: return "Right Shift";
                case Key.Space: return "Пробел";
                case Key.Up: return "↑";
                case Key.Down: return "↓";
                case Key.Left: return "←";
                case Key.Right: return "→";
                case Key.Enter: return "Enter";
                case Key.Escape: return "Esc";
                case Key.Back: return "Backspace";
                case Key.Tab: return "Tab";
                default: return key.ToString();
            }
        }

        private void RefreshSettingsKeyLabels()
        {
            for (int i = 0; i < _settingsKeyButtons.Length; i++)
            {
                if (_settingsKeyButtons[i] == null) continue;
                _settingsKeyButtons[i].Content = i == _settingsRebindIndex ? "Нажмите клавишу…" : KeyLabel(GetSettingKey(i));
            }
        }

        private bool HandleSettingsKeyDown(KeyEventArgs e)
        {
            if (_settingsOverlay == null || _settingsOverlay.Visibility != Visibility.Visible || _settingsRebindIndex < 0)
            {
                return false;
            }
            int action = _settingsRebindIndex;
            e.Handled = true;
            if (e.Key == Key.Escape)
            {
                _settingsRebindIndex = -1;
                RefreshSettingsKeyLabels();
                return true;
            }
            Key chosen = e.Key == Key.System ? e.SystemKey : e.Key;
            if (chosen == Key.None) return true;
            // Если клавиша уже назначена другому действию, меняем назначения местами.
            for (int i = 0; i < 5; i++)
            {
                if (i != action && GetSettingKey(i) == chosen)
                {
                    Key previous = GetSettingKey(action);
                    SetSettingKey(i, previous);
                    break;
                }
            }
            SetSettingKey(action, chosen);
            _settingsRebindIndex = -1;
            RefreshSettingsKeyLabels();
            SaveDesktopSettings();
            return true;
        }

        private void ShowSettings()
        {
            if (_settingsOverlay == null) return;
            if (_helpOverlay != null) _helpOverlay.Visibility = Visibility.Collapsed;
            _settingsRebindIndex = -1;
            _settingsNickBox.Text = _nickname;
            _settingsNickError.Text = string.Empty;
            _settingsScaleSlider.Value = _scalePercent;
            _settingsScaleValue.Text = _scalePercent + "%";
            _settingsInterfaceScaleSlider.Value = _interfaceScalePercent;
            _settingsInterfaceScaleValue.Text = _interfaceScalePercent + "%";
            RefreshSettingsKeyLabels();
            _settingsOverlay.Visibility = Visibility.Visible;
        }

        private void HideSettings()
        {
            _settingsRebindIndex = -1;
            if (_settingsOverlay != null) _settingsOverlay.Visibility = Visibility.Collapsed;
        }

        private void ShowHelp()
        {
            if (_helpOverlay == null) return;
            if (_settingsOverlay != null) _settingsOverlay.Visibility = Visibility.Collapsed;
            _helpOverlay.Visibility = Visibility.Visible;
        }

        private void HideHelp()
        {
            if (_helpOverlay != null) _helpOverlay.Visibility = Visibility.Collapsed;
        }

        private void SaveSettingsNickname()
        {
            string nick, error;
            if (!NicknameRules.TryNormalize(_settingsNickBox.Text, out nick, out error))
            {
                _settingsNickError.Foreground = Ui.Solid(Ui.CRose);
                _settingsNickError.Text = error ?? "Некорректный логин.";
                return;
            }
            _nickname = nick;
            SaveNickname(nick);
            _settingsNickBox.Text = nick;
            _settingsNickError.Foreground = Ui.Solid(Ui.CMint);
            _settingsNickError.Text = "Сохранено";
        }

        private void OnScaleSliderChanged(double value)
        {
            _scalePercent = Math.Clamp((int)Math.Round(value), 80, 130);
            if (_settingsScaleValue != null) _settingsScaleValue.Text = _scalePercent + "%";
            if (_board != null) _board.SetDefaultZoomPercent(_scalePercent);
            SaveDesktopSettings();
        }

        /// <summary>Масштабирует весь интерфейс (включая доску) в пределах 80–130%.</summary>
        private void ApplyInterfaceScale()
        {
            if (_root == null) return;
            double scale = Math.Clamp(_interfaceScalePercent, 80, 130) / 100.0;
            FrameworkElement host = VisualTreeHelper.GetParent(_root) as FrameworkElement;
            double hostW = host != null && host.ActualWidth > 1 ? host.ActualWidth : ActualWidth;
            double hostH = host != null && host.ActualHeight > 1 ? host.ActualHeight : ActualHeight;
            if (hostW < 1 || hostH < 1) return;
            if (_interfaceScaleTransform == null)
            {
                _interfaceScaleTransform = new ScaleTransform(1, 1);
                _root.LayoutTransform = _interfaceScaleTransform;
            }
            _interfaceScaleTransform.ScaleX = scale;
            _interfaceScaleTransform.ScaleY = scale;
            // Логический размер уменьшаем обратно пропорционально масштабу, чтобы
            // увеличенный интерфейс оставался целиком в пределах окна, без прокрутки.
            _root.Width = hostW / scale;
            _root.Height = hostH / scale;
            _root.HorizontalAlignment = HorizontalAlignment.Center;
            _root.VerticalAlignment = VerticalAlignment.Center;
        }

        private void OnInterfaceScaleSliderChanged(double value)
        {
            _interfaceScalePercent = Math.Clamp((int)Math.Round(value), 80, 130);
            if (_settingsInterfaceScaleValue != null) _settingsInterfaceScaleValue.Text = _interfaceScalePercent + "%";
            ApplyInterfaceScale();
            SaveDesktopSettings();
        }

        private void BuildSettingsAndHelp()
        {
            // Скрытые поля совместимости для старого автопрогона; на новом главном экране логин меняется в настройках.
            if (_nickBox == null) _nickBox = Ui.TextBox(string.Empty, 16, 18);
            if (_nickError == null) _nickError = Ui.Text(string.Empty, 13, Ui.CRose);
            // Полноэкранные страницы «Настройки» и «Справка» поверх главного экрана.
            _settingsOverlay = new Grid { Background = Ui.Solid("#02050B", 0.90), Visibility = Visibility.Collapsed };
            Panel.SetZIndex(_settingsOverlay, 150);
            _root.Children.Add(_settingsOverlay);
            var settingsCard = new Border
            {
                Width = 960, MaxHeight = 800, Background = Ui.Solid("#0D1A2E"),
                BorderBrush = Ui.Solid(Ui.CGold, 0.86), BorderThickness = new Thickness(1.6),
                CornerRadius = new CornerRadius(20), Padding = new Thickness(30, 24, 30, 22),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            _settingsOverlay.Children.Add(settingsCard);
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            settingsCard.Child = scroll;
            var s = new StackPanel();
            scroll.Content = s;
            s.Children.Add(Ui.GoldLabel("НАСТРОЙКИ", 12));
            var st = Ui.Text("Настройки", 34, Ui.CText, FontWeights.Bold);
            st.Margin = new Thickness(0, 2, 0, 12);
            s.Children.Add(st);

            s.Children.Add(Ui.GoldLabel("ЛОГИН", 11.5));
            var nickRow = new Grid { Margin = new Thickness(0, 5, 0, 0) };
            nickRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            nickRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _settingsNickBox = Ui.TextBox(string.Empty, 16, 18);
            _settingsNickBox.MinHeight = 42;
            nickRow.Children.Add(_settingsNickBox);
            var nickSave = Ui.Button("Сохранить", SaveSettingsNickname, Ui.SecondaryButton, 15);
            nickSave.MinHeight = 42;
            nickSave.MinWidth = 150;
            nickSave.Margin = new Thickness(10, 0, 0, 0);
            Grid.SetColumn(nickSave, 1);
            nickRow.Children.Add(nickSave);
            s.Children.Add(nickRow);
            _settingsNickError = Ui.Text(string.Empty, 13, Ui.CMuted);
            _settingsNickError.Margin = new Thickness(0, 4, 0, 8);
            s.Children.Add(_settingsNickError);

            s.Children.Add(Ui.GoldLabel("МАСШТАБ ИНТЕРФЕЙСА", 11.5));
            var interfaceScaleRow = new Grid { Margin = new Thickness(0, 5, 0, 12) };
            interfaceScaleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            interfaceScaleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _settingsInterfaceScaleSlider = new Slider { Minimum = 80, Maximum = 130, TickFrequency = 5, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            _settingsInterfaceScaleSlider.ValueChanged += (sender, args) => OnInterfaceScaleSliderChanged(args.NewValue);
            interfaceScaleRow.Children.Add(_settingsInterfaceScaleSlider);
            _settingsInterfaceScaleValue = Ui.Text("100%", 18, Ui.CGoldBright, FontWeights.Bold, align: TextAlignment.Right);
            _settingsInterfaceScaleValue.Width = 70;
            Grid.SetColumn(_settingsInterfaceScaleValue, 1);
            interfaceScaleRow.Children.Add(_settingsInterfaceScaleValue);
            s.Children.Add(interfaceScaleRow);

            s.Children.Add(Ui.GoldLabel("МАСШТАБ ПОЛЯ", 11.5));
            var scaleRow = new Grid { Margin = new Thickness(0, 5, 0, 12) };
            scaleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            scaleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _settingsScaleSlider = new Slider { Minimum = 80, Maximum = 130, TickFrequency = 5, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            _settingsScaleSlider.ValueChanged += (sender, args) => OnScaleSliderChanged(args.NewValue);
            scaleRow.Children.Add(_settingsScaleSlider);
            _settingsScaleValue = Ui.Text("100%", 18, Ui.CGoldBright, FontWeights.Bold, align: TextAlignment.Right);
            _settingsScaleValue.Width = 70;
            Grid.SetColumn(_settingsScaleValue, 1);
            scaleRow.Children.Add(_settingsScaleValue);
            s.Children.Add(scaleRow);

            s.Children.Add(Ui.GoldLabel("КЛАВИШИ УПРАВЛЕНИЯ (WINDOWS)", 11.5));
            for (int i = 0; i < 5; i++)
            {
                int action = i;
                var row = new Grid { Margin = new Thickness(0, 5, 0, 0) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });
                var label = Ui.Text(KeyActionNames[i], 17, Ui.CTextSoft, FontWeights.SemiBold);
                label.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(label);
                var button = Ui.Button(KeyLabel(GetSettingKey(i)), () =>
                {
                    _settingsRebindIndex = action;
                    RefreshSettingsKeyLabels();
                }, Ui.OutlineButton, 15);
                button.MinHeight = 40;
                Grid.SetColumn(button, 1);
                row.Children.Add(button);
                _settingsKeyButtons[i] = button;
                s.Children.Add(row);
            }
            var keyHint = Ui.Text("Нажмите кнопку действия, затем нужную клавишу. Esc — отмена.", 12.5, Ui.CMuted);
            keyHint.Margin = new Thickness(0, 6, 0, 12);
            s.Children.Add(keyHint);

            var back = Ui.Button("Готово", HideSettings, Ui.PrimaryButton, 19);
            back.MinHeight = 50;
            back.MaxWidth = 300;
            back.HorizontalAlignment = HorizontalAlignment.Left;
            s.Children.Add(back);

            _helpOverlay = new Grid { Background = Ui.Solid("#02050B", 0.90), Visibility = Visibility.Collapsed };
            Panel.SetZIndex(_helpOverlay, 151);
            _root.Children.Add(_helpOverlay);
            var helpCard = new Border
            {
                Width = 1080, MaxHeight = 810, Background = Ui.Solid("#0D1A2E"),
                BorderBrush = Ui.Solid(Ui.CGold, 0.86), BorderThickness = new Thickness(1.6),
                CornerRadius = new CornerRadius(20), Padding = new Thickness(34, 24, 34, 20),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            _helpOverlay.Children.Add(helpCard);
            var helpScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            helpCard.Child = helpScroll;
            var help = new StackPanel();
            helpScroll.Content = help;
            AddHelpSection(help, "О программе", HelpAbout());
            AddHelpSection(help, "Об игре", HelpGame());
            AddHelpSection(help, "Правила игры", HelpRules());
            AddHelpSection(help, "Комбинации клавиш", HelpKeys());
            var closeHelp = Ui.Button("Закрыть", HideHelp, Ui.PrimaryButton, 18);
            closeHelp.MinHeight = 48;
            closeHelp.MaxWidth = 260;
            closeHelp.HorizontalAlignment = HorizontalAlignment.Left;
            closeHelp.Margin = new Thickness(0, 8, 0, 0);
            help.Children.Add(closeHelp);
        }

        private static void AddHelpSection(Panel parent, string title, string body)
        {
            var heading = Ui.Text(title, 24, Ui.CGoldBright, FontWeights.Bold);
            heading.Margin = new Thickness(0, 12, 0, 4);
            parent.Children.Add(heading);
            var text = Ui.Text(body, 15, Ui.CTextSoft, wrap: true);
            text.LineHeight = 22;
            parent.Children.Add(text);
        }

        private static string HelpAbout()
        {
            string version = typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";
            return "Шашматы V" + version + "\nАвтор mixed!\nСделано с помощью Deepseek Harness";
        }

        private static string HelpGame()
        {
            return "• Гибрид шахмат и русских шашек на доске 8×12.\n" +
                   "• У каждого игрока 16 шахматных фигур и 8 шашек. Светлые ходят первыми.\n" +
                   "• Цель — первым набрать 2 очка. Очко дают падение короля соперника (взят дамкой/катапультой или получил мат) и отсутствие у соперника шашек при наличии своих. При счёте 1:1 — ничья.\n" +
                   "• Режимы: оффлайн за одним устройством и LAN-игра по локальной сети.";
        }

        private static string HelpRules()
        {
            return "• Шахматные фигуры бьют только шахматные. Обычные шашки — только шашки. Дамка бьёт и шашки, и шахматные фигуры.\n" +
                   "• Шашки физически блокируют шахматные линии, но не являются для них целью взятия (конь перепрыгивает).\n" +
                   "• Обычная шашка тихо ходит на одну клетку по диагонали вперёд, бьёт вперёд и назад. Дамка ходит и бьёт по диагонали на любое расстояние и садится на любую свободную клетку за взятой фигурой.\n" +
                   "• Обязательное взятие: конкретная шашка или дамка с доступным безопасным взятием обязана бить. Остальные фигуры не ограничены. Серия взятий продолжается до конца; на последнем ряду шашка становится дамкой.\n" +
                   "• Шахматы: рокировка, взятие на проходе, превращение пешки, шах, мат, пат.\n" +
                   "• Защита короля обязательна: нельзя оставлять короля под боем. Под шахом — только ответы, снимающие шах. Король не идёт на атакованное поле. Рокировка запрещена из-под шаха, через битое поле и на битое поле. Дамка даёт шах, обычные шашки короля не атакуют.\n" +
                   "• Король пал (взят дамкой или катапультой, либо получил мат — шах без легальных ходов) — +1 очко стороне, у которой король остался. У соперника не осталось шашек — +1 очко стороне, у которой шашки остались.\n" +
                   "• При 0:0 очко за короля начинает новый раунд: 1:0. Очко за шашки доску не сбрасывает. Кто первым набрал 2 очка — победил; при 1:1 — ничья.\n" +
                   "• Пат — ничья. Истечение времени — ничья.\n" +
                   "• Катапульта: зарядите свою шашку у катапульты; выстрел — до 8 клеток. Пустая клетка — приземление; фигура противника — обе уничтожаются; своя фигура — приземление на ближайшую свободную клетку перед ней. Обычная шашка заряжается один раз, дамка — повторно. Выстрел, оставляющий своего короля под боем, запрещён.\n" +
                   "• LAN: хозяин играет светлыми, гость — тёмными. Ходы, очки и катапульта синхронизируются.";
        }

        private static string HelpKeys()
        {
            return "• ПК: ЛКМ по клетке — выбрать; W A S D — вести фигуру; Shift — не магнитить фигуру к ходу; колесо мыши над полем — масштаб.\n" +
                   "• ПК, катапульта: наведите мышь на клетку-цель и кликните ЛКМ.\n" +
                   "• Android: тап по клетке — выбрать; провести одним пальцем — вести фигуру.\n" +
                   "• Android: два пальца — масштаб и поворот поля; прицеливание катапультой — коснуться заряженной катапульты, вести палец к цели, отпустить — выстрел.\n" +
                   "• Enter — отправить сообщение в чате или подтвердить поле. Esc — выйти из поля чата, закрыть запрос пароля.\n" +
                   "• Клавиши движения и Shift меняются в «Настройках» (Windows). Там же меняются логин, масштаб интерфейса и масштаб поля.";
        }

        // ── Главный экран: четыре крупные кнопки ──
        private Grid BuildMainMenuScreen()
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
            stack.Children.Add(new TextBlock
            {
                Text = "ШАШМАТЫ", FontFamily = Ui.AppFont, FontSize = 76, FontWeight = FontWeights.Bold,
                Foreground = Ui.Solid(Ui.CText), Margin = new Thickness(-3, 16, 0, 0)
            });
            var accent = new Border
            {
                Width = 86, Height = 4, CornerRadius = new CornerRadius(2), Background = Ui.Solid(Ui.CGoldBright),
                HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(2, 8, 0, 26)
            };
            stack.Children.Add(accent);

            var buttons = new StackPanel { Width = 520, HorizontalAlignment = HorizontalAlignment.Left };
            stack.Children.Add(buttons);
            var offline = Ui.Button("Оффлайн игра", OpenOfflineSetup, Ui.PrimaryButton, 24);
            offline.MinHeight = 76;
            buttons.Children.Add(offline);
            var network = Ui.Button("Найти сетевую игру", () => ShowLobby(string.Empty, false), Ui.OutlineButton, 24);
            network.MinHeight = 76;
            network.Margin = new Thickness(0, 12, 0, 0);
            buttons.Children.Add(network);
            var settings = Ui.Button("Настройки", ShowSettings, Ui.SecondaryButton, 24);
            settings.MinHeight = 76;
            settings.Margin = new Thickness(0, 12, 0, 0);
            buttons.Children.Add(settings);
            var help = Ui.Button("Справка", ShowHelp, Ui.GhostButton, 24);
            help.MinHeight = 76;
            help.Margin = new Thickness(0, 12, 0, 0);
            buttons.Children.Add(help);

            var version = Ui.Text("V" + (typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "1.0.0") + "  ·  Windows", 13, Ui.CMuted, align: TextAlignment.Left);
            version.Margin = new Thickness(0, 24, 0, 0);
            stack.Children.Add(version);

            var previewHost = new Grid { Background = Ui.Solid("#050913") };
            _previewBoard = new BoardElement { Decorative = true, IsHitTestVisible = false };
            previewHost.Children.Add(_previewBoard);
            Grid.SetColumn(previewHost, 1);
            root.Children.Add(previewHost);
            return root;
        }

        // ── Экран «Найти сетевую игру»: подключение / создание / автопоиск ──
        private Grid BuildNetworkScreen()
        {
            var root = new Grid { Background = Ui.Linear(Ui.Hex("#0A162A"), Ui.Hex("#050912"), 90) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            var header = new Grid { Margin = new Thickness(38, 24, 38, 8) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var back = Ui.Button("← Назад", ShowLogin, Ui.GhostButton, 15);
            back.MinHeight = 42;
            back.MinWidth = 130;
            header.Children.Add(back);
            var title = Ui.Text("СЕТЕВАЯ ИГРА", 34, Ui.CText, FontWeights.Bold);
            title.VerticalAlignment = VerticalAlignment.Center;
            title.HorizontalAlignment = HorizontalAlignment.Center;
            Grid.SetColumn(title, 1);
            header.Children.Add(title);
            _lobbyUserText = Ui.Text("Вы: —", 15, Ui.CText, FontWeights.SemiBold, align: TextAlignment.Right);
            _lobbyUserText.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(_lobbyUserText, 2);
            header.Children.Add(_lobbyUserText);
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            var content = new Grid { Margin = new Thickness(38, 10, 38, 26) };
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(content, 1);
            root.Children.Add(content);

            Border Card()
            {
                return new Border
                {
                    Background = Ui.Solid("#0D182B", 0.98), BorderBrush = Ui.Solid(Ui.CBorder),
                    BorderThickness = new Thickness(1.3), CornerRadius = new CornerRadius(20),
                    Padding = new Thickness(26, 24, 26, 24), Margin = new Thickness(8, 0, 8, 0)
                };
            }

            // Слева — подключение по IP и порту.
            var left = Card();
            Grid.SetColumn(left, 0);
            content.Children.Add(left);
            var ls = new StackPanel();
            left.Child = ls;
            ls.Children.Add(Ui.GoldLabel("ПОДКЛЮЧЕНИЕ ПО IP", 12));
            var lt = Ui.Text("Подключиться по IP", 27, Ui.CText, FontWeights.Bold);
            lt.Margin = new Thickness(0, 4, 0, 18);
            ls.Children.Add(lt);
            ls.Children.Add(Ui.Text("IP-адрес хоста", 14, Ui.CMuted));
            _lobbyIpBox = Ui.TextBox(string.Empty, 64, 17);
            _lobbyIpBox.MinHeight = 46;
            _lobbyIpBox.Margin = new Thickness(0, 5, 0, 12);
            ls.Children.Add(_lobbyIpBox);
            ls.Children.Add(Ui.Text("Порт", 14, Ui.CMuted));
            _lobbyPortBox = Ui.TextBox("7777", 5, 17);
            _lobbyPortBox.MinHeight = 46;
            _lobbyPortBox.Margin = new Thickness(0, 5, 0, 14);
            ls.Children.Add(_lobbyPortBox);
            _joinButton = Ui.Button("Подключиться", JoinClicked, Ui.PrimaryButton, 20);
            _joinButton.MinHeight = 56;
            ls.Children.Add(_joinButton);
            _lobbyStatus = Ui.Text(string.Empty, 15, Ui.CMuted, wrap: true);
            _lobbyStatus.Margin = new Thickness(0, 14, 0, 0);
            ls.Children.Add(_lobbyStatus);

            // Посередине — создание онлайн-игры.
            var middle = Card();
            Grid.SetColumn(middle, 1);
            content.Children.Add(middle);
            var ms = new StackPanel();
            middle.Child = ms;
            ms.Children.Add(Ui.GoldLabel("СОЗДАТЬ ОНЛАЙН ИГРУ", 12));
            var mt = Ui.Text("Создать комнату", 27, Ui.CText, FontWeights.Bold);
            mt.Margin = new Thickness(0, 4, 0, 20);
            ms.Children.Add(mt);
            _hostButton = Ui.Button("Создать онлайн игру", OpenCreateRoomForm, Ui.OutlineButton, 20);
            _hostButton.MinHeight = 56;
            ms.Children.Add(_hostButton);

            // Справа — автопоиск в локальной сети.
            var right = Card();
            Grid.SetColumn(right, 2);
            content.Children.Add(right);
            var rs = new StackPanel();
            right.Child = rs;
            rs.Children.Add(Ui.GoldLabel("АВТОПОИСК В ЛОКАЛЬНОЙ СЕТИ", 12));
            var rt = Ui.Text("Комнаты рядом", 27, Ui.CText, FontWeights.Bold);
            rt.Margin = new Thickness(0, 4, 0, 16);
            rs.Children.Add(rt);
            _lobbyDiscoverEmpty = Ui.Text("Ищем комнаты…", 16, Ui.CMuted, wrap: true);
            _lobbyDiscoverEmpty.Margin = new Thickness(0, 0, 0, 8);
            rs.Children.Add(_lobbyDiscoverEmpty);
            _lobbyDiscoveredRows = new StackPanel();
            rs.Children.Add(_lobbyDiscoveredRows);
            _lobbyDiscoverMore = Ui.Text(string.Empty, 13, Ui.CMuted, wrap: true);
            _lobbyDiscoverMore.Margin = new Thickness(0, 6, 0, 0);
            rs.Children.Add(_lobbyDiscoverMore);

            // Оверлей ожидания/подключения.
            _lobbyWaitOverlay = new Border
            {
                Background = Ui.Solid("#0D192D"), BorderBrush = Ui.Solid(Ui.CBorder), BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(20), Visibility = Visibility.Collapsed, Padding = new Thickness(30)
            };
            Panel.SetZIndex(_lobbyWaitOverlay, 20);
            Grid.SetColumnSpan(_lobbyWaitOverlay, 3);
            content.Children.Add(_lobbyWaitOverlay);
            var waitStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, MaxWidth = 520 };
            _lobbyWaitOverlay.Child = waitStack;
            _lobbyWaitBadge = Ui.Text("LAN", 22, Ui.CGoldBright, FontWeights.Bold, align: TextAlignment.Center);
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
            _lobbyWaitBody = Ui.Text(string.Empty, 15, Ui.CTextSoft, wrap: true, align: TextAlignment.Center);
            _lobbyWaitBody.LineHeight = 23;
            _lobbyWaitBody.Margin = new Thickness(0, 18, 0, 0);
            waitStack.Children.Add(_lobbyWaitBody);
            _lobbyWaitCancel = Ui.Button("Отменить", OnCancelNetworkClicked, Ui.GhostButton, 17);
            _lobbyWaitCancel.Width = 240;
            _lobbyWaitCancel.MinHeight = 46;
            _lobbyWaitCancel.Margin = new Thickness(0, 24, 0, 0);
            waitStack.Children.Add(_lobbyWaitCancel);

            BuildLobbyModals(_root);
            return root;
        }
    }
}
