using System;
using System.Collections.Generic;
using System.Text;
using Shashmaty.Core;
using Shashmaty.Net;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Shashmaty.View
{
    /// <summary>Игровой HUD: ход, статус, шах/мат, журнал, подсказки, модальные окна.</summary>
    public sealed class GameHud
    {
        public readonly RectTransform Root;
        public Action<PieceType> OnPromote;
        public Action OnRematch;
        public Action OnLeaveToLobby;
        public Action OnExitConfirmed;
        public Action<string> OnChatSubmit;

        private sealed class PlayerRefs
        {
            public Image Border;
            public Image Background;
            public Image Dot;
            public Text Name;
            public Text Role;
            public Text TurnTag;
            public Text Time;
        }

        private PlayerRefs _whiteCard;
        private PlayerRefs _blackCard;

        private Text _turnMain;
        private Text _turnSub;
        private Image _turnDot;
        private GameObject _turnDotGlow;
        private Text _topMode;
        private Text _modeLabel;
        private Text _brandSub;

        private GameObject _checkBadge;
        private Image _checkBorder;
        private Image _checkBg;
        private Text _checkText;
        private Text _checkCaption;

        private Text _sidebarTitle;
        private Text _statusTitle;
        private Text _statusSub;
        private Text _hintText;
        private Text _logText;
        private Text _chatText;
        private InputField _chatField;
        private readonly List<ChatEntry> _chatEntries = new List<ChatEntry>();
        public bool IsChatInputFocused
        {
            get { return _chatField != null && _chatField.isFocused; }
        }

        // Экранной кнопки Shift на Android больше нет. На ПК Shift остаётся клавишей.
        public bool ShiftHeld { get { return false; } }

        private RectTransform _promotionOverlay;
        private RectTransform _resultOverlay;
        private Text _resultTitle;
        private Text _resultSubtitle;
        private Text _resultDetail;
        private Button _rematchButton;
        private Button _resultLobbyButton;

        private RectTransform _exitOverlay;
        private Text _exitSubtitle;

        private GameObject _toastRoot;
        private CanvasGroup _toastGroup;
        private Text _toastText;
        private float _toastUntil;

        private string _whiteName = "Светлые";
        private string _blackName = "Тёмные";
        private string _mode = "ЛОКАЛЬНАЯ ИГРА";
        private bool _localMode = true;
        private bool _isHost = true;
        private bool _isGuest;
        private int _localSide = 0;
        public bool ObserverMode;
        public bool BotEnabled;

        public GameHud(RectTransform canvasRoot)
        {
            Root = UiKit.StretchFull(UiKit.AddRect("GameHud", canvasRoot));
            BuildTopBar();
            BuildSidebar();
            BuildToast();
            BuildPromotionModal();
            BuildResultModal();
            BuildExitModal();
            Root.gameObject.SetActive(false);
        }

        // ───────────────────────── Построение ─────────────────────────

        private void BuildTopBar()
        {
            RectTransform bar = UiKit.CreateCard(Root, "TopBar", 24f, 18f, 1392f, 72f,
                Theme.Alpha(Theme.Hex("#081221"), 0.92f), Theme.Alpha(Theme.Border, 0.60f), 1.2f);
            RectTransform mark = UiKit.CreateCircle(bar, "MiniMark", 18f, 12f, 44f, 44f, Theme.GoldBright);
            UiKit.CreateLabel(mark, "Glyph", 0f, 0f, 44f, 44f, "Ш", 22, Theme.Hex("#111827"), TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.CreateLabel(bar, "Brand", 72f, 8f, 250f, 32f, "ШАШМАТЫ", 25, Theme.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            _brandSub = UiKit.CreateLabel(bar, "BrandSub", 72f, 38f, 250f, 20f, "8 × 12  ·  ГИБРИД", 13, Theme.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);

            RectTransform pill = UiKit.CreateCard(bar, "TurnPill", 360f, 6f, 500f, 56f,
                Theme.Alpha(Theme.PanelRaised, 0.92f), Theme.Alpha(Theme.Border, 0.85f), 1.1f);
            RectTransform glow = UiKit.TopLeft(UiKit.AddRect("TurnDotGlow", pill), 6f, 8f, 44f, 40f);
            Image glowImage = glow.gameObject.AddComponent<Image>();
            glowImage.sprite = UiKit.GlowSprite;
            glowImage.color = Theme.Alpha(Theme.Gold, 0.30f);
            glowImage.raycastTarget = false;
            _turnDotGlow = glow.gameObject;
            RectTransform dot = UiKit.CreateCircle(pill, "TurnDot", 20f, 19f, 18f, 18f, Theme.Gold);
            _turnDot = dot.GetComponent<Image>();
            _turnMain = UiKit.CreateLabel(pill, "TurnMain", 50f, 2f, 300f, 52f, "Ход: Светлые", 23, Theme.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            _turnSub = UiKit.CreateLabel(pill, "TurnSub", 314f, 2f, 166f, 52f, "ВАШ ХОД", 13, Theme.GoldBright, TextAnchor.MiddleRight, FontStyle.Bold);

            // Плашка счёта (одновременно показывает шах).
            RectTransform badge = UiKit.CreateCard(bar, "CheckBadge", 884f, 6f, 140f, 56f,
                Theme.Alpha(Theme.Hex("#10233A"), 0.94f), Theme.Alpha(Theme.Gold, 0.55f), 1.3f);
            _checkBadge = badge.parent.gameObject;
            _checkBorder = badge.parent.GetComponent<Image>();
            _checkBg = badge.GetComponent<Image>();
            _checkCaption = UiKit.CreateLabel(badge, "ScoreCaption", 0f, 2f, 136f, 18f, "СЧЁТ", 10, Theme.Gold,
                TextAnchor.MiddleCenter, FontStyle.Bold);
            _checkText = UiKit.CreateLabel(badge, "CheckText", 0f, 18f, 136f, 34f, "0/2 · 0/2", 20, Theme.GoldBright,
                TextAnchor.MiddleCenter, FontStyle.Bold);
            _checkBadge.SetActive(true);

            _topMode = UiKit.CreateLabel(bar, "TopMode", 1040f, 4f, 326f, 56f, "ЛОКАЛЬНАЯ ПАРТИЯ", 16, Theme.Muted, TextAnchor.MiddleRight, FontStyle.Bold);
            // В партии оставлены только игроки со счётом, статус, чат и поле.
            bar.parent.gameObject.SetActive(false);
        }

        private void BuildSidebar()
        {
            RectTransform side = UiKit.AddRect("Sidebar", Root);
            side.anchorMin = new Vector2(1f, 0f);
            side.anchorMax = new Vector2(1f, 1f);
            side.pivot = new Vector2(1f, 0.5f);
            side.anchoredPosition = Vector2.zero;
            side.sizeDelta = new Vector2(480f, 0f);
            Image sideBg = side.gameObject.AddComponent<Image>();
            sideBg.color = Theme.Hex("#0A1322");
            sideBg.raycastTarget = true;

            RectTransform accent = UiKit.AddRect("SideAccent", side);
            accent.anchorMin = new Vector2(0f, 0f);
            accent.anchorMax = new Vector2(0f, 1f);
            accent.pivot = new Vector2(0f, 0.5f);
            accent.anchoredPosition = Vector2.zero;
            accent.sizeDelta = new Vector2(2f, 0f);
            Image accentImage = accent.gameObject.AddComponent<Image>();
            accentImage.color = Theme.Alpha(Theme.Gold, 0.55f);
            accentImage.raycastTarget = false;

            UiKit.CreateLabel(side, "SideOverline", 32f, 22f, 200f, 24f, "ПАРТИЯ", 14, Theme.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            _modeLabel = UiKit.CreateLabel(side, "SideMode", 190f, 22f, 258f, 24f, "ЛОКАЛЬНАЯ", 14, Theme.Muted, TextAnchor.MiddleRight, FontStyle.Bold);
            _sidebarTitle = UiKit.CreateLabel(side, "SideTitle", 32f, 46f, 416f, 42f, "Ход партии", 29, Theme.Text, TextAnchor.MiddleLeft, FontStyle.Bold);

            _whiteCard = BuildPlayerCard(side, 104f, "1", "Светлые", "СВЕТЛЫЕ · ИГРОК 1", Theme.Hex("#EFE4D0"), Theme.Hex("#1A2438"));
            _blackCard = BuildPlayerCard(side, 206f, "2", "Тёмные", "ТЁМНЫЕ · ИГРОК 2", Theme.Hex("#6FD3E3"), Theme.Hex("#0E1C2F"));

            RectTransform status = UiKit.CreateCard(side, "StatusCard", 32f, 318f, 416f, 138f,
                Theme.Alpha(Theme.Hex("#101E34"), 0.98f), Theme.Alpha(Theme.Border, 0.78f), 1.2f);
            UiKit.CreateLabel(status, "StatusOverline", 18f, 10f, 200f, 20f, "СТАТУС", 13, Theme.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            _statusTitle = UiKit.CreateLabel(status, "StatusTitle", 18f, 30f, 376f, 36f, "Ход светлых", 25, Theme.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            _statusSub = UiKit.CreateLabel(status, "StatusSub", 18f, 68f, 376f, 60f, string.Empty, 16, Theme.TextSoft, TextAnchor.UpperLeft, FontStyle.Normal, true);
            _statusSub.lineSpacing = 1.05f;
            _statusSub.gameObject.SetActive(false);

            RectTransform hint = UiKit.CreateCard(side, "HintCard", 32f, 466f, 416f, 80f,
                Theme.Alpha(Theme.Hex("#13243C"), 0.88f), Theme.Alpha(Theme.Gold, 0.42f), 1.2f);
            RectTransform hintBar = UiKit.TopLeft(UiKit.AddRect("HintBar", hint), 0f, 10f, 3f, 58f);
            UiKit.AddImage(hintBar, Theme.Gold, false);
            _hintText = UiKit.CreateLabel(hint, "HintText", 18f, 6f, 378f, 68f, string.Empty, 15, Theme.TextSoft,
                TextAnchor.MiddleLeft, FontStyle.Normal, true);
            _hintText.lineSpacing = 1.04f;
            hint.parent.gameObject.SetActive(false);

            RectTransform journal = UiKit.CreateCard(side, "JournalCard", 32f, 556f, 416f, 146f,
                Theme.Alpha(Theme.Hex("#0F1C31"), 0.96f), Theme.Alpha(Theme.Border, 0.72f), 1.2f);
            UiKit.CreateLabel(journal, "JournalOverline", 18f, 8f, 300f, 20f, "ЖУРНАЛ ХОДОВ", 13, Theme.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            _logText = UiKit.CreateLabel(journal, "LogText", 18f, 28f, 376f, 108f, string.Empty, 13,
                Theme.TextSoft,
                TextAnchor.UpperLeft, FontStyle.Normal, true);
            _logText.lineSpacing = 1.08f;
            _logText.gameObject.AddComponent<RectMask2D>();
            journal.parent.gameObject.SetActive(false);

            RectTransform chat = UiKit.CreateCard(side, "ChatCard", 32f, 712f, 416f, 218f,
                Theme.Alpha(Theme.Hex("#0F1C31"), 0.96f), Theme.Alpha(Theme.Gold, 0.42f), 1.2f);
            UiKit.CreateLabel(chat, "ChatOverline", 18f, 8f, 200f, 20f, "ЧАТ КОМНАТЫ", 13, Theme.Gold,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.CreateLabel(chat, "ChatEnterHint", 190f, 8f, 208f, 20f, "Enter — отправить", 11,
                Theme.Muted, TextAnchor.MiddleRight, FontStyle.Bold);
            Transform chatHint = chat.Find("ChatEnterHint");
            if (chatHint != null) chatHint.gameObject.SetActive(false);
            _chatText = UiKit.CreateLabel(chat, "ChatText", 18f, 30f, 376f, 212f, string.Empty, 14, Theme.TextSoft,
                TextAnchor.UpperLeft, FontStyle.Normal, true);
            _chatText.lineSpacing = 1.10f;
            _chatText.gameObject.AddComponent<RectMask2D>();
            _chatField = UiKit.MakeInputField(chat, "ChatField", 18f, 246f, 292f, 40f,
                "Сообщение…", string.Empty, ChatRules.MaxMessageLength, 15);
            _chatField.onEndEdit.AddListener(OnChatFieldEndEdit);
            UiKit.MakeButton(chat, "ChatSend", 318f, 246f, 76f, 40f, "→", SubmitChatFromInput,
                ButtonStyle.GoldOutline, 19);

            UiKit.CreateLabel(side, "ControlsLine", 34f, 938f, 414f, 42f,
                "<color=#E4B96B>W A S D</color> — вести · <color=#E4B96B>Shift</color> — не магнитить фигуру к ходу\n<color=#E4B96B>Клик по клетке</color> — выбрать фигуру или шашку",
                14, Theme.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);

            UiKit.MakeButton(side, "ExitButton", 32f, 988f, 416f, 56f, "Выйти из партии",
                OpenExitConfirm, ButtonStyle.Danger, 20);
            foreach (string hiddenName in new[] { "SideOverline", "SideMode", "SideTitle", "ControlsLine" })
            {
                Transform t = side.Find(hiddenName);
                if (t != null) t.gameObject.SetActive(false);
            }
            Transform chatRoot = side.Find("ChatCard");
            if (chatRoot != null) UiKit.TopLeft((RectTransform)chatRoot, 32f, 474f, 416f, 300f);
        }

        private PlayerRefs BuildPlayerCard(Transform parent, float y, string number, string name, string role, Color dotColor, Color textOnDot)
        {
            RectTransform body = UiKit.CreateCard(parent, "PlayerCard" + number, 32f, y, 416f, 92f,
                Theme.Hex("#121F35"), Theme.Alpha(Theme.Border, 0.82f), 1.3f);
            var refs = new PlayerRefs();
            refs.Border = body.parent.GetComponent<Image>();
            refs.Background = body.GetComponent<Image>();
            RectTransform avatar = UiKit.CreateCircle(body, "Avatar", 16f, 21f, 48f, 48f, dotColor);
            UiKit.CreateLabel(avatar, "AvatarNumber", 0f, 0f, 48f, 48f, number, 22, textOnDot, TextAnchor.MiddleCenter, FontStyle.Bold);
            refs.Dot = avatar.GetComponent<Image>();
            refs.Name = UiKit.CreateLabel(body, "Name", 78f, 9f, 198f, 32f, name, 20, Theme.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            refs.Name.horizontalOverflow = HorizontalWrapMode.Wrap;
            refs.Role = UiKit.CreateLabel(body, "Role", 78f, 43f, 200f, 24f, role, 12, Theme.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            refs.Time = UiKit.CreateLabel(body, "Time", 278f, 7f, 122f, 30f, string.Empty, 21, Theme.GoldBright,
                TextAnchor.MiddleRight, FontStyle.Bold);
            refs.TurnTag = UiKit.CreateLabel(body, "TurnTag", 284f, 48f, 116f, 24f, string.Empty, 11,
                Theme.GoldBright, TextAnchor.MiddleRight, FontStyle.Bold);
            return refs;
        }

        private void BuildToast()
        {
            RectTransform body = UiKit.CreateCard(Root, "Toast", 300f, 966f, 840f, 54f,
                Theme.Alpha(Theme.Hex("#10233A"), 0.97f), Theme.Alpha(Theme.Gold, 0.72f), 1.3f);
            _toastRoot = body.parent.gameObject;
            _toastGroup = _toastRoot.AddComponent<CanvasGroup>();
            _toastGroup.blocksRaycasts = false;
            _toastText = UiKit.CreateLabel(body, "ToastText", 18f, 0f, 800f, 50f, string.Empty, 19, Theme.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            _toastRoot.SetActive(false);
        }

        private void BuildPromotionModal()
        {
            _promotionOverlay = UiKit.StretchFull(UiKit.AddRect("PromotionOverlay", Root));
            Image dim = _promotionOverlay.gameObject.AddComponent<Image>();
            dim.color = new Color(0.01f, 0.02f, 0.05f, 0.64f);
            dim.raycastTarget = true;

            RectTransform card = UiKit.CreateCard(_promotionOverlay, "PromotionCard", 400f, 382f, 640f, 316f,
                Theme.Hex("#0E1B30"), Theme.Alpha(Theme.Gold, 0.86f), 1.8f);
            UiKit.CreateLabel(card, "PromoOverline", 24f, 22f, 592f, 24f, "ПРЕВРАЩЕНИЕ ПЕШКИ", 15, Theme.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.CreateLabel(card, "PromoTitle", 24f, 48f, 592f, 42f, "Выберите новую фигуру", 30, Theme.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.CreateLabel(card, "PromoSub", 24f, 92f, 592f, 28f, "Пешка дошла до последнего ряда.", 18, Theme.Muted, TextAnchor.MiddleCenter);
            string[] labels = { "Ферзь\nФ", "Ладья\nЛ", "Слон\nС", "Конь\nК" };
            PieceType[] choices = { PieceType.Queen, PieceType.Rook, PieceType.Bishop, PieceType.Knight };
            for (int i = 0; i < 4; i++)
            {
                PieceType choice = choices[i];
                Button b = UiKit.MakeButton(card, "Promote_" + choice, 27f + i * 149f, 140f, 132f, 128f, labels[i],
                    () => { if (OnPromote != null) OnPromote(choice); }, ButtonStyle.GoldOutline, 20);
                b.GetComponentInChildren<Text>().lineSpacing = 1.16f;
            }
            UiKit.CreateLabel(card, "PromoFooter", 24f, 280f, 592f, 22f, "Превращение — часть того же хода.", 15, Theme.Muted, TextAnchor.MiddleCenter);
            _promotionOverlay.gameObject.SetActive(false);
        }

        private void BuildResultModal()
        {
            _resultOverlay = UiKit.StretchFull(UiKit.AddRect("ResultOverlay", Root));
            Image dim = _resultOverlay.gameObject.AddComponent<Image>();
            dim.color = new Color(0.01f, 0.02f, 0.05f, 0.68f);
            dim.raycastTarget = true;

            RectTransform card = UiKit.CreateCard(_resultOverlay, "ResultCard", 380f, 334f, 680f, 412f,
                Theme.Hex("#0D1A2E"), Theme.Alpha(Theme.Gold, 0.84f), 1.8f);
            UiKit.CreateLabel(card, "ResultOverline", 24f, 22f, 626f, 24f, "ПАРТИЯ ОКОНЧЕНА", 15, Theme.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            _resultTitle = UiKit.CreateLabel(card, "ResultTitle", 24f, 46f, 626f, 72f, "МАТ!", 54, Theme.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);
            _resultSubtitle = UiKit.CreateLabel(card, "ResultSubtitle", 44f, 122f, 586f, 66f, string.Empty, 24, Theme.Text, TextAnchor.MiddleCenter, FontStyle.Bold, true);
            RectTransform line = UiKit.TopLeft(UiKit.AddRect("ResultLine", card), 300f, 200f, 76f, 3f);
            UiKit.AddImage(line, Theme.Gold, false);
            _resultDetail = UiKit.CreateLabel(card, "ResultDetail", 44f, 216f, 586f, 66f, string.Empty, 18, Theme.Muted, TextAnchor.MiddleCenter, FontStyle.Normal, true);
            _rematchButton = UiKit.MakeButton(card, "RematchButton", 40f, 318f, 288f, 64f, "Реванш",
                () => { if (OnRematch != null) OnRematch(); }, ButtonStyle.Primary, 23);
            _resultLobbyButton = UiKit.MakeButton(card, "ResultLobbyButton", 350f, 318f, 288f, 64f, "В меню",
                () => { if (OnLeaveToLobby != null) OnLeaveToLobby(); }, ButtonStyle.Secondary, 23);
            _resultOverlay.gameObject.SetActive(false);
        }

        private void BuildExitModal()
        {
            _exitOverlay = UiKit.StretchFull(UiKit.AddRect("ExitOverlay", Root));
            Image dim = _exitOverlay.gameObject.AddComponent<Image>();
            dim.color = new Color(0.01f, 0.02f, 0.05f, 0.66f);
            dim.raycastTarget = true;

            RectTransform card = UiKit.CreateCard(_exitOverlay, "ExitCard", 430f, 388f, 580f, 300f,
                Theme.Hex("#0D1A2E"), Theme.Alpha(Theme.Border, 0.92f), 1.6f);
            UiKit.CreateLabel(card, "ExitOverline", 24f, 24f, 526f, 24f, "ВЫХОД ИЗ ПАРТИИ", 15, Theme.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.CreateLabel(card, "ExitTitle", 24f, 52f, 526f, 46f, "Выйти из партии?", 32, Theme.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            _exitSubtitle = UiKit.CreateLabel(card, "ExitSubtitle", 44f, 108f, 486f, 62f, string.Empty, 19, Theme.TextSoft, TextAnchor.UpperCenter, FontStyle.Normal, true);
            UiKit.MakeButton(card, "StayButton", 36f, 204f, 244f, 60f, "Остаться",
                CloseExitConfirm, ButtonStyle.Secondary, 21);
            UiKit.MakeButton(card, "ConfirmExitButton", 298f, 204f, 244f, 60f, "Выйти",
                () => { CloseExitConfirm(); if (OnExitConfirmed != null) OnExitConfirmed(); }, ButtonStyle.Danger, 21);
            _exitOverlay.gameObject.SetActive(false);
        }

        // ───────────────────────── Публичное API ─────────────────────────

        public void Show(string localModeLabel, string whiteName, string blackName,
            bool localMode, int localSide, bool isHost, bool isGuest)
        {
            _whiteName = string.IsNullOrEmpty(whiteName) ? "Светлые" : whiteName;
            _blackName = string.IsNullOrEmpty(blackName) ? "Тёмные" : blackName;
            _mode = localModeLabel ?? "ПАРТИЯ";
            _localMode = localMode;
            _localSide = localSide;
            _isHost = isHost;
            _isGuest = isGuest;
            _whiteCard.Name.text = _whiteName;
            _blackCard.Name.text = _blackName;
            _whiteCard.Role.text = "СВЕТЛЫЕ · ИГРОК 1";
            _blackCard.Role.text = "ТЁМНЫЕ · ИГРОК 2";
            _topMode.text = _mode;
            _modeLabel.text = _mode;
            _resultOverlay.gameObject.SetActive(false);
            _exitOverlay.gameObject.SetActive(false);
            _promotionOverlay.gameObject.SetActive(false);
            _toastRoot.SetActive(false);
            Root.gameObject.SetActive(true);
        }

        public void Hide()
        {
            Root.gameObject.SetActive(false);
            _promotionOverlay.gameObject.SetActive(false);
            _resultOverlay.gameObject.SetActive(false);
            _exitOverlay.gameObject.SetActive(false);
            _toastRoot.SetActive(false);
        }

        /// <summary>Название комнаты в HUD (под логотипом в верхней панели).</summary>
        public void SetRoomName(string roomName)
        {
            if (_brandSub == null) return;
            _brandSub.text = string.IsNullOrEmpty(roomName) ? "8 × 12  ·  ГИБРИД" : "«" + roomName + "»";
        }

        /// <summary>Показывает остаток времени игроков в их карточках; при выключенном таймере — пусто.</summary>
        public void UpdateTimers(double whiteSeconds, double blackSeconds, bool enabled)
        {
            if (_whiteCard == null || _blackCard == null) return;
            if (!enabled)
            {
                _whiteCard.Time.text = string.Empty;
                _blackCard.Time.text = string.Empty;
                return;
            }
            _whiteCard.Time.text = FormatClock(whiteSeconds);
            _blackCard.Time.text = FormatClock(blackSeconds);
            _whiteCard.Time.color = whiteSeconds <= 10.0 ? Theme.Rose : Theme.GoldBright;
            _blackCard.Time.color = blackSeconds <= 10.0 ? Theme.Rose : Theme.GoldBright;
        }

        private static string FormatClock(double seconds)
        {
            int total = (int)Math.Ceiling(Math.Max(0.0, seconds));
            int minutes = total / 60;
            int secs = total % 60;
            return minutes.ToString("00") + ":" + secs.ToString("00");
        }

        // ───────────────────────── Чат комнаты ─────────────────────────

        public void ClearChat()
        {
            _chatEntries.Clear();
            RebuildChatText();
        }

        public void SetChatHistory(IEnumerable<ChatEntry> entries)
        {
            _chatEntries.Clear();
            if (entries != null)
            {
                foreach (ChatEntry entry in entries)
                {
                    if (entry != null) _chatEntries.Add(entry);
                }
            }
            if (_chatEntries.Count > ChatRules.MaxHistory)
            {
                _chatEntries.RemoveRange(0, _chatEntries.Count - ChatRules.MaxHistory);
            }
            RebuildChatText();
        }

        public void AddChatMessage(ChatEntry entry)
        {
            if (entry == null) return;
            _chatEntries.Add(entry);
            if (_chatEntries.Count > ChatRules.MaxHistory)
            {
                _chatEntries.RemoveAt(0);
            }
            RebuildChatText();
        }

        private static string EscapeRich(string text)
        {
            return (text ?? string.Empty).Replace("<", "‹").Replace(">", "›");
        }

        private void RebuildChatText()
        {
            if (_chatText == null) return;
            if (_chatEntries.Count == 0)
            {
                _chatText.text = "<color=#7F92AE>Сообщений пока нет.\nНапишите первым — Enter отправит.</color>";
                return;
            }
            int take = Mathf.Min(10, _chatEntries.Count);
            int start = _chatEntries.Count - take;
            var sb = new StringBuilder();
            for (int i = start; i < _chatEntries.Count; i++)
            {
                ChatEntry entry = _chatEntries[i];
                if (i > start) sb.Append('\n');
                if (entry.IsMoveLog)
                {
                    sb.Append("<color=#8FE8FF>♞ ").Append(EscapeRich(entry.Text)).Append("</color>");
                    continue;
                }
                string time = entry.LocalTimeLabel();
                if (!string.IsNullOrEmpty(time))
                {
                    sb.Append("<color=#8FA1BC>").Append(EscapeRich(time)).Append("</color> ");
                }
                sb.Append("<color=#E4B96B>").Append(EscapeRich(entry.Sender)).Append(":</color> ")
                    .Append(EscapeRich(entry.Text));
            }
            _chatText.text = sb.ToString();
        }

        private void OnChatFieldEndEdit(string value)
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                SubmitChatFromInput();
            }
            else if (Input.GetKeyDown(KeyCode.Escape))
            {
                _chatField.DeactivateInputField();
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            }
        }

        private void SubmitChatFromInput()
        {
            if (_chatField == null) return;
            string text = _chatField.text;
            _chatField.text = string.Empty;
            _chatField.DeactivateInputField();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            if (!string.IsNullOrWhiteSpace(text) && OnChatSubmit != null)
            {
                OnChatSubmit(text);
            }
        }

        public bool HasBlockingModal
        {
            get
            {
                return (_promotionOverlay != null && _promotionOverlay.gameObject.activeSelf)
                       || (_resultOverlay != null && _resultOverlay.gameObject.activeSelf)
                       || (_exitOverlay != null && _exitOverlay.gameObject.activeSelf);
            }
        }

        public void ShowToast(string message, bool error = false, float duration = 2.2f)
        {
            if (string.IsNullOrEmpty(message)) return;
            _toastText.text = message;
            _toastText.color = error ? Theme.Hex("#FFD5D9") : Theme.Text;
            _toastUntil = Time.unscaledTime + duration;
            _toastGroup.alpha = 1f;
            _toastRoot.SetActive(true);
            // Меняем рамку тоста под настроение сообщения.
            Transform border = _toastRoot.transform;
            Image borderImage = border.GetComponent<Image>();
            if (borderImage != null) borderImage.color = error ? Theme.Alpha(Theme.Danger, 0.9f) : Theme.Alpha(Theme.Gold, 0.72f);
        }

        public void ShowResult(string title, string subtitle, string detail, bool canRematch, System.Action rematch, System.Action lobby, bool titleIsDanger = false)
        {
            _resultTitle.text = title;
            _resultTitle.color = titleIsDanger ? Theme.Rose : Theme.GoldBright;
            _resultSubtitle.text = subtitle;
            _resultDetail.text = detail;
            OnRematch = rematch;
            OnLeaveToLobby = lobby;
            _rematchButton.gameObject.SetActive(canRematch);
            if (canRematch)
            {
                UiKit.TopLeft((RectTransform)_rematchButton.transform.parent, 40f, 318f, 288f, 64f);
                UiKit.TopLeft((RectTransform)_resultLobbyButton.transform.parent, 350f, 318f, 288f, 64f);
            }
            else
            {
                UiKit.TopLeft((RectTransform)_resultLobbyButton.transform.parent, 190f, 318f, 296f, 64f);
            }
            _resultOverlay.SetAsLastSibling();
            _exitOverlay.SetAsLastSibling();
            if (_toastRoot != null) _toastRoot.SetActive(false);
            _resultOverlay.gameObject.SetActive(true);
            _exitOverlay.gameObject.SetActive(false);
        }

        public void HideResult()
        {
            _resultOverlay.gameObject.SetActive(false);
        }

        private void OpenExitConfirm()
        {
            _exitSubtitle.text = _localMode
                ? "Текущая партия будет завершена.\nВы вернётесь в главное меню."
                : "Партия будет завершена.\nВы вернётесь в главное меню.";
            _exitOverlay.SetAsLastSibling();
            _exitOverlay.gameObject.SetActive(true);
        }

        private void CloseExitConfirm()
        {
            _exitOverlay.gameObject.SetActive(false);
        }

        /// <summary>Обновляет HUD по подтверждённому снимку партии.</summary>
        public void UpdateHud(GameSnapshot s, bool localMode, int localSide, bool isHost)
        {
            _localMode = localMode;
            _localSide = localSide;
            _isHost = isHost;
            bool over = s.Phase != GamePhase.Playing;
            GamePhase phase = s.Phase;
            bool active = phase == GamePhase.Playing;
            string sideName = s.SideToMove == PlayerColor.White ? _whiteName : _blackName;
            Color sideColor = s.SideToMove == PlayerColor.White ? Theme.Hex("#EFE4D0") : Theme.Hex("#6FD3E3");
            bool botTurn = BotEnabled && s.SideToMove == PlayerColor.Black;
            bool myTurn = !ObserverMode && !botTurn && (localMode || s.SideToMove == (PlayerColor)localSide);

            // Карточки игроков.
            SetPlayerCard(_whiteCard, PlayerColor.White, sideNameFor(s, PlayerColor.White), active, phase, s, s.Winner);
            SetPlayerCard(_blackCard, PlayerColor.Black, sideNameFor(s, PlayerColor.Black), active, phase, s, s.Winner);

            // Верхняя плашка хода.
            _turnDot.color = sideColor;
            Image glowImage = _turnDotGlow.GetComponent<Image>();
            if (glowImage != null) glowImage.color = Theme.Alpha(sideColor, active ? 0.32f : 0.12f);
            if (active)
            {
                _turnMain.text = s.PromotionSquare >= 0 ? "Превращение пешки" : "Ход: " + sideName;
                string sub;
                if (ObserverMode) sub = "НАБЛЮДЕНИЕ";
                else if (botTurn) sub = "ХОД БОТА";
                else if (localMode) sub = "ЛОКАЛЬНАЯ ПАРТИЯ";
                else sub = s.SideToMove == (PlayerColor)localSide ? "ВАШ ХОД" : "ХОД СОПЕРНИКА";
                if (s.InCheck) sub += "  ·  ШАХ";
                _turnSub.text = sub;
                _turnSub.color = s.InCheck ? Theme.Rose : Theme.GoldBright;
            }
            else
            {
                _turnMain.text = "Партия окончена";
                _turnSub.text = phase == GamePhase.Checkmate ? "МАТ"
                    : phase == GamePhase.Stalemate ? "НИЧЬЯ"
                    : phase == GamePhase.PointsWin ? "ПОБЕДА ПО ОЧКАМ"
                    : phase == GamePhase.PointsDraw ? "НИЧЬЯ 1 : 1"
                    : phase == GamePhase.Timeout ? "ВРЕМЯ ВЫШЛО"
                    : (s.Winner == _localSide ? "ПОБЕДА" : "ПОРАЖЕНИЕ");
                _turnSub.color = Theme.GoldBright;
            }

            // Плашка счёта всегда видна; при шахе её подпись и рамка меняются на «ШАХ!».
            _checkBadge.SetActive(true);
            _checkText.text = s.PointsWhite + "/2 · " + s.PointsBlack + "/2";
            if (phase == GamePhase.Checkmate)
            {
                _checkCaption.text = "МАТ!";
                _checkCaption.color = Theme.Gold;
                _checkText.color = Theme.GoldBright;
                _checkBorder.color = Theme.Alpha(Theme.Gold, 0.9f);
                _checkBg.color = Theme.Hex("#2A2414");
            }
            else if (phase == GamePhase.PointsWin || phase == GamePhase.PointsDraw || phase == GamePhase.Timeout)
            {
                _checkCaption.text = phase == GamePhase.PointsWin ? "ПОБЕДА" : "НИЧЬЯ";
                _checkCaption.color = Theme.Gold;
                _checkText.color = Theme.GoldBright;
                _checkBorder.color = Theme.Alpha(Theme.Gold, 0.9f);
                _checkBg.color = Theme.Hex("#2A2414");
            }
            else if (active && s.InCheck)
            {
                _checkCaption.text = "ШАХ!";
                _checkCaption.color = Theme.Rose;
                _checkText.color = Theme.GoldBright;
                _checkBorder.color = Theme.Alpha(Theme.Rose, 0.9f);
                _checkBg.color = Theme.Hex("#3B1720");
            }
            else
            {
                _checkCaption.text = "СЧЁТ";
                _checkCaption.color = Theme.Gold;
                _checkText.color = Theme.GoldBright;
                _checkBorder.color = Theme.Alpha(Theme.Gold, 0.55f);
                _checkBg.color = Theme.Hex("#10233A");
            }

            // Подробный статус.
            if (phase == GamePhase.Checkmate)
            {
                _statusTitle.text = "Мат!";
                _statusTitle.color = Theme.GoldBright;
                _statusSub.text = "Мат: король пал — +1 очко стороне, у которой король остался. Побеждает первый, набравший 2 очка; при 1:1 — ничья.";
                _sidebarTitle.text = "Партия завершена";
            }
            else if (phase == GamePhase.Stalemate)
            {
                _statusTitle.text = "Пат — ничья";
                _statusTitle.color = Theme.Text;
                _statusSub.text = "У стороны нет законных ходов, но король не под шахом.";
                _sidebarTitle.text = "Партия завершена";
            }
            else if (phase == GamePhase.PointsWin)
            {
                string winner = s.Winner == 1 ? _blackName : _whiteName;
                _statusTitle.text = "Победа по очкам";
                _statusTitle.color = Theme.GoldBright;
                _statusSub.text = "Счёт " + s.PointsWhite + ":" + s.PointsBlack + ". " + winner + " первым набрал 2 очка.";
                _sidebarTitle.text = "Партия завершена";
            }
            else if (phase == GamePhase.PointsDraw)
            {
                _statusTitle.text = "Ничья 1 : 1";
                _statusTitle.color = Theme.Text;
                _statusSub.text = "У обоих по 1 очку — партия окончена вничью.";
                _sidebarTitle.text = "Партия завершена";
            }
            else if (phase == GamePhase.NoChessPieces)
            {
                string loser = s.Winner == 1 ? _whiteName : _blackName;
                bool localWon = s.Winner == _localSide;
                _statusTitle.text = localWon ? "Победа" : "Поражение";
                _statusTitle.color = localWon ? Theme.GoldBright : Theme.Rose;
                _statusSub.text = "Потеря короля приносит сопернику +1 очко; побеждает первый, набравший 2 очка, при 1:1 — ничья.";
                _sidebarTitle.text = "Партия завершена";
            }
            else if (phase == GamePhase.Timeout)
            {
                _statusTitle.text = "Время вышло — ничья";
                _statusTitle.color = Theme.Text;
                _statusSub.text = "Время одного из игроков истекло. По правилам партия окончена вничью.";
                _sidebarTitle.text = "Партия завершена";
            }
            else if (ObserverMode)
            {
                _statusTitle.text = "Наблюдение за партией";
                _statusTitle.color = Theme.GoldBright;
                _statusSub.text = "Сейчас ходят " + sideName + ". Вы видите партию в реальном времени и можете писать в чат.";
                _sidebarTitle.text = "Ход партии";
            }
            else if (botTurn)
            {
                _statusTitle.text = "Ход бота";
                _statusTitle.color = Theme.Mint;
                _statusSub.text = "Компьютер выбирает ход…";
                _sidebarTitle.text = "Ход партии";
            }
            else if (s.PromotionSquare >= 0)
            {
                _statusTitle.text = "Превращение";
                _statusTitle.color = Theme.GoldBright;
                _statusSub.text = "Пешка дошла до последнего ряда. Выберите ферзя, ладью, слона или коня.";
                _sidebarTitle.text = "Ход партии";
            }

            else if (s.InCheck)
            {
                _statusTitle.text = "Шах!";
                _statusTitle.color = Theme.Rose;
                _statusSub.text = "Шах! Отведите короля, закройте линию или возьмите атакующую фигуру. Ходы, оставляющие короля под боем, недоступны. Мат принесёт очко за короля.";
                _sidebarTitle.text = "Ход партии";
            }
            else if (s.SelectedIndex >= 0)
            {
                _statusTitle.text = "Фигура выбрана";
                _statusTitle.color = Theme.GoldBright;
                _statusSub.text = s.CaptureAllowed != null && s.CaptureAllowed.Length == s.Allowed.Length && s.Allowed.Length > 0
                    ? "Доступно только взятие — двигайтесь к красной метке."
                    : "Ведите фигуру к подсвеченной клетке. Отменить выбор уже нельзя.";
                _sidebarTitle.text = "Ход партии";
            }
            else
            {
                _statusTitle.text = "Ход " + sideName;
                _statusTitle.color = Theme.Text;
                if (localMode)
                {
                    _statusSub.text = "Выберите фигуру или шашку. Шашка или дамка с доступным взятием обязана бить; остальные шашки и шахматные фигуры ходят как обычно.";
                }
                else
                {
                    _statusSub.text = s.SideToMove == (PlayerColor)localSide
                        ? "Ваш ход. Выберите фигуру или шашку на поле."
                        : "Соперник выбирает фигуру. Его перемещение видно на поле.";
                }
                _sidebarTitle.text = "Ход партии";
            }
            if (!over && s.Round > 1)
            {
                _sidebarTitle.text = "Ход партии · раунд " + s.Round;
            }
            // Контекстная подсказка.
            if (over)
            {
                _hintText.text = "Партия окончена. Изучите результат или начните реванш.";
            }
            else if (s.PromotionSquare >= 0)
            {
                _hintText.text = "Выберите фигуру превращения в окне — ход завершится сразу после выбора.";
            }
            else if (s.InCheck)
            {
                _hintText.text = "Шах! Выбирайте только ходы, снимающие шах. Король не может идти под бой; рокировка при шахе запрещена.";
            }
            else if (s.SelectedIndex >= 0)
            {
                bool onlyCaptures = s.CaptureAllowed != null && s.CaptureAllowed.Length > 0
                                    && s.CaptureAllowed.Length == s.Allowed.Length;
                if (onlyCaptures)
                {
                    _hintText.text = "Обязательное взятие: ведите фигуру к красной клетке. Серия взятий продолжается до конца.";
                }
                else if (s.CaptureAllowed != null && s.CaptureAllowed.Length > 0)
                {
                    _hintText.text = "Красные клетки — взятия, зелёные — обычные ходы. W A S D ведут выбранную фигуру.";
                }
                else
                {
                    _hintText.text = "W A S D — свободно вести фигуру по полю. Магнит сработает только у подсвеченной клетки; на остальных фигура остаётся, выбор сохраняется.";
                }
            }
            else if (localMode || s.SideToMove == (PlayerColor)localSide)
            {
                _hintText.text = "Обязательное взятие действует только для той шашки или дамки, у которой есть своё взятие. Остальные фигуры выбираются и ходят как обычно.";
            }
            else
            {
                _hintText.text = "Ход соперника. Наблюдайте за его фигурой — ходы синхронизируются в реальном времени.";
            }

            // Журнал (последние семь полуходов).
            UpdateLog(s);

            // Окно превращения.
            bool promoVisible = s.PromotionSquare >= 0 && myTurn;
            if (_promotionOverlay.gameObject.activeSelf != promoVisible)
            {
                _promotionOverlay.gameObject.SetActive(promoVisible);
            }
        }

        private string sideNameFor(GameSnapshot s, PlayerColor side)
        {
            return side == PlayerColor.White ? _whiteName : _blackName;
        }

        private void SetPlayerCard(PlayerRefs card, PlayerColor side, string name, bool active, GamePhase phase, GameSnapshot s, int winner)
        {
            bool isTurn = active && (int)s.SideToMove == (int)side;
            bool isWinner = phase != GamePhase.Playing && winner == (int)side;
            card.Name.text = name;
            card.Border.color = isTurn || isWinner ? Theme.Alpha(Theme.GoldBright, 0.95f) : Theme.Alpha(Theme.Border, 0.82f);
            card.Background.color = isTurn ? Theme.Hex("#1A2D4B") : isWinner ? Theme.Hex("#1A2A3E") : Theme.Hex("#121F35");
            card.TurnTag.text = isTurn ? "ХОДИТ" : isWinner ? "ПОБЕДА" : string.Empty;
            card.TurnTag.color = isWinner ? Theme.GoldBright : Theme.Gold;
            card.Role.color = side == PlayerColor.White ? Theme.Gold : Theme.Hex("#7EDDEB");
            card.Role.text = (side == PlayerColor.White ? "СВЕТЛЫЕ · " : "ТЁМНЫЕ · ")
                + (side == PlayerColor.White ? s.PointsWhite : s.PointsBlack) + "/2";
            if (phase == GamePhase.PointsDraw || phase == GamePhase.Timeout)
            {
                card.TurnTag.text = "НИЧЬЯ";
                card.TurnTag.color = Theme.Gold;
            }
        }

        private void UpdateLog(GameSnapshot s)
        {
            if (s.Log == null || s.Log.Length == 0)
            {
                _logText.text = "<color=#7F92AE>Партия только начинается.\nПервый ход — за светлыми.</color>";
                return;
            }
            int take = Mathf.Min(3, s.Log.Length);
            int start = s.Log.Length - take;
            var sb = new StringBuilder();
            for (int i = start; i < s.Log.Length; i++)
            {
                string entry = (s.Log[i] ?? string.Empty).Replace("<", "‹").Replace(">", "›");
                sb.Append("<color=#8FA1BC>").Append((i + 1).ToString().PadLeft(2, ' ')).Append(".</color> ")
                    .Append(entry);
                if (i < s.Log.Length - 1) sb.Append('\n');
            }
            _logText.text = sb.ToString();
        }

        private void Update()
        {
            if (_toastRoot == null || !_toastRoot.activeSelf) return;
            float remaining = _toastUntil - Time.unscaledTime;
            if (remaining <= 0f)
            {
                _toastRoot.SetActive(false);
                return;
            }
            _toastGroup.alpha = Mathf.Clamp01(remaining / 0.28f);
        }
    }
}
