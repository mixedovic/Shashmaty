using System;
using System.Collections.Generic;
using Shashmaty.Net;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Shashmaty.View
{
    /// <summary>Настройки Unity-клиента: логин, масштаб поля, переназначение клавиш Windows.</summary>
    public sealed class SettingsScreen
    {
        public readonly RectTransform Root;
        private readonly Action<string> _onNicknameSaved;
        private readonly Action _onUiScaleChanged;
        private readonly string[] _actionNames = { "Вверх", "Вниз", "Влево", "Вправо", "Shift — не магнитить фигуру к ходу" };
        private readonly Button[] _keyButtons = new Button[5];
        private readonly Text[] _keyTexts = new Text[5];
        private InputField _nickField;
        private Text _nickMessage;
        private Text _scaleValue;
        private Text _uiScaleValue;
        private int _captureAction = -1;
        private int _scalePercent;
        private int _uiScalePercent = 100;

        public SettingsScreen(RectTransform canvasRoot, Action<string> onNicknameSaved, Action onUiScaleChanged = null)
        {
            _onNicknameSaved = onNicknameSaved;
            _onUiScaleChanged = onUiScaleChanged;
            Root = UiKit.StretchFull(UiKit.AddRect("SettingsScreen", canvasRoot));
            Build();
            Root.gameObject.SetActive(false);
        }

        private void Build()
        {
            RectTransform dim = UiKit.StretchFull(UiKit.AddRect("Veil", Root));
            Image image = UiKit.AddImage(dim, Theme.Alpha(Theme.Ink, 0.86f), true, false);
            image.sprite = null;
            RectTransform card = UiKit.CreateCard(Root, "SettingsCard", 400f, 105f, 1120f, 870f,
                Theme.Hex("#0D1A2E"), Theme.Alpha(Theme.Gold, 0.86f), 1.7f);
            UiKit.CreateLabel(card, "SettingsTitle", 36f, 26f, 700f, 46f, "НАСТРОЙКИ", 34, Theme.Text,
                TextAnchor.MiddleLeft, FontStyle.Bold);

            UiKit.CreateLabel(card, "NickLabel", 36f, 88f, 500f, 24f, "ЛОГИН", 15, Theme.Gold,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            _nickField = UiKit.MakeInputField(card, "NickField", 36f, 116f, 600f, 56f,
                "Логин", string.Empty, 16, 22);
            UiKit.MakeButton(card, "SaveNick", 652f, 116f, 220f, 56f, "Сохранить",
                SaveNickname, ButtonStyle.Secondary, 20);
            _nickMessage = UiKit.CreateLabel(card, "NickMessage", 890f, 116f, 200f, 56f, string.Empty,
                16, Theme.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, true);

            UiKit.CreateLabel(card, "UiScaleLabel", 36f, 196f, 500f, 26f, "МАСШТАБ ИНТЕРФЕЙСА", 15, Theme.Gold,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.MakeButton(card, "UiScaleMinus", 36f, 232f, 70f, 56f, "−",
                () => ChangeUiScale(-5), ButtonStyle.Secondary, 26);
            _uiScaleValue = UiKit.CreateLabel(card, "UiScaleValue", 118f, 232f, 180f, 56f, "100%", 26,
                Theme.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.MakeButton(card, "UiScalePlus", 310f, 232f, 70f, 56f, "+",
                () => ChangeUiScale(5), ButtonStyle.Secondary, 26);
            UiKit.MakeButton(card, "UiScaleReset", 400f, 232f, 200f, 56f, "Сбросить",
                () => ChangeUiScale(100 - _uiScalePercent), ButtonStyle.Ghost, 18);

            UiKit.CreateLabel(card, "ScaleLabel", 36f, 310f, 500f, 26f, "МАСШТАБ ПОЛЯ", 15, Theme.Gold,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.MakeButton(card, "ScaleMinus", 36f, 346f, 70f, 56f, "−",
                () => ChangeScale(-5), ButtonStyle.Secondary, 26);
            _scaleValue = UiKit.CreateLabel(card, "ScaleValue", 118f, 346f, 180f, 56f, "100%", 26,
                Theme.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.MakeButton(card, "ScalePlus", 310f, 346f, 70f, 56f, "+",
                () => ChangeScale(5), ButtonStyle.Secondary, 26);
            UiKit.MakeButton(card, "ScaleReset", 400f, 346f, 200f, 56f, "Сбросить",
                () => ChangeScale(100 - _scalePercent), ButtonStyle.Ghost, 18);

            bool windows = Application.platform == RuntimePlatform.WindowsEditor ||
                           Application.platform == RuntimePlatform.WindowsPlayer;
            if (windows)
            {
                UiKit.CreateLabel(card, "KeysLabel", 36f, 424f, 700f, 26f,
                    "КЛАВИШИ УПРАВЛЕНИЯ (WINDOWS)", 15, Theme.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
                for (int i = 0; i < 5; i++)
                {
                    int action = i;
                    float y = 460f + i * 62f;
                    UiKit.CreateLabel(card, "KeyAction" + i, 36f, y, 500f, 52f, _actionNames[i], 21,
                        Theme.TextSoft, TextAnchor.MiddleLeft, FontStyle.Normal);
                    _keyButtons[i] = UiKit.MakeButton(card, "KeyButton" + i, 760f, y, 320f, 52f,
                        GameSettings.GetActionKey(i).ToString(), () => BeginCapture(action),
                        ButtonStyle.GoldOutline, 19);
                    _keyTexts[i] = _keyButtons[i].GetComponentInChildren<Text>();
                }
                UiKit.CreateLabel(card, "KeyHint", 36f, 770f, 980f, 26f,
                    "Нажмите кнопку действия, затем нужную клавишу. Esc — отмена.", 16, Theme.Muted);
            }
            UiKit.MakeButton(card, "SettingsClose", 860f, 810f, 220f, 56f, "Готово",
                Hide, ButtonStyle.Primary, 22);
        }

        public void Show(string nickname)
        {
            _captureAction = -1;
            _nickField.text = nickname ?? string.Empty;
            _nickMessage.text = string.Empty;
            _scalePercent = GameSettings.ScalePercent;
            _uiScalePercent = GameSettings.UiScalePercent;
            RefreshScale();
            RefreshUiScale();
            RefreshKeys();
            Root.gameObject.SetActive(true);
            Root.SetAsLastSibling();
        }

        public void Hide()
        {
            _captureAction = -1;
            Root.gameObject.SetActive(false);
        }

        private void SaveNickname()
        {
            string nick, error;
            if (!NicknameRules.TryNormalize(_nickField.text, out nick, out error))
            {
                _nickMessage.color = Theme.Rose;
                _nickMessage.text = error ?? "Некорректный логин.";
                return;
            }
            _nickField.text = nick;
            _nickMessage.color = Theme.Mint;
            _nickMessage.text = "Сохранено";
            if (_onNicknameSaved != null) _onNicknameSaved(nick);
        }

        private void ChangeScale(int delta)
        {
            _scalePercent = Mathf.Clamp(_scalePercent + delta, 80, 130);
            GameSettings.SetScalePercent(_scalePercent);
            RefreshScale();
        }

        private void RefreshScale()
        {
            if (_scaleValue != null) _scaleValue.text = _scalePercent + "%";
        }

        private void ChangeUiScale(int delta)
        {
            _uiScalePercent = Mathf.Clamp(_uiScalePercent + delta, GameSettings.UiScaleMin, GameSettings.UiScaleMaximum);
            GameSettings.SetUiScalePercent(_uiScalePercent);
            RefreshUiScale();
            if (_onUiScaleChanged != null) _onUiScaleChanged();
        }

        private void RefreshUiScale()
        {
            if (_uiScaleValue != null) _uiScaleValue.text = _uiScalePercent + "%";
        }

        private void BeginCapture(int action)
        {
            _captureAction = action;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            RefreshKeys();
        }

        private void RefreshKeys()
        {
            for (int i = 0; i < 5; i++)
            {
                if (_keyTexts[i] == null) continue;
                _keyTexts[i].text = _captureAction == i
                    ? "Нажмите клавишу…"
                    : KeyLabel(GameSettings.GetActionKey(i));
            }
        }

        private static string KeyLabel(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.LeftShift: return "Left Shift";
                case KeyCode.RightShift: return "Right Shift";
                case KeyCode.Space: return "Пробел";
                case KeyCode.UpArrow: return "↑";
                case KeyCode.DownArrow: return "↓";
                case KeyCode.LeftArrow: return "←";
                case KeyCode.RightArrow: return "→";
                case KeyCode.Return: return "Enter";
                case KeyCode.Backspace: return "Backspace";
                default: return key.ToString();
            }
        }

        /// <summary>Вызывается GameApp.Update: ловит следующую клавишу после нажатия «Назначить».</summary>
        public void Tick()
        {
            if (!Root.gameObject.activeSelf || _captureAction < 0) return;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                _captureAction = -1;
                RefreshKeys();
                return;
            }
            foreach (KeyCode key in Enum.GetValues(typeof(KeyCode)))
            {
                if ((int)key <= 0 || (int)key >= 323) continue; // только клавиатура, без мыши/геймпада
                if (!Input.GetKeyDown(key)) continue;
                int action = _captureAction;
                _captureAction = -1;
                GameSettings.SetActionKey(action, key);
                RefreshKeys();
                return;
            }
        }
    }

    /// <summary>Справка из четырёх разделов; открывается с главного меню и не мешает партии.</summary>
    public sealed class HelpScreen
    {
        public readonly RectTransform Root;

        public HelpScreen(RectTransform canvasRoot)
        {
            Root = UiKit.StretchFull(UiKit.AddRect("HelpScreen", canvasRoot));
            Build();
            Root.gameObject.SetActive(false);
        }

        private void Build()
        {
            RectTransform dim = UiKit.StretchFull(UiKit.AddRect("Veil", Root));
            Image image = UiKit.AddImage(dim, Theme.Alpha(Theme.Ink, 0.86f), true, false);
            image.sprite = null;
            RectTransform card = UiKit.CreateCard(Root, "HelpCard", 150f, 20f, 1620f, 1040f,
                Theme.Hex("#0D1A2E"), Theme.Alpha(Theme.Gold, 0.86f), 1.7f);
            UiKit.CreateLabel(card, "HelpTitle", 48f, 24f, 900f, 48f, "СПРАВКА", 34, Theme.Text,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.MakeButton(card, "HelpClose", 1360f, 24f, 212f, 52f, "Закрыть",
                Hide, ButtonStyle.Primary, 20);

            Section(card, "About", 48f, 84f, "О программе",
                "Шашматы V" + Application.version + "\nАвтор mixed!\nСделано с помощью Deepseek Harness", 92f);
            Section(card, "Game", 48f, 228f, "Об игре",
                "• Гибрид шахмат и русских шашек на доске 8×12.\n" +
                "• У каждого игрока 16 шахматных фигур и 8 шашек; светлые ходят первыми.\n" +
                "• Цель — первым набрать 2 очка: очко за короля (король соперника пал или получил мат) и очко за шашки (у соперника их не осталось). При счёте 1:1 — ничья.\n" +
                "• Режимы: оффлайн за одним устройством и LAN-игра по локальной сети.", 128f, 17);
            Section(card, "Rules", 48f, 408f, "Правила игры",
                "• Шахматные фигуры бьют только шахматные; обычные шашки — только шашки; дамка — и шашки, и шахматные фигуры. Шашки блокируют линии (конь перепрыгивает).\n" +
                "• Шашка ходит на клетку вперёд, бьёт вперёд и назад. Дамка ходит и бьёт по диагонали на любое расстояние и садится на любую свободную клетку за взятой фигурой.\n" +
                "• Обязательное взятие: конкретная шашка или дамка с безопасным взятием обязана бить; остальные фигуры не ограничены. Серия взятий — до конца; на последнем ряду шашка становится дамкой.\n" +
                "• Шахматы: рокировка, взятие на проходе, превращение пешки, шах, мат, пат. Нельзя оставлять короля под боем: под шахом — только ответы, снимающие шах. Король не идёт на атакованное поле; рокировка запрещена из-под шаха, через битое поле и на битое поле. Дамка даёт шах, обычные шашки — нет.\n" +
                "• Король соперника пал (взят дамкой/катапультой или получил мат) — +1 очко; у соперника закончились шашки — +1 очко. При 0:0 очко за короля начинает новый раунд 1:0. Кто первым набрал 2 очка — победил; при 1:1 — ничья. Пат и истечение времени — ничья.\n" +
                "• Катапульта: зарядите свою шашку у катапульты; выстрел — до 8 клеток. Пустая клетка — приземление; фигура противника — обе уничтожаются; своя фигура — приземление перед ней. Обычная шашка заряжается один раз, дамка — повторно. Нельзя оставить короля под боем. LAN: хозяин — светлыми, гость — тёмными.", 300f, 16);
            Section(card, "Keys", 48f, 762f, "Комбинации клавиш",
                "• ПК: ЛКМ по клетке — выбрать; W A S D — вести; Shift — не магнитить фигуру к ходу; колесо мыши над полем — масштаб. Катапульта: мышь — прицел, ЛКМ — выстрел.\n" +
                "• Android: тап — выбрать; один палец — вести; два пальца — масштаб и поворот поля; катапульта: коснуться заряженной катапульты, вести палец к цели, отпустить — выстрел.\n" +
                "• Enter — отправить сообщение в чате или подтвердить поле. Esc — выйти из поля чата, закрыть запрос пароля.\n" +
                "• Клавиши движения и Shift меняются в «Настройках» (Windows). Там же меняются логин, масштаб интерфейса и масштаб поля.", 218f, 17);
        }

        private static void Section(Transform parent, string name, float x, float y, string heading, string body, float bodyHeight, int fontSize = 18)
        {
            UiKit.CreateLabel(parent, name + "Heading", x, y, 1400f, 38f, heading, 27,
                Theme.GoldBright, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.CreateLabel(parent, name + "Body", x, y + 40f, 1520f, bodyHeight, body, fontSize,
                Theme.TextSoft, TextAnchor.UpperLeft, FontStyle.Normal, true);
        }

        public void Show()
        {
            Root.gameObject.SetActive(true);
            Root.SetAsLastSibling();
        }

        public void Hide()
        {
            Root.gameObject.SetActive(false);
        }
    }
}
