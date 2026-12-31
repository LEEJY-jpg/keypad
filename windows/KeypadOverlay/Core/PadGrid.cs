using System;
using System.Collections.Generic;
using System.Linq;

namespace Keypad.Core
{
    public enum KnobSide { Left, Right, Top, Bottom }

    // 키 칸 수, 노브 위치, 키 번호. 노브는 목록 순서가 곧 키패드의 노브 번호다.
    public sealed class PadGrid
    {
        public const int MaxKeys = 12, MaxKnobs = 3, MaxSide = 6;
        public int Columns = 3, Rows = 2;
        public KnobSide[] Knobs = { KnobSide.Right };
        public int[] KeyIds; // 없으면 왼쪽 위부터 1, 2, 3...

        public PadGrid() { }
        public PadGrid(int columns, int rows, params KnobSide[] knobs) { Columns = columns; Rows = rows; Knobs = knobs; }

        public int KeyCount { get { return Columns * Rows; } }

        // 쓸 수 없는 배열이면 이유, 괜찮으면 null
        public string Problem
        {
            get
            {
                if (Columns < 1 || Columns > MaxSide || Rows < 1 || Rows > MaxSide) return $"가로와 세로는 1~{MaxSide}칸이어야 합니다.";
                if (KeyCount > MaxKeys) return $"키는 모두 {MaxKeys}개까지 쓸 수 있습니다. 지금은 {KeyCount}개입니다.";
                if (Knobs.Length > MaxKnobs) return $"노브는 {MaxKnobs}개까지 쓸 수 있습니다.";
                if (KeyIds == null) return null;
                if (KeyIds.Length != KeyCount) return $"키 번호를 {KeyCount}개 적어 주세요. 지금은 {KeyIds.Length}개입니다.";
                if (KeyIds.Any(i => i < 1 || i > MaxKeys)) return $"키 번호는 1~{MaxKeys}만 쓸 수 있습니다.";
                return KeyIds.Distinct().Count() != KeyIds.Length ? "같은 키 번호가 두 번 있습니다." : null;
            }
        }

        public bool Same(PadGrid o)
        {
            return Columns == o.Columns && Rows == o.Rows && Knobs.SequenceEqual(o.Knobs)
                && (KeyIds == null ? o.KeyIds == null : o.KeyIds != null && KeyIds.SequenceEqual(o.KeyIds));
        }
    }

    public struct Box
    {
        public double X, Y, W, H;
        public Box(double x, double y, double w, double h) { X = x; Y = y; W = w; H = h; }
        public double Right { get { return X + W; } }
        public double Bottom { get { return Y + H; } }
        public bool Contains(double x, double y) { return x >= X && x < Right && y >= Y && y < Bottom; }
    }

    // 노브 칸의 모양. Dial: 위에 노브, 아래에 좌우 / Columns: 가로로 셋 / Rows: 세로로 셋
    public enum PanelStyle { Dial, Columns, Rows }

    // 배율 1에서의 각 칸 위치. macOS 앱의 Geometry와 같은 계산이다.
    public sealed class PadGeometry
    {
        public readonly double Width, Height;
        public readonly Box[] Keys;
        public readonly Box[] Panels;    // 노브마다 하나
        public readonly Box[][] Actions; // 노브마다 왼쪽, 누르기, 오른쪽

        public static PanelStyle Style(Box p) { return p.W >= 150 ? PanelStyle.Columns : p.H >= 104 ? PanelStyle.Dial : PanelStyle.Rows; }

        public PadGeometry(PadGrid g)
        {
            const double margin = 8, gap = 6, sideWidth = 88, minHeight = 60, between = 4, keyW = 74, keyH = 58, pitchX = keyW + 5, pitchY = keyH + 5;
            double gridW = g.Columns * pitchX - 5, gridH = g.Rows * pitchY - 5;
            Func<KnobSide, List<int>> on = s => Enumerable.Range(0, g.Knobs.Length).Where(i => g.Knobs[i] == s).ToList();
            Func<int, double, double> span = (n, each) => n == 0 ? 0 : n * (each + between) - between;
            List<int> left = on(KnobSide.Left), right = on(KnobSide.Right), top = on(KnobSide.Top), bottom = on(KnobSide.Bottom);
            double centerW = Math.Max(gridW, Math.Max(span(top.Count, sideWidth), span(bottom.Count, sideWidth)));
            // 위아래 노브: 넓으면 세 동작을 가로로, 좁으면 세로로 놓는다.
            Func<int, double> panelW = n => (centerW - (n - 1) * between) / Math.Max(n, 1);
            Func<int, double> bandH = n => n == 0 ? 0 : panelW(n) >= 150 ? 50 : minHeight;
            double topH = top.Count == 0 ? 0 : bandH(top.Count) + gap, bottomH = bottom.Count == 0 ? 0 : bandH(bottom.Count) + gap;
            double bodyH = Math.Max(topH + gridH + bottomH, Math.Max(span(left.Count, minHeight), span(right.Count, minHeight)));
            double leftW = left.Count == 0 ? 0 : sideWidth + gap, rightW = right.Count == 0 ? 0 : sideWidth + gap;
            Width = margin * 2 + leftW + centerW + rightW;
            Height = margin * 2 + bodyH;

            double x0 = margin + leftW, y0 = margin + (bodyH - topH - gridH - bottomH) / 2;
            double kx = x0 + (centerW - gridW) / 2, ky = y0 + topH;
            Keys = Enumerable.Range(0, g.KeyCount).Select(i => new Box(kx + i % g.Columns * pitchX, ky + i / g.Columns * pitchY, keyW, keyH)).ToArray();

            Panels = new Box[g.Knobs.Length];
            Action<List<int>, double> column = (list, x) =>
            {
                double h = (bodyH - (list.Count - 1) * between) / Math.Max(list.Count, 1);
                for (int n = 0; n < list.Count; n++) Panels[list[n]] = new Box(x, margin + n * (h + between), sideWidth, h);
            };
            Action<List<int>, double> band = (list, y) =>
            {
                double w = panelW(list.Count);
                for (int n = 0; n < list.Count; n++) Panels[list[n]] = new Box(x0 + n * (w + between), y, w, bandH(list.Count));
            };
            column(left, margin); column(right, x0 + centerW + gap);
            band(top, y0); band(bottom, ky + gridH + gap);

            Actions = Panels.Select(p => Enumerable.Range(0, 3).Select(i =>
            {
                var style = Style(p);
                if (style == PanelStyle.Dial)
                {
                    double upper = Math.Round(p.H * 0.62, MidpointRounding.AwayFromZero), half = (p.W - 6) / 2;
                    if (i == 1) return new Box(p.X + 2, p.Y + 2, p.W - 4, upper - 2);
                    return new Box(p.X + 2 + i / 2 * (half + 2), p.Y + upper, half, p.H - upper - 2);
                }
                if (style == PanelStyle.Columns) { double w = (p.W - 4) / 3; return new Box(p.X + 2 + i * w, p.Y, w, p.H); }
                double pitch = (p.H - 11.5) / 3;
                return new Box(p.X + 2, p.Y + 6 + i * pitch, p.W - 4, pitch - 0.5);
            }).ToArray()).ToArray();
        }
    }
}
