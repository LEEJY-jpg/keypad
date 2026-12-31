using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Keypad.Core;

namespace Keypad.App
{
    // 여러 창에서 같이 쓰는 그리기와 부품
    static class Ui
    {
        public static readonly FontFamily Font = new FontFamily("Segoe UI, Malgun Gothic");
        public static readonly Brush Warn = Rgb(0xB45309), Green = Rgb(0x34C759);
        static readonly Dictionary<string, Geometry> shapes = new Dictionary<string, Geometry>();
        static readonly ControlTemplate flat = FlatTemplate();

        public static Brush Rgb(int rgb, double alpha = 1)
        {
            var b = new SolidColorBrush(Color.FromArgb(Byte(alpha), (byte)(rgb >> 16), (byte)(rgb >> 8 & 255), (byte)(rgb & 255)));
            b.Freeze();
            return b;
        }
        public static Brush Gray(double white, double alpha = 1) { int v = Byte(white); return Rgb(v << 16 | v << 8 | v, alpha); }
        static byte Byte(double v) { return (byte)Math.Round(Math.Max(0, Math.Min(1, v)) * 255); }

        // 24×24 칸에 맞춰 만든 그림을 r 가운데에 그린다. size는 글자 크기와 비슷한 기준의 크기
        public static void Shape(DrawingContext c, string path, Rect r, double size, Brush brush)
        {
            Geometry g;
            if (!shapes.TryGetValue(path, out g)) { g = Geometry.Parse(path); g.Freeze(); shapes[path] = g; }
            double box = Math.Min(size * 1.25, Math.Min(r.Width, r.Height)), f = box / 24;
            if (box <= 0) return;
            c.PushTransform(new MatrixTransform(f, 0, 0, f, r.X + (r.Width - box) / 2, r.Y + (r.Height - box) / 2));
            c.DrawGeometry(null, new Pen(brush, 2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, g);
            c.Pop();
        }

        public static void Icon(DrawingContext c, double dpi, IconPick icon, Rect r, double size, Brush brush)
        {
            if (icon.Def != null) Shape(c, icon.Def.Path, r, size, brush);
            else Text(c, dpi, icon.Text, r, size, 7, FontWeights.SemiBold, brush);
        }

        // 넘치면 min까지 줄이고, 그래도 넘치면 끝을 줄임표로 자른다.
        public static void Text(DrawingContext c, double dpi, string s, Rect r, double size, double min, FontWeight weight, Brush brush, TextAlignment align = TextAlignment.Center)
        {
            if (string.IsNullOrEmpty(s) || r.Width <= 0) return;
            Func<double, FormattedText> make = z => new FormattedText(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(Font, FontStyles.Normal, weight, FontStretches.Normal), z, brush, dpi);
            var t = make(size);
            if (t.WidthIncludingTrailingWhitespace > r.Width) t = make(Math.Max(min, size * r.Width / t.WidthIncludingTrailingWhitespace * 0.98));
            t.MaxTextWidth = r.Width; t.MaxLineCount = 1; t.Trimming = TextTrimming.CharacterEllipsis; t.TextAlignment = align;
            c.DrawText(t, new Point(r.X, r.Y + (r.Height - t.Height) / 2));
        }

        public static double TextWidth(double dpi, string s, double size)
        {
            return new FormattedText(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), size, Brushes.Black, dpi).WidthIncludingTrailingWhitespace;
        }

        // 마우스를 올려도 색이 바뀌지 않는 납작한 버튼
        public static Button Flat(object content)
        {
            return new Button { Template = flat, Content = content, Background = Brushes.Transparent, Padding = new Thickness(2, 0, 2, 0) };
        }

        static ControlTemplate FlatTemplate()
        {
            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            var inside = new FrameworkElementFactory(typeof(ContentPresenter));
            inside.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            inside.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(inside);
            return new ControlTemplate(typeof(Button)) { VisualTree = border };
        }

        public static Button Push(string text, Action act)
        {
            var b = new Button { Content = text, Padding = new Thickness(10, 3, 10, 3) };
            b.Click += (s, e) => act();
            return b;
        }

        public static StackPanel Line(params UIElement[] items)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var i in items) p.Children.Add(i);
            return p;
        }

        public static StackPanel Row(string label, params UIElement[] items)
        {
            var p = Line(items);
            p.Margin = new Thickness(0, 0, 0, 8);
            p.Children.Insert(0, new TextBlock { Text = label, Width = 70, VerticalAlignment = VerticalAlignment.Center });
            return p;
        }
    }

    // 버튼에 넣는 아이콘 그림
    sealed class IconView : FrameworkElement
    {
        IconDef def;
        public Brush Brush = SystemColors.ControlTextBrush;
        public IconDef Def { get { return def; } set { def = value; Visibility = value == null ? Visibility.Collapsed : Visibility.Visible; InvalidateVisual(); } }
        protected override void OnRender(DrawingContext c) { if (def != null) Ui.Shape(c, def.Path, new Rect(RenderSize), RenderSize.Height, Brush); }
    }
}
