using System;
using UnityEngine;
using UnityEngine.UI;

namespace Shashmaty.View
{
    /// <summary>Главное меню: четыре крупные кнопки, без экрана обязательного входа.</summary>
    public sealed class LoginScreen
    {
        public readonly RectTransform Root;
        private readonly Action _onOffline;
        private readonly Action _onNetwork;
        private readonly Action _onSettings;
        private readonly Action _onHelp;

        public LoginScreen(RectTransform canvasRoot, Action onOffline, Action onNetwork, Action onSettings, Action onHelp)
        {
            _onOffline = onOffline;
            _onNetwork = onNetwork;
            _onSettings = onSettings;
            _onHelp = onHelp;
            Root = UiKit.StretchFull(UiKit.AddRect("HomeScreen", canvasRoot));
            Build();
            Root.gameObject.SetActive(false);
        }

        private void Build()
        {
            RectTransform veil = UiKit.StretchFull(UiKit.AddRect("Veil", Root));
            Image veilImage = UiKit.AddImage(veil, Theme.Alpha(Theme.Ink, 0.25f), true, false);
            veilImage.sprite = null;
            UiKit.AddHorizontalFade(Root, "Glass",
                Theme.Alpha(Theme.Hex("#050912"), 0.985f),
                Theme.Alpha(Theme.Hex("#0A1325"), 0.86f),
                Theme.Alpha(Theme.Hex("#0A1325"), 0.03f), 0.58f);
            UiKit.AddGlow(Root, "WarmAmbient", -260f, 40f, 1100f, 900f, Theme.Alpha(Theme.Gold, 0.10f));
            UiKit.AddGlow(Root, "TealAmbient", 1000f, 360f, 1000f, 760f, Theme.Alpha(Theme.Hex("#2FC7C0"), 0.09f));

            UiKit.CreateLabel(Root, "TitleShadow", 123f, 108f, 900f, 164f, "ШАШМАТЫ",
                112, new Color(0f, 0f, 0f, 0.55f), TextAnchor.MiddleLeft, FontStyle.Bold);
            Text title = UiKit.CreateLabel(Root, "Title", 120f, 104f, 900f, 164f, "ШАШМАТЫ",
                112, Theme.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.AddSoftShadow(title, 3f, 0.35f);
            RectTransform line = UiKit.TopLeft(UiKit.AddRect("TitleAccent", Root), 126f, 264f, 94f, 5f);
            UiKit.AddImage(line, Theme.GoldBright, false);

            UiKit.MakeButton(Root, "OfflineButton", 120f, 338f, 640f, 96f,
                "Оффлайн игра", _onOffline, ButtonStyle.Primary, 31);
            UiKit.MakeButton(Root, "NetworkButton", 120f, 452f, 640f, 96f,
                "Найти сетевую игру", _onNetwork, ButtonStyle.GoldOutline, 29);
            UiKit.MakeButton(Root, "SettingsButton", 120f, 566f, 640f, 96f,
                "Настройки", _onSettings, ButtonStyle.Secondary, 29);
            UiKit.MakeButton(Root, "HelpButton", 120f, 680f, 640f, 96f,
                "Справка", _onHelp, ButtonStyle.Ghost, 29);

            UiKit.CreateLabel(Root, "HomeVersion", 124f, 976f, 760f, 34f,
                "V" + Application.version + "  ·  Windows / Android", 17, Theme.Alpha(Theme.Muted, 0.9f));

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
