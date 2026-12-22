using System;
using UnityEngine;
using UnityEngine.UI;

namespace Shashmaty.View
{
    public enum ButtonStyle
    {
        Primary,
        Secondary,
        Ghost,
        Danger,
        GoldOutline
    }

    /// <summary>Небольшой набор фабрик для программно собираемого uGUI-интерфейса.</summary>
    public static class UiKit
    {
        private static Font _font;
        private static Sprite _rounded;
        private static Sprite _circle;
        private static Sprite _glow;

        public static Font Font
        {
            get
            {
                if (_font == null)
                {
                    try
                    {
                        _font = UnityEngine.Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Tahoma" }, 24);
                    }
                    catch
                    {
                        _font = null;
                    }
                    if (_font == null)
                    {
                        _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    }
                }
                return _font;
            }
        }

        public static Sprite RoundedSprite
        {
            get
            {
                if (_rounded == null)
                {
                    _rounded = BuildRoundedSprite(64, 22f, 24f);
                }
                return _rounded;
            }
        }

        public static Sprite CircleSprite
        {
            get
            {
                if (_circle == null)
                {
                    _circle = BuildCircleSprite(96);
                }
                return _circle;
            }
        }

        public static Sprite GlowSprite
        {
            get
            {
                if (_glow == null)
                {
                    Texture2D tex = Theme.BuildRadialGlow(128);
                    _glow = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                }
                return _glow;
            }
        }

        public static RectTransform AddRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.localScale = Vector3.one;
            return rt;
        }

        /// <summary>Позиция и размер в системе координат 1920×1080 от левого верхнего угла.</summary>
        public static RectTransform TopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        public static RectTransform Stretch(RectTransform rt, float left, float top, float right, float bottom)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public static RectTransform StretchFull(RectTransform rt)
        {
            return Stretch(rt, 0f, 0f, 0f, 0f);
        }

        public static Image AddImage(RectTransform rt, Color color, bool raycastTarget = false, bool rounded = true)
        {
            Image image = rt.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycastTarget;
            // На Android процедурные RoundedSprite/CircleSprite не отображаются (ни Sliced,
            // ни Simple). Штатный белый спрайт Image (sprite=null) гарантированно рисует
            // цветную заливку на всех GPU; элементы становятся прямоугольными.
            image.sprite = rounded ? null : CircleSprite;
            image.type = Image.Type.Simple;
            image.pixelsPerUnitMultiplier = 1f;
            return image;
        }

        public static Text AddText(RectTransform rt, string content, int size, Color color,
            TextAnchor alignment = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal, bool wrap = false)
        {
            Text text = rt.gameObject.AddComponent<Text>();
            text.font = Font;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.fontStyle = style;
            text.text = content ?? string.Empty;
            text.raycastTarget = false;
            text.supportRichText = true;
            text.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.lineSpacing = 1.08f;
            return text;
        }

        public static Text CreateLabel(Transform parent, string name, float x, float y, float w, float h,
            string content, int size, Color color, TextAnchor alignment = TextAnchor.MiddleLeft,
            FontStyle style = FontStyle.Normal, bool wrap = false)
        {
            RectTransform rt = TopLeft(AddRect(name, parent), x, y, w, h);
            return AddText(rt, content, size, color, alignment, style, wrap);
        }

        /// <summary>Карточка со скруглёнными углами и тонкой рамкой. Возвращает внутреннюю область.</summary>
        public static RectTransform CreateCard(Transform parent, string name, float x, float y, float w, float h,
            Color background, Color border, float borderWidth = 1.5f)
        {
            RectTransform root = TopLeft(AddRect(name, parent), x, y, w, h);
            AddImage(root, border, true);
            RectTransform body = StretchFull(AddRect("Body", root));
            Stretch(body, borderWidth, borderWidth, borderWidth, borderWidth);
            Image bg = AddImage(body, background, true);
            bg.pixelsPerUnitMultiplier = 1f;
            return body;
        }

        public static RectTransform CreateCircle(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            RectTransform rt = TopLeft(AddRect(name, parent), x, y, w, h);
            AddImage(rt, color, false, false);
            return rt;
        }

        public static Button MakeButton(Transform parent, string name, float x, float y, float w, float h,
            string label, Action onClick, ButtonStyle style = ButtonStyle.Primary, int fontSize = 23)
        {
            Color bg, border, fg, hover;
            switch (style)
            {
                case ButtonStyle.Primary:
                    bg = Theme.GoldBright; border = Theme.Gold; fg = Theme.Hex("#111827"); hover = Theme.Hex("#FFE7B5");
                    break;
                case ButtonStyle.Danger:
                    bg = Theme.Hex("#3B1D2A"); border = Theme.Alpha(Theme.Danger, 0.8f); fg = Theme.Hex("#FFD7DB");
                    hover = Theme.Hex("#502838"); break;
                case ButtonStyle.Ghost:
                    bg = Theme.Alpha(Theme.PanelRaised, 0.0f); border = Theme.Alpha(Theme.Border, 0.75f); fg = Theme.TextSoft;
                    hover = Theme.Alpha(Theme.PanelSoft, 0.85f); break;
                case ButtonStyle.GoldOutline:
                    bg = Theme.Hex("#182437"); border = Theme.Alpha(Theme.Gold, 0.8f); fg = Theme.GoldBright;
                    hover = Theme.Hex("#22324C"); break;
                default:
                    bg = Theme.PanelSoft; border = Theme.Border; fg = Theme.Text; hover = Theme.Hex("#294064");
                    break;
            }
            return MakeButtonInternal(parent, name, x, y, w, h, label, onClick, bg, border, fg, hover, fontSize);
        }

        private static Button MakeButtonInternal(Transform parent, string name, float x, float y, float w, float h,
            string label, Action onClick, Color bg, Color border, Color fg, Color hover, int fontSize)
        {
            RectTransform root = TopLeft(AddRect(name, parent), x, y, w, h);
            AddImage(root, border, true);
            RectTransform body = StretchFull(AddRect("Bg", root));
            Stretch(body, 1.5f, 1.5f, 1.5f, 1.5f);
            Image bgImage = AddImage(body, bg, true);
            Button button = body.gameObject.AddComponent<Button>();
            button.targetGraphic = bgImage;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 1f, 1f, 1f);
            colors.pressedColor = new Color(0.82f, 0.84f, 0.9f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.45f, 0.48f, 0.55f, 0.55f);
            colors.fadeDuration = 0.08f;
            colors.colorMultiplier = 1f;
            button.colors = colors;
            Navigation nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            var hoverRelay = body.gameObject.AddComponent<HoverTint>();
            hoverRelay.Initialize(bgImage, bg, hover, button);
            if (onClick != null)
            {
                button.onClick.AddListener(() => onClick());
            }
            RectTransform labelRt = Stretch(AddRect("Label", body), 16f, 0f, 16f, 0f);
            Text text = AddText(labelRt, label, fontSize, fg, TextAnchor.MiddleCenter, FontStyle.Bold);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            button.interactable = true;
            return button;
        }

        public static InputField MakeInputField(Transform parent, string name, float x, float y, float w, float h,
            string placeholder, string initial, int characterLimit, int fontSize = 24)
        {
            RectTransform root = TopLeft(AddRect(name, parent), x, y, w, h);
            AddImage(root, Theme.Border, true);
            RectTransform fieldRt = StretchFull(AddRect("Field", root));
            Stretch(fieldRt, 1.5f, 1.5f, 1.5f, 1.5f);
            Image bg = AddImage(fieldRt, Theme.Hex("#0D1729"), true);
            InputField field = fieldRt.gameObject.AddComponent<InputField>();
            field.targetGraphic = bg;
            ColorBlock colors = field.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Theme.Hex("#DCE8FF");
            colors.pressedColor = Theme.Hex("#C5D7FF");
            colors.selectedColor = Color.white;
            colors.fadeDuration = 0.06f;
            field.colors = colors;
            field.transition = Selectable.Transition.ColorTint;
            field.lineType = InputField.LineType.SingleLine;
            field.contentType = InputField.ContentType.Standard;
            field.characterLimit = characterLimit;
            field.caretWidth = 2;
            field.customCaretColor = true;
            field.caretColor = Theme.GoldBright;
            field.selectionColor = Theme.Alpha(Theme.Gold, 0.35f);

            RectTransform textRt = Stretch(AddRect("Text", fieldRt), 22f, 0f, 22f, 0f);
            Text text = AddText(textRt, string.Empty, fontSize, Theme.Text, TextAnchor.MiddleLeft, FontStyle.Normal);
            text.supportRichText = false;
            Text placeholderText = null;
            if (!string.IsNullOrEmpty(placeholder))
            {
                RectTransform phRt = Stretch(AddRect("Placeholder", fieldRt), 22f, 0f, 22f, 0f);
                placeholderText = AddText(phRt, placeholder, fontSize, Theme.Muted, TextAnchor.MiddleLeft, FontStyle.Italic);
                placeholderText.supportRichText = false;
            }
            field.textComponent = text;
            field.placeholder = placeholderText;
            field.text = initial ?? string.Empty;
            return field;
        }

        /// <summary>
        /// Чекбокс или radio-кнопка в виде кликабельной строки: квадрат/кружок слева и подпись.
        /// Для radio передайте общий ToggleGroup; для одиночного чекбокса — group = null.
        /// </summary>
        public static Toggle MakeToggle(Transform parent, string name, float x, float y, float w, float h,
            string label, ToggleGroup group, bool isOn, Action<bool> onChanged, bool circular = false, int fontSize = 18)
        {
            RectTransform root = TopLeft(AddRect(name, parent), x, y, w, h);
            Image rowBg = AddImage(root, Theme.Alpha(Theme.PanelRaised, 0.78f), true);
            Toggle toggle = root.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = rowBg;
            toggle.transition = Selectable.Transition.ColorTint;
            ColorBlock cb = toggle.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = Theme.Hex("#DBE7FF");
            cb.pressedColor = Theme.Hex("#B8CDF6");
            cb.selectedColor = Color.white;
            cb.fadeDuration = 0.06f;
            toggle.colors = cb;

            float box = Mathf.Min(26f, h - 10f);
            float boxY = (h - box) * 0.5f;
            RectTransform boxOuter = TopLeft(AddRect("BoxOuter", root), 10f, boxY, box, box);
            AddImage(boxOuter, Theme.Alpha(Theme.Border, 0.95f), false, !circular);
            RectTransform boxInner = StretchFull(AddRect("BoxInner", boxOuter));
            Stretch(boxInner, 2f, 2f, 2f, 2f);
            Image innerImage = AddImage(boxInner, Theme.Hex("#0C1729"), true, !circular);
            toggle.targetGraphic = innerImage;
            // Клик по внешней рамке тоже должен доходить до Toggle.
            Image outerImage = boxOuter.GetComponent<Image>();
            if (outerImage != null) outerImage.raycastTarget = false;

            RectTransform check = TopLeft(AddRect("Checkmark", boxInner), circular ? 5f : 4f, circular ? 5f : 4f,
                box - (circular ? 14f : 12f), box - (circular ? 14f : 12f));
            Image checkImage = AddImage(check, Theme.GoldBright, false, !circular);
            checkImage.raycastTarget = false;
            toggle.graphic = checkImage;
            toggle.toggleTransition = Toggle.ToggleTransition.Fade;

            RectTransform labelRt = TopLeft(AddRect("Label", root), box + 20f, 0f, w - box - 28f, h);
            Text text = AddText(labelRt, label, fontSize, Theme.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            text.raycastTarget = false;

            if (group != null)
            {
                toggle.group = group;
            }
            toggle.isOn = false;
            if (isOn)
            {
                toggle.isOn = true;
            }
            if (group != null)
            {
                group.allowSwitchOff = false;
            }
            if (onChanged != null)
            {
                toggle.onValueChanged.AddListener(value => onChanged(value));
            }
            return toggle;
        }

        public static Image AddGlow(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            RectTransform rt = TopLeft(AddRect(name, parent), x, y, w, h);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = GlowSprite;
            img.type = Image.Type.Simple;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Image AddVerticalGradient(Transform parent, string name, Color top, Color bottom)
        {
            RectTransform rt = StretchFull(AddRect(name, parent));
            Image img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = true;
            Texture2D tex = new Texture2D(2, 64, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color[2 * 64];
            for (int y = 0; y < 64; y++)
            {
                Color c = Color.Lerp(bottom, top, y / 63f);
                pixels[y * 2] = c;
                pixels[y * 2 + 1] = c;
            }
            tex.SetPixels(pixels);
            tex.Apply();
            img.sprite = Sprite.Create(tex, new Rect(0, 0, 2, 64), new Vector2(0.5f, 0.5f), 100f);
            img.type = Image.Type.Simple;
            return img;
        }

        /// <summary>Горизонтальный градиент с прозрачностью: слева плотное стекло, справа чистое поле.</summary>
        public static Image AddHorizontalFade(Transform parent, string name, Color left, Color middle, Color right, float midpoint = 0.58f)
        {
            RectTransform rt = StretchFull(AddRect(name, parent));
            Image img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = true;
            const int w = 128;
            const int h = 4;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color[w * h];
            for (int x = 0; x < w; x++)
            {
                float t = x / (float)(w - 1);
                Color c = t < midpoint
                    ? Color.Lerp(left, middle, t / midpoint)
                    : Color.Lerp(middle, right, (t - midpoint) / (1f - midpoint));
                for (int y = 0; y < h; y++) pixels[y * w + x] = c;
            }
            tex.SetPixels(pixels);
            tex.Apply();
            img.sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            img.type = Image.Type.Simple;
            return img;
        }

        public static void AddSoftShadow(Text text, float distance = 5f, float alpha = 0.45f)
        {
            Shadow shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, alpha);
            shadow.effectDistance = new Vector2(0f, -distance);
            shadow.useGraphicAlpha = true;
        }

        // ── Процедурные спрайты ──

        private static Sprite BuildRoundedSprite(int size, float radius, float border)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f - size * 0.5f;
                    float py = y + 0.5f - size * 0.5f;
                    float halfSize = size * 0.5f - border;
                    float qx = Mathf.Abs(px) - halfSize + radius;
                    float qy = Mathf.Abs(py) - halfSize + radius;
                    float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
                    float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
                    float sd = outside + inside - radius;
                    float alpha = Mathf.Clamp01(0.5f - sd);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            float b = border + 2f;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(b, b, b, b));
        }

        private static Sprite BuildCircleSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float alpha = Mathf.Clamp01((0.97f - r) * size * 0.5f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Мобильная доступность: вокруг каждого Selectable (кнопка, чекбокс, input-поле)
        /// добавляется прозрачная зона касания, если текущая меньше ~48 dp. События
        /// всплывают к исходному Button/Toggle/InputField, поэтому логика не меняется.
        /// </summary>
        public static void ExpandTouchTargets(RectTransform root, float minDp)
        {
            if (root == null) return;
            Canvas canvas = root.GetComponentInParent<Canvas>();
            float scale = canvas != null && canvas.scaleFactor > 0.01f ? canvas.scaleFactor : 1f;
            float dpi = Screen.dpi > 1f ? Screen.dpi : 160f;
            float minVirtual = (minDp * dpi / 160f) / scale;
            Selectable[] selectables = root.GetComponentsInChildren<Selectable>(true);
            for (int i = 0; i < selectables.Length; i++)
            {
                Selectable selectable = selectables[i];
                if (selectable == null) continue;
                RectTransform rt = selectable.transform as RectTransform;
                if (rt == null || rt.Find("TouchTarget48") != null) continue;
                float w = rt.rect.width;
                float h = rt.rect.height;
                if (w >= minVirtual && h >= minVirtual) continue;
                var go = new GameObject("TouchTarget48", typeof(RectTransform), typeof(Image));
                RectTransform pad = (RectTransform)go.transform;
                pad.SetParent(rt, false);
                pad.anchorMin = new Vector2(0.5f, 0.5f);
                pad.anchorMax = new Vector2(0.5f, 0.5f);
                pad.pivot = new Vector2(0.5f, 0.5f);
                pad.anchoredPosition = Vector2.zero;
                pad.sizeDelta = new Vector2(Mathf.Max(0f, minVirtual - w) + 8f,
                    Mathf.Max(0f, minVirtual - h) + 8f);
                Image image = go.GetComponent<Image>();
                image.color = new Color(0f, 0f, 0f, 0f);
                image.raycastTarget = true;
            }
        }
    }

    /// <summary>Мягкая подсветка кнопки при наведении (меняет цвет фонового Image).</summary>
    public sealed class HoverTint : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
    {
        private Image _bg;
        private Color _normal;
        private Color _hover;
        private Button _button;

        public void Initialize(Image bg, Color normal, Color hover, Button button)
        {
            _bg = bg;
            _normal = normal;
            _hover = hover;
            _button = button;
        }

        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData eventData)
        {
            if (_button != null && _button.interactable && _bg != null)
            {
                _bg.color = _hover;
            }
        }

        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData eventData)
        {
            if (_bg != null)
            {
                _bg.color = _normal;
            }
        }

        private void OnDisable()
        {
            if (_bg != null) _bg.color = _normal;
        }
    }
}
