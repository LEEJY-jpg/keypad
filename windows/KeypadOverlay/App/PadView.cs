using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Keypad.Core;

namespace Keypad.App
{
    // 키패드 배열 그림
    sealed class PadView : FrameworkElement
    {
        static readonly FontFamily Font = new FontFamily("Segoe UI, Malgun Gothic");
        PadLayout layout = new PadLayout();
        bool editing;

        public PadGeometry Geo { get; private set; } = new PadGeometry(new PadGrid());
        public PadLayout Pad { get { return layout; } set { layout = value; Refresh(); } }
        public bool Editing { get { return editing; } set { editing = value; InvalidateVisual(); } }

        public void Refresh() { Geo = new PadGeometry(layout.Grid); InvalidateVisual(); }

        double Factor { get { return ActualWidth / Geo.Width; } }

        public Box CellBox(int i) { return i < PadGrid.MaxKeys ? Geo.Keys[i] : Geo.Actions[(i - PadGrid.MaxKeys) / 3][(i - PadGrid.MaxKeys) % 3]; }

        // 칸 번호는 PadLayout 참고. 없으면 -1
        public int IndexAt(Point p)
        {
            double x = p.X / Factor, y = p.Y / Factor;
            foreach (int i in layout.Visible) if (CellBox(i).Contains(x, y)) return i;
            return -1;
        }

        public int IndexOf(string shortcut)
        {
            foreach (int i in layout.Visible) if (shortcut != null && layout.Cells[i].Shortcut == shortcut) return i;
            return -1;
        }

        protected override void OnRender(DrawingContext c)
        {
            if (ActualWidth <= 0) return;
            c.PushTransform(new ScaleTransform(Factor, Factor));
            c.DrawRoundedRectangle(Gray(0.13, 0.94), null, new Rect(0, 0, Geo.Width, Geo.Height), 12, 12);
            if (editing) c.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(Color.FromRgb(0xFF, 0x95, 0x00)), 3), new Rect(2, 2, Geo.Width - 4, Geo.Height - 4), 10, 10);

            Brush ink = Gray(0.12), sub = Gray(0.36);
            for (int i = 0; i < Geo.Keys.Length; i++)
            {
                var b = Geo.Keys[i]; var cell = layout.Cells[i];
                c.DrawRoundedRectangle(Gray(0.96), null, ToRect(b), 6, 6);
                bool note = cell.Label.Length > 0;
                var s = Shortcut.Parse(cell.Shortcut);
                double x = b.X + 2, w = b.W - 4, h = note ? 27 : b.H, y = b.Y + (note ? 1 : 0);
                if (s != null && s.ModText.Length > 0) // "Ctrl+Alt"는 위에 작게, 키는 아래에 크게
                {
                    double top = y + (h - 26) / 2;
                    Text(c, s.ModText, new Rect(x, top, w, 11), 8.5, 6, FontWeights.Medium, ink);
                    Text(c, s.KeyText, new Rect(x, top + 10, w, 16), 13, 8, FontWeights.SemiBold, ink);
                }
                else Text(c, Shortcut.Show(cell.Shortcut), new Rect(x, y, w, h), 14, 8, FontWeights.SemiBold, ink);
                if (note) Text(c, cell.Label, new Rect(x, b.Y + 27, w, 13), 9.5, 8, FontWeights.Normal, sub);
            }
            for (int n = 0; n < Geo.Panels.Length; n++)
            {
                c.DrawRoundedRectangle(Gray(0.27), null, ToRect(Geo.Panels[n]), 6, 6);
                for (int a = 0; a < 3; a++)
                {
                    var cell = layout.Cells[PadLayout.KnobIndex(n, a)]; var b = Geo.Actions[n][a];
                    Text(c, cell.Label.Length > 0 ? cell.Label : Shortcut.Show(cell.Shortcut), ToRect(b), Math.Min(11.5, b.H * 0.72), 7, FontWeights.Medium, Brushes.White);
                }
            }
            c.Pop();
        }

        static Rect ToRect(Box b) { return new Rect(b.X, b.Y, b.W, b.H); }

        static Brush Gray(double white, double alpha = 1)
        {
            byte v = (byte)Math.Round(white * 255);
            return new SolidColorBrush(Color.FromArgb((byte)Math.Round(alpha * 255), v, v, v));
        }

        // 넘치면 min까지 줄이고, 그래도 넘치면 끝을 줄임표로 자른다.
        void Text(DrawingContext c, string s, Rect r, double size, double min, FontWeight weight, Brush brush)
        {
            if (string.IsNullOrEmpty(s)) return;
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            Func<double, FormattedText> make = z => new FormattedText(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(Font, FontStyles.Normal, weight, FontStretches.Normal), z, brush, dpi);
            var t = make(size);
            if (t.WidthIncludingTrailingWhitespace > r.Width) t = make(Math.Max(min, size * r.Width / t.WidthIncludingTrailingWhitespace * 0.98));
            t.MaxTextWidth = r.Width; t.MaxLineCount = 1; t.Trimming = TextTrimming.CharacterEllipsis; t.TextAlignment = TextAlignment.Center;
            c.DrawText(t, new Point(r.X, r.Y + (r.Height - t.Height) / 2));
        }
    }
}
