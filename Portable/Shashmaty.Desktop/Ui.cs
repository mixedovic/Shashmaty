using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Shashmaty.Desktop
{
    /// <summary>Палитра и небольшие фабрики WPF-элементов для автономного Windows-клиента.</summary>
    public static class Ui
    {
        public static readonly Color CInk = Hex("#050912");
        public static readonly Color CNight = Hex("#091324");
        public static readonly Color CPanel = Hex("#0E1A2E");
        public static readonly Color CPanelRaised = Hex("#16263F");
        public static readonly Color CPanelSoft = Hex("#1D2F4B");
        public static readonly Color CBorder = Hex("#2B3F60");
        public static readonly Color CGold = Hex("#E4B96B");
        public static readonly Color CGoldBright = Hex("#FFDA95");
        public static readonly Color CText = Hex("#F5EFE2");
        public static readonly Color CTextSoft = Hex("#CBD4E3");
        public static readonly Color CMuted = Hex("#8EA0BB");
        public static readonly Color CMint = Hex("#5CE3BB");
        public static readonly Color CRose = Hex("#FF7585");
        public static readonly Color CSky = Hex("#6FA8FF");
        public static readonly Color CDanger = Hex("#FF5C6C");
        public static readonly Color CSuccess = Hex("#69E39A");

        public static readonly FontFamily AppFont = new FontFamily("Segoe UI");

        public static Color Hex(string hex)
        {
            hex = hex.TrimStart('#');
            byte r = byte.Parse(hex.Substring(0, 2), System.Globalization.NumberStyles.HexNumber);
            byte g = byte.Parse(hex.Substring(2, 2), System.Globalization.NumberStyles.HexNumber);
            byte b = byte.Parse(hex.Substring(4, 2), System.Globalization.NumberStyles.HexNumber);
            byte a = hex.Length >= 8 ? byte.Parse(hex.Substring(6, 2), System.Globalization.NumberStyles.HexNumber) : (byte)255;
            return Color.FromArgb(a, r, g, b);
        }

        public static SolidColorBrush Solid(Color c, double alpha = 1.0)
        {
            var b = new SolidColorBrush(Color.FromArgb((byte)Math.Round(Math.Clamp(alpha, 0, 1) * c.A), c.R, c.G, c.B));
            b.Freeze();
            return b;
        }

        public static SolidColorBrush Solid(string hex, double alpha = 1.0)
        {
            return Solid(Hex(hex), alpha);
        }

        public static LinearGradientBrush Linear(Color from, Color to, double angle = 90)
        {
            var brush = new LinearGradientBrush(from, to, angle);
            brush.Freeze();
            return brush;
        }

        public static Border Frame(UIElement child, Color background, Color border, double radius = 18, double thickness = 1,
            Thickness? padding = null)
        {
            var b = new Border
            {
                Background = new SolidColorBrush(background),
                BorderBrush = new SolidColorBrush(border),
                BorderThickness = new Thickness(thickness),
                CornerRadius = new CornerRadius(radius),
                Padding = padding ?? new Thickness(0),
                Child = child
            };
            return b;
        }

        public static Border Card(UIElement child, Color background, Color border, double radius = 18, double thickness = 1,
            Thickness? padding = null)
        {
            return Frame(child, background, border, radius, thickness, padding);
        }

        public static TextBlock Text(string text, double size, Color color, FontWeight? weight = null, bool wrap = false,
            TextAlignment align = TextAlignment.Left)
        {
            return new TextBlock
            {
                Text = text ?? string.Empty,
                FontFamily = AppFont,
                FontSize = size,
                Foreground = new SolidColorBrush(color),
                FontWeight = weight ?? FontWeights.Normal,
                TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
                TextAlignment = align,
                TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis
            };
        }

        public static TextBlock GoldLabel(string text, double size = 12)
        {
            return Text(text, size, CGold, FontWeights.Bold);
        }

        // ── Кнопки с собственной скруглённой темой ──

        public static readonly Style PrimaryButton = MakeButtonStyle("#FFDA95", "#FFE8BC", "#D7AE6A", "#111827", "#E4B96B");
        public static readonly Style SecondaryButton = MakeButtonStyle("#1D2F4B", "#294267", "#17263F", "#F5EFE2", "#2B3F60");
        public static readonly Style GhostButton = MakeButtonStyle("#111D31", "#1B2C46", "#0D182A", "#CBD4E3", "#314665");
        public static readonly Style OutlineButton = MakeButtonStyle("#152337", "#22344F", "#0F1C30", "#FFDA95", "#B38B4F");
        public static readonly Style DangerButton = MakeButtonStyle("#3B1D2A", "#512838", "#2D1520", "#FFD7DB", "#B34D5C");

        private static Style MakeButtonStyle(string bg, string hover, string pressed, string fg, string border)
        {
            var style = new Style(typeof(Button));
            style.Setters.Add(new Setter(Control.BackgroundProperty, Solid(bg)));
            style.Setters.Add(new Setter(Control.ForegroundProperty, Solid(fg)));
            style.Setters.Add(new Setter(Control.BorderBrushProperty, Solid(border)));
            style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1.2)));
            style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(16, 9, 16, 9)));
            style.Setters.Add(new Setter(Control.FontFamilyProperty, AppFont));
            style.Setters.Add(new Setter(Control.FontSizeProperty, 16.0));
            style.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
            style.Setters.Add(new Setter(Control.CursorProperty, Cursors.Hand));
            style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Center));
            style.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
            style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 42.0));
            style.Setters.Add(new Setter(Control.TemplateProperty, BuildButtonTemplate(bg, hover, pressed, border)));
            var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45));
            style.Triggers.Add(disabled);
            return style;
        }

        private static ControlTemplate BuildButtonTemplate(string bg, string hover, string pressed, string border)
        {
            var template = new ControlTemplate(typeof(Button));
            var frame = new FrameworkElementFactory(typeof(Border));
            frame.Name = "Frame";
            frame.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
            frame.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            frame.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            frame.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
            frame.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);
            presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            frame.AppendChild(presenter);
            template.VisualTree = frame;

            var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverTrigger.Setters.Add(new Setter(Control.BackgroundProperty, Solid(hover)));
            template.Triggers.Add(hoverTrigger);
            var pressedTrigger = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressedTrigger.Setters.Add(new Setter(Control.BackgroundProperty, Solid(pressed)));
            template.Triggers.Add(pressedTrigger);
            return template;
        }

        public static Button Button(string text, Action onClick, Style style = null, double fontSize = 16)
        {
            var b = new Button
            {
                Content = text,
                Style = style ?? PrimaryButton,
                FontSize = fontSize
            };
            if (onClick != null)
            {
                b.Click += (s, e) => onClick();
            }
            return b;
        }

        /// <summary>Поле ввода в скруглённой рамке. Подпись задаётся отдельно над полем.</summary>
        public static TextBox TextBox(string initial, int maxLength = 0, double fontSize = 20)
        {
            var tb = new TextBox
            {
                Text = initial ?? string.Empty,
                FontFamily = AppFont,
                FontSize = fontSize,
                Foreground = Solid(CText),
                Background = Solid("#0D1729"),
                BorderBrush = Solid(CBorder),
                BorderThickness = new Thickness(1.3),
                CaretBrush = Solid(CGoldBright),
                SelectionBrush = Solid(CGold, 0.45),
                Padding = new Thickness(14, 10, 14, 10),
                MinHeight = 46,
                VerticalContentAlignment = VerticalAlignment.Center,
                MaxLength = maxLength > 0 ? maxLength : 0
            };
            return tb;
        }

        public static StackPanel VStack(double gap = 10)
        {
            return new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0) };
        }
    }
}
