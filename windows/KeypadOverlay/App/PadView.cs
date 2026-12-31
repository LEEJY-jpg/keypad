using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Keypad.Core;

namespace Keypad.App
{
    // 키패드 배열 그림. 편집 모드에서는 누르면 고치기, 끌면 자리 바꾸기
    sealed class PadView : FrameworkElement
    {
        static readonly Brush sub = Ui.Gray(0.8);
        static readonly string[] turn = { IconTable.TurnLeft, null, IconTable.Icons.First(d => d.Name == "refresh").Path };

        PadLayout layout = new PadLayout();
        bool editing;
        string title = "";
        double backAlpha = 1;
        int selected = -1, hover = -1, dragFrom = -1; // 없으면 -1
        Point dragStart, dragNow;
        bool dragging;

        public Func<IList<int>> Unsent = () => new int[0]; // 키패드에 아직 보내지 않은 칸
        public Func<FillSession> Filling = () => null;     // 눌러서 채우는 중이면 그 상태
        public Action Touched = () => { };                 // 편집 모드에서 마우스를 눌렀을 때
        public Action<int> Clicked = _ => { };
        public Action<int, int> Dropped = (a, b) => { };

        public PadGeometry Geo { get; private set; } = new PadGeometry(new PadGrid());
        public PadLayout Pad { get { return layout; } set { layout = value; Refresh(); } }
        public bool Editing { get { return editing; } set { editing = value; hover = dragFrom = -1; dragging = false; InvalidateVisual(); } }
        public int Selected { get { return selected; } set { selected = value; InvalidateVisual(); } }
        // 불투명도는 배경에만 적용해서 글자는 또렷하게 둔다.
        public double BackAlpha { get { return backAlpha; } set { backAlpha = value; InvalidateVisual(); } }
        bool showKeys = true;
        public bool ShowKeys { get { return showKeys; } set { showKeys = value; InvalidateVisual(); } }
        // 비어 있지 않으면 위에 이름 줄을 둔다.
        public string Title { get { return title; } set { title = value; InvalidateVisual(); } }

        public void Refresh() { Geo = new PadGeometry(layout.Grid); InvalidateVisual(); }

        // 배율 1에서의 크기. 편집 모드에서는 아래에 버튼 줄이 생기고, 좁은 배열에서는 두 줄로 놓는다.
        public double Header { get { return title.Length == 0 ? 0 : 15; } }
        public bool Stacked { get { return Geo.Width < 300; } }
        public Size Base { get { return new Size(Geo.Width, Geo.Height + Header + (editing ? (Stacked ? 62 : 32) : 0)); } }
        double Factor { get { return ActualWidth / Geo.Width; } }

        // 배율 1에서의 칸 위치(이름 줄 아래 기준)와 화면에서의 칸 위치
        Rect Area(int i)
        {
            var b = i < PadGrid.MaxKeys ? Geo.Keys[i] : Geo.Actions[(i - PadGrid.MaxKeys) / 3][(i - PadGrid.MaxKeys) % 3];
            return ToRect(b);
        }
        public Rect CellRect(int i) { var r = Area(i); return new Rect(r.X * Factor, (r.Y + Header) * Factor, r.Width * Factor, r.Height * Factor); }

        // 칸 번호는 PadLayout 참고. 없으면 -1
        public int IndexAt(Point p)
        {
            foreach (int i in layout.Visible) if (CellRect(i).Contains(p)) return i;
            return -1;
        }

        public int IndexOf(string shortcut)
        {
            foreach (int i in layout.Visible) if (shortcut != null && layout.Neutral(i) == shortcut) return i;
            return -1;
        }

        // ---- 마우스
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            if (!editing) return; // 창이 받아 옮긴다.
            e.Handled = true; Press(e.GetPosition(this));
            if (dragFrom >= 0) CaptureMouse();
        }
        protected override void OnMouseMove(MouseEventArgs e) { if (editing) MoveTo(e.GetPosition(this)); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if (!editing) return;
            e.Handled = true; Release(e.GetPosition(this)); ReleaseMouseCapture();
        }
        protected override void OnMouseLeave(MouseEventArgs e) { if (dragFrom < 0) Hover(-1); }
        protected override void OnLostMouseCapture(MouseEventArgs e) { dragFrom = -1; dragging = false; InvalidateVisual(); }

        void Hover(int i) { if (hover != i) { hover = i; InvalidateVisual(); } }

        // 자체 시험에서도 쓴다.
        public void Press(Point p)
        {
            int i = IndexAt(p);
            if (Filling() != null) { if (i >= 0) Clicked(i); return; }
            Touched();
            dragFrom = i; dragStart = dragNow = p; dragging = false;
        }
        public void MoveTo(Point p)
        {
            if (dragFrom >= 0) { dragNow = p; if ((p - dragStart).Length > 5) dragging = true; InvalidateVisual(); }
            Hover(IndexAt(p));
        }
        public void Release(Point p)
        {
            int from = dragFrom, to = IndexAt(p); bool moved = dragging;
            dragFrom = -1; dragging = false; InvalidateVisual();
            if (from < 0) return;
            if (!moved) Clicked(from); else if (to >= 0 && to != from) Dropped(from, to);
        }

        // ---- 그리기
        protected override void OnRender(DrawingContext c)
        {
            if (ActualWidth <= 0) return;
            Size size = Base;
            c.PushTransform(new ScaleTransform(Factor, Factor));
            c.DrawRoundedRectangle(Ui.Gray(0.12, 0.94 * backAlpha), null, new Rect(size), 14, 14);
            if (editing) c.DrawRoundedRectangle(null, new Pen(Ui.Orange, 3), new Rect(2, 2, size.Width - 4, size.Height - 4), 12, 12);
            if (Header > 0) Text(c, title, new Rect(10, 4, size.Width - 20, Header), 10.5, 9, FontWeights.Medium, Ui.Gray(0.85));
            c.PushTransform(new TranslateTransform(0, Header));

            var colors = CellColor.ForKeys(layout);
            for (int i = 0; i < Geo.Keys.Length; i++) DrawKey(c, ToRect(Geo.Keys[i]), layout.Cells[i], colors[i]);
            for (int n = 0; n < Geo.Panels.Length; n++) DrawKnob(c, n);

            foreach (int i in Unsent()) { var r = Area(i); c.DrawEllipse(Ui.Orange, null, new Point(r.Right - 7.5, r.Top + 7.5), 3.5, 3.5); }
            var fill = Filling();
            if (fill != null)
            {
                foreach (int i in fill.Got.Keys.Where(k => k != fill.Current))
                {
                    var r = Area(i); var dot = new Rect(r.Right - 14, r.Top + 3, 11, 11);
                    c.DrawEllipse(Ui.Green, null, new Point(dot.X + 5.5, dot.Y + 5.5), 5.5, 5.5);
                    Ui.Shape(c, IconTable.Check, dot, 7, Brushes.Black);
                }
                if (fill.Current >= 0) c.DrawRoundedRectangle(Ui.Gray(1, 0.22), null, Area(fill.Current), 7, 7);
            }
            if (editing) DrawMarks(c, colors);
            c.Pop(); c.Pop();
        }

        void DrawMarks(DrawingContext c, CellColor[] colors)
        {
            Action<int, double, double> ring = (i, alpha, w) =>
            {
                var r = Area(i); r.Inflate(-w / 2, -w / 2);
                c.DrawRoundedRectangle(null, new Pen(Ui.Gray(1, alpha), w), r, 7, 7);
            };
            var shown = layout.Visible.ToList();
            if (shown.Contains(selected)) ring(selected, 1, 2);
            if (shown.Contains(hover) && hover != selected && !(dragging && hover == dragFrom)) ring(hover, dragging ? 1 : 0.5, dragging ? 2.5 : 1.5);
            if (!dragging || dragFrom < 0) return;
            ring(dragFrom, 0.35, 1.5);
            // 놓을 자리가 보이도록 조금 작게, 배경이 비치지 않게 그린다.
            var k = Geo.Keys[0]; double w2 = k.W - 10, h2 = k.H - 6;
            var at = new Rect(dragNow.X / Factor - w2 / 2, dragNow.Y / Factor - Header - h2 / 2, w2, h2);
            c.DrawRoundedRectangle(Ui.Gray(0.12), null, at, 8, 8);
            DrawKey(c, at, layout.Cells[dragFrom], dragFrom < PadGrid.MaxKeys ? colors[dragFrom] : null);
        }

        // 아이콘, 설명, 단축키를 있는 것만 가운데에 쌓는다.
        // 설명 아래에 적을 단축키. 설명이 없으면 이름 자리에 단축키가 나오고, 숨겼어도 편집하는 동안에는 보인다.
        // 키마다 정한 것이 있으면 설정보다 먼저 따른다.
        public bool Shows(Cell cell) { return cell.Shows ?? showKeys; }
        public string Subtitle(Cell cell) { return cell.Label.Length == 0 || !(Shows(cell) || editing) ? "" : Shortcut.Show(cell.Shortcut); }

        void DrawKey(DrawingContext c, Rect r, Cell cell, CellColor color)
        {
            c.DrawRoundedRectangle(color == null ? Ui.Gray(0.23, backAlpha) : Ui.Rgb(color.Rgb, backAlpha), null, r, 8, 8);
            var icon = Icons.Of(cell);
            string keys = Shortcut.Show(cell.Shortcut), name = cell.Label.Length == 0 ? keys : cell.Label, combo = Subtitle(cell);
            if (name.Length == 0 && icon == null)
            {
                if (editing) Ui.Shape(c, "M12 5v14M5 12h14", r, 14, Ui.Gray(0.6));
                return;
            }
            // 단축키를 숨겨 자리가 남으면 아이콘과 설명을 조금 키운다.
            double big = combo.Length == 0 && cell.Label.Length > 0 && keys.Length > 0 ? 1.15 : 1;
            double iconH = icon == null ? 0 : 21 * big, nameH = (icon == null ? 19 : 16) * big, comboH = combo.Length == 0 ? 0 : 13;
            double x = r.X + 3, w = r.Width - 6, y = r.Y + (r.Height - iconH - nameH - comboH) / 2;
            if (icon != null) Ui.Icon(c, Dpi, icon, new Rect(x, y + 1, w, iconH - 2), 15 * big, Brushes.White);
            Text(c, name, new Rect(x, y + iconH, w, nameH), (icon == null ? 14 : 12) * big, 8.5, FontWeights.SemiBold, Brushes.White);
            // 편집하는 동안에만 보이는 단축키는 흐리게
            if (comboH > 0) Text(c, combo, new Rect(x, y + iconH + nameH, w, comboH), 10, 7.5, FontWeights.Normal, Shows(cell) ? sub : Ui.Gray(0.8, 0.4));
        }

        void DrawKnob(DrawingContext c, int n)
        {
            var cells = Enumerable.Range(0, 3).Select(a => layout.Cells[PadLayout.KnobIndex(n, a)]).ToArray();
            // 예전 설정의 "↺ 확대"에서 앞의 기호는 그림과 겹치므로 뺀다.
            var names = cells.Select(x => x.Label.Length == 0 ? Shortcut.Show(x.Shortcut) : x.Label.TrimStart('↺', '●', '↻', ' ')).ToArray();
            var at = Geo.Actions[n].Select(ToRect).ToArray();
            var style = PadGeometry.Style(Geo.Panels[n]);
            c.DrawRoundedRectangle(Ui.Gray(0.18, backAlpha), null, ToRect(Geo.Panels[n]), 8, 8);
            for (int i = 0; i < 3; i++)
            {
                var r = at[i];
                if (style == PanelStyle.Rows)
                {
                    if (i == 1) c.DrawEllipse(sub, null, new Point(r.X + 11, r.Y + r.Height / 2), 2.5, 2.5);
                    else Ui.Shape(c, turn[i], new Rect(r.X + 5, r.Y, 12, r.Height), 9, sub);
                    Text(c, names[i], new Rect(r.X + 20, r.Y, r.Width - 22, r.Height), Math.Min(11, r.Height * 0.7), 8, FontWeights.Medium, Brushes.White, TextAlignment.Left);
                    continue;
                }
                bool big = style == PanelStyle.Dial && i == 1;
                double h = big ? 14 : 13;
                var top = new Rect(r.X, r.Y + 2, r.Width, Math.Max(0, r.Height - h - 4));
                var icon = Icons.Of(cells[i]);
                double size = 13;
                if (i == 1)
                {
                    double d = Math.Max(0, Math.Min(top.Height, top.Width) - 2);
                    var center = new Point(top.X + top.Width / 2, top.Y + top.Height / 2);
                    c.DrawEllipse(Ui.Gray(0.27, backAlpha), new Pen(Ui.Gray(0.6), 1.5), center, d / 2, d / 2);
                    top = new Rect(center.X - d * 0.3, center.Y - d * 0.3, d * 0.6, d * 0.6); size = big ? 19 : 12;
                }
                if (icon != null) Ui.Icon(c, Dpi, icon, top, size, Brushes.White);
                else if (i != 1) Ui.Shape(c, turn[i], top, size, sub);
                Text(c, names[i], new Rect(r.X + 1, r.Bottom - h - 1, r.Width - 2, h), big ? 10.5 : 10, 7.5, FontWeights.Medium, Brushes.White);
            }
        }

        static Rect ToRect(Box b) { return new Rect(b.X, b.Y, b.W, b.H); }
        double Dpi { get { return VisualTreeHelper.GetDpi(this).PixelsPerDip; } }
        void Text(DrawingContext c, string s, Rect r, double size, double min, FontWeight weight, Brush brush, TextAlignment align = TextAlignment.Center) { Ui.Text(c, Dpi, s, r, size, min, weight, brush, align); }
    }
}
