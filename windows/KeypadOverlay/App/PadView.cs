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
        bool white;
        public bool White { get { return white; } set { white = value; InvalidateVisual(); } } // 키캡 색
        PadLook Look { get { return white ? PadLook.White : PadLook.Black; } }
        // 키캡이 많이 비치면 글자가 뒤 화면에 묻히므로 판보다 덜 투명하게 한다.
        double CapAlpha { get { return 0.7 + 0.3 * backAlpha; } }
        public bool Preview; // 배열 설정창의 미리보기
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
        // 판 위에 바로 쓰는 흰 글자의 바탕. 판과 겹친 진하기가 키캡과 비슷해지게 하고, 불투명도 100%에서는 아무것도 그리지 않는다.
        void DrawBacking(DrawingContext c, Rect r)
        {
            double plate = 0.94 * backAlpha, want = 0.94 * CapAlpha;
            c.DrawRoundedRectangle(Ui.Rgb(Look.Plate, 1 - (1 - want) / (1 - plate)), null, r, 8, 8);
        }

        protected override void OnRender(DrawingContext c)
        {
            if (ActualWidth <= 0) return;
            Size size = Base;
            c.PushTransform(new ScaleTransform(Factor, Factor));
            c.DrawRoundedRectangle(Ui.Rgb(Look.Plate, 0.94 * backAlpha), null, new Rect(size), 14, 14);
            c.DrawRoundedRectangle(null, new Pen(Ui.Rgb(Look.Edge, backAlpha), 1), new Rect(0.5, 0.5, size.Width - 1, size.Height - 1), 13.5, 13.5);
            if (Header > 0) DrawBacking(c, new Rect(8, 4, size.Width - 16, Header));
            if (Header > 0) Text(c, title, new Rect(10, 4, size.Width - 20, Header), 10.5, 9, FontWeights.Medium, Ui.Gray(0.85));
            c.PushTransform(new TranslateTransform(0, Header));

            var colors = CellColor.ForKeys(layout);
            for (int i = 0; i < Geo.Keys.Length; i++) DrawKey(c, ToRect(Geo.Keys[i]), layout.Cells[i], colors[i]);
            for (int n = 0; n < Geo.Panels.Length; n++) DrawKnob(c, n);

            if (editing) DrawBacking(c, new Rect(4, Geo.Height - 5, size.Width - 8, size.Height - Geo.Height - Header));
            foreach (int i in Unsent())
            {
                var r = Area(i);
                c.DrawEllipse(Ui.Rgb(i < PadGrid.MaxKeys && colors[i] == null ? Look.Dot : PadLook.PlateDot), null, new Point(r.Right - 11.5, r.Top + 9.5), 3.5, 3.5);
            }
            var fill = Filling();
            if (fill != null)
            {
                foreach (int i in fill.Got.Keys.Where(k => k != fill.Current))
                {
                    var r = Area(i); var dot = new Rect(r.Right - 17, r.Top + 4, 11, 11);
                    c.DrawEllipse(Ui.Green, null, new Point(dot.X + 5.5, dot.Y + 5.5), 5.5, 5.5);
                    Ui.Shape(c, IconTable.Check, dot, 7, Brushes.Black);
                }
                if (fill.Current >= 0) c.DrawRoundedRectangle(Ui.Rgb(white && fill.Current < PadGrid.MaxKeys ? 0x007AFF : 0xFFFFFF, 0.22), null, Area(fill.Current), 7, 7);
            }
            if (editing) DrawMarks(c, colors);
            c.Pop(); c.Pop();
        }

        void DrawMarks(DrawingContext c, CellColor[] colors)
        {
            // 키의 테두리는 흰 키캡에서도 보이게 키캡 바깥의 판 위에 그린다.
            Action<int, double, double> ring = (i, alpha, w) =>
            {
                bool key = i < PadGrid.MaxKeys; double d = key ? w / 2 + 0.5 : -w / 2, round = key ? 9 : 7;
                var r = Area(i); r.Inflate(d, d);
                c.DrawRoundedRectangle(null, new Pen(Ui.Gray(1, alpha), w), r, round, round);
            };
            var shown = layout.Visible.ToList();
            if (shown.Contains(selected)) ring(selected, 1, 2);
            if (shown.Contains(hover) && hover != selected && !(dragging && hover == dragFrom)) ring(hover, dragging ? 1 : 0.5, dragging ? 2.5 : 1.5);
            if (!dragging || dragFrom < 0) return;
            ring(dragFrom, 0.35, 1.5);
            // 놓을 자리가 보이도록 조금 작게, 배경이 비치지 않게 그린다.
            var k = Geo.Keys[0]; double w2 = k.W - 10, h2 = k.H - 6;
            var at = new Rect(dragNow.X / Factor - w2 / 2, dragNow.Y / Factor - Header - h2 / 2, w2, h2);
            c.DrawRoundedRectangle(Ui.Rgb(Look.Plate), null, at, 8, 8);
            DrawKey(c, at, layout.Cells[dragFrom], dragFrom < PadGrid.MaxKeys ? colors[dragFrom] : null);
        }

        // 아이콘, 설명, 단축키를 있는 것만 가운데에 쌓는다.
        // 설명 아래에 적을 단축키. 설명이 없으면 이름 자리에 단축키가 나오고, 숨겼어도 편집하는 동안에는 보인다.
        // 키마다 정한 것이 있으면 설정보다 먼저 따른다.
        public bool Shows(Cell cell) { return cell.Shows ?? showKeys; }
        public string Subtitle(Cell cell) { return cell.Label.Length == 0 || !(Shows(cell) || editing) ? "" : Shortcut.Show(cell.Shortcut); }

        // 밝은 윗면과 어두운 옆면으로 된 키캡. 반투명해도 두 색이 겹치지 않게 옆면은 테두리만 칠한다.
        void DrawKey(DrawingContext c, Rect r, Cell cell, CellColor color)
        {
            var cap = new Rect(r.X + 3, r.Y + 2, r.Width - 6, r.Height - 8);
            var side = new GeometryGroup { FillRule = FillRule.EvenOdd };
            side.Children.Add(new RectangleGeometry(r, 8, 8)); side.Children.Add(new RectangleGeometry(cap, 7, 7));
            c.DrawGeometry(Ui.Rgb(color == null ? Look.Side : Darker(color.Rgb), CapAlpha), null, side);
            c.DrawRoundedRectangle(Ui.Rgb(color == null ? Look.Top : color.Rgb, CapAlpha), null, cap, 7, 7);
            int ink = color == null ? Look.Text : 0xFFFFFF, sub = color == null ? Look.Sub : 0xE6E6E6;
            var icon = Icons.Of(cell);
            string keys = Shortcut.Show(cell.Shortcut), name = cell.Label.Length == 0 ? keys : cell.Label, combo = Subtitle(cell);
            if (name.Length == 0 && icon == null)
            {
                if (editing) Ui.Shape(c, "M12 5v14M5 12h14", cap, 14, Ui.Rgb(sub));
                return;
            }
            // 단축키를 숨겨 자리가 남으면 아이콘과 설명을 조금 키운다.
            double big = combo.Length == 0 && cell.Label.Length > 0 && keys.Length > 0 ? 1.15 : 1;
            double iconH = icon == null ? 0 : 20 * big, nameH = (icon == null ? 19 : 15) * big, comboH = combo.Length == 0 ? 0 : 13;
            double x = cap.X + 2, w = cap.Width - 4, y = cap.Y + (cap.Height - iconH - nameH - comboH) / 2;
            if (icon != null) Ui.Icon(c, Dpi, icon, new Rect(x, y + 1, w, iconH - 2), 15 * big, Ui.Rgb(ink));
            Text(c, name, new Rect(x, y + iconH, w, nameH), (icon == null ? 14 : 12) * big, 8.5, FontWeights.SemiBold, Ui.Rgb(ink));
            if (comboH == 0) return;
            // "작게"에서도 화면에서 9로 보이게 한다. Windows의 단축키는 글자가 많아 잘리지 않도록 길면 전처럼 줄인다.
            double size = Preview ? 10 : Math.Max(10, 9 / Math.Min(1, Factor));
            var line = new Rect(x, y + iconH + nameH, w, comboH);
            // 편집하는 동안에만 보이는 단축키에는 숨김 표시를 붙인다.
            if (!Shows(cell))
            {
                double tw = Math.Min(w - 14, Ui.TextWidth(Dpi, combo, size) + 2);
                line = new Rect(x + (w - tw + 14) / 2, line.Y, tw, comboH);
                Ui.Shape(c, "M2 12c3 -5 6 -7 10 -7s7 2 10 7c-3 5 -6 7 -10 7s-7 -2 -10 -7M4 21L20 3", new Rect(line.X - 14, line.Y, 12, comboH), 9, Ui.Rgb(sub));
            }
            Text(c, combo, line, size, 7.5, FontWeights.Normal, Ui.Rgb(sub));
        }

        static int Darker(int rgb)
        {
            Func<int, int> part = shift => (int)Math.Round((rgb >> shift & 255) * 0.6) << shift;
            return part(16) | part(8) | part(0);
        }

        void DrawKnob(DrawingContext c, int n)
        {
            var cells = Enumerable.Range(0, 3).Select(a => layout.Cells[PadLayout.KnobIndex(n, a)]).ToArray();
            // 예전 설정의 "↺ 확대"에서 앞의 기호는 그림과 겹치므로 뺀다.
            var names = cells.Select(x => x.Label.Length == 0 ? Shortcut.Show(x.Shortcut) : x.Label.TrimStart('↺', '●', '↻', ' ')).ToArray();
            var at = Geo.Actions[n].Select(ToRect).ToArray();
            var soft = Ui.Rgb(PadLook.OnPlate);
            DrawBacking(c, ToRect(Geo.Panels[n]));
            if (PadGeometry.Style(Geo.Panels[n]) == PanelStyle.Rows)
            {
                c.DrawRoundedRectangle(Ui.Gray(1, 0.06 * backAlpha), null, ToRect(Geo.Panels[n]), 8, 8);
                for (int i = 0; i < 3; i++)
                {
                    var r = at[i];
                    if (i == 1) c.DrawEllipse(soft, null, new Point(r.X + 11, r.Y + r.Height / 2), 2.5, 2.5);
                    else Ui.Shape(c, turn[i], new Rect(r.X + 5, r.Y, 12, r.Height), 9, soft);
                    Text(c, names[i], new Rect(r.X + 20, r.Y, r.Width - 22, r.Height), Math.Min(11, r.Height * 0.7), 8, FontWeights.Medium, Brushes.White, TextAlignment.Left);
                }
                return;
            }
            DrawDial(c, at[1], cells[1], names[1]);
            // 돌리는 방향을 먼저, 아이콘이 있으면 그 옆에
            foreach (int i in new[] { 0, 2 })
            {
                var r = at[i]; var pic = new Rect(r.X, r.Bottom - 32, r.Width, 17); double mid = r.X + r.Width / 2;
                var icon = Icons.Of(cells[i]);
                if (icon == null) Ui.Shape(c, turn[i], pic, 12, soft);
                else
                {
                    Ui.Shape(c, turn[i], new Rect(mid - 17, pic.Y, 14, 17), 10, soft);
                    Ui.Icon(c, Dpi, icon, new Rect(mid, pic.Y, 18, 17), 12, Brushes.White);
                }
                // Windows 글꼴은 조금 넓어 "볼륨 내리기"가 잘리지 않게 macOS보다 작게까지 줄인다.
                Text(c, names[i], new Rect(r.X + 1, r.Bottom - 14, r.Width - 2, 13), 10.5, 6.5, FontWeights.Medium, Brushes.White);
            }
        }

        // 위에서 본 노브. 누르기의 설명은 안에 적고, 넉넉하면 아이콘도 넣는다.
        void DrawDial(DrawingContext c, Rect r, Cell cell, string name)
        {
            double d = Math.Min(Math.Min(r.Width, r.Height), 72) - 4, half = d / 2;
            var o = new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
            var ring = new GeometryGroup { FillRule = FillRule.EvenOdd };
            ring.Children.Add(new EllipseGeometry(o, half, half)); ring.Children.Add(new EllipseGeometry(o, half - 4, half - 4));
            c.DrawGeometry(Ui.Rgb(Look.Ring, CapAlpha), null, ring);
            c.DrawEllipse(Ui.Rgb(Look.Face, CapAlpha), null, o, half - 4, half - 4);
            var pen = new Pen(Ui.Rgb(Look.Tick), 1.2);
            for (int i = 0; i < 24; i++)
            {
                var v = new Vector(Math.Cos(i * Math.PI / 12), Math.Sin(i * Math.PI / 12));
                c.DrawLine(pen, o + v * (half - 3.2), o + v * (half - 0.6));
            }
            double w = d - 12; var ink = Ui.Rgb(Look.Text);
            var icon = d >= 60 || name.Length == 0 ? Icons.Of(cell) : null;
            if (icon == null) { Text(c, name, new Rect(o.X - w / 2, o.Y - 8, w, 16), 11, 7.5, FontWeights.SemiBold, ink); return; }
            Ui.Icon(c, Dpi, icon, new Rect(o.X - 12, o.Y - (name.Length == 0 ? 10 : 19), 24, 20), 15, ink);
            Text(c, name, new Rect(o.X - w / 2 + 2, o.Y + 2, w - 4, 14), 10.5, 7.5, FontWeights.SemiBold, ink);
        }

        static Rect ToRect(Box b) { return new Rect(b.X, b.Y, b.W, b.H); }
        double Dpi { get { return VisualTreeHelper.GetDpi(this).PixelsPerDip; } }
        void Text(DrawingContext c, string s, Rect r, double size, double min, FontWeight weight, Brush brush, TextAlignment align = TextAlignment.Center) { Ui.Text(c, Dpi, s, r, size, min, weight, brush, align); }
    }
}
