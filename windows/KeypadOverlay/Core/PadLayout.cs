using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace Keypad.Core
{
    public struct Cell
    {
        public readonly string Shortcut, Label; // Shortcut은 "ctrl+alt+s" 같은 공통 표기
        public readonly string Icon;  // 비어 있으면 자동, "none"이면 없음, "text:PR"이면 글자, 나머지는 IconTable의 이름
        public readonly string Color; // 비어 있으면 자동, "none"이면 없음, 나머지는 CellColor의 이름
        public readonly bool? Shows; // 이 키에 단축키를 적을지. null이면 설정을 따름
        public Cell(string shortcut, string label, string icon = "", string color = "", bool? shows = null) { Shows = shows; Shortcut = shortcut ?? ""; Label = label ?? ""; Icon = icon ?? ""; Color = color ?? ""; }
        public bool IsBlank { get { return Shortcut.Length + Label.Length + Icon.Length + Color.Length == 0 && Shows == null; } }
    }

    // 배열을 줄여도 숨은 칸의 내용은 남겨 둔다. 파일 형식은 docs/settings.md 참고.
    public sealed class PadLayout
    {
        public const int Count = PadGrid.MaxKeys + PadGrid.MaxKnobs * 3;
        public PadGrid Grid = new PadGrid();
        // 0-11은 키, 12부터는 노브 순서대로 왼쪽 돌리기, 누르기, 오른쪽 돌리기
        public readonly Cell[] Cells = Enumerable.Repeat(new Cell("", ""), Count).ToArray();

        public static int KnobIndex(int knob, int action) { return PadGrid.MaxKeys + knob * 3 + action; }

        public IEnumerable<int> Visible
        {
            get { return Enumerable.Range(0, Grid.KeyCount).Concat(Enumerable.Range(PadGrid.MaxKeys, Grid.Knobs.Length * 3)); }
        }

        // 키패드에 보낼 번호: 키 1-12, 노브 13-21
        public int DeviceId(int i)
        {
            return i < PadGrid.MaxKeys && Grid.KeyIds != null && i < Grid.KeyIds.Length ? Grid.KeyIds[i] : i + 1;
        }

        // 해석할 수 있는 단축키면 공통 표기, 아니면 null
        public string Neutral(int i) { var s = Shortcut.Parse(Cells[i].Shortcut); return s == null ? null : s.Name; }

        // 지금 표시가 키패드와 같다고 볼 때의 기록
        public Dictionary<int, string> AsSent { get { return Visible.Where(i => Neutral(i) != null).ToDictionary(i => DeviceId(i), i => Neutral(i)); } }

        // 키패드에 저장할 수 있는데 아직 저장하지 않은 칸
        public List<int> Unsent(Dictionary<int, string> sent)
        {
            return Visible.Where(i => { string now = Neutral(i), was; return now != null && !(sent.TryGetValue(DeviceId(i), out was) && was == now); }).ToList();
        }

        public void Swap(int a, int b) { var c = Cells[a]; Cells[a] = Cells[b]; Cells[b] = c; }

        public bool IsBlank { get { return Visible.All(i => Cells[i].Shortcut.Length == 0 && Cells[i].Label.Length == 0); } }

        public string Place(int i)
        {
            if (i < PadGrid.MaxKeys)
            {
                int r = i / Grid.Columns, c = i % Grid.Columns;
                if (Grid.Columns == 3 && Grid.Rows == 2) return new[] { "윗줄", "아랫줄" }[r] + " " + new[] { "왼쪽", "가운데", "오른쪽" }[c] + " 키";
                return $"{r + 1}행 {c + 1}열 키";
            }
            int k = i - PadGrid.MaxKeys;
            return (Grid.Knobs.Length > 1 ? $"노브 {k / 3 + 1} " : "노브 ") + new[] { "왼쪽으로 돌리기", "누르기", "오른쪽으로 돌리기" }[k % 3];
        }

        public PadLayout Clone()
        {
            var l = new PadLayout { Grid = Grid };
            Array.Copy(Cells, l.Cells, Count);
            return l;
        }

        // ---- 읽기. 형식이 잘못되면 FormatException
        public static PadLayout Parse(string json)
        {
            try { return Read(new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>); }
            catch (FormatException) { throw; }
            catch (Exception e) { throw new FormatException("설정 파일 형식이 잘못됐습니다: " + e.Message, e); }
        }

        static PadLayout Read(Dictionary<string, object> o)
        {
            if (o == null) throw new FormatException("설정 파일이 비어 있습니다.");
            int version = o.ContainsKey("version") ? (int)o["version"] : 1;
            var l = new PadLayout();
            Func<Dictionary<string, object>, string, string> text = (d, k) => { object v; return d.TryGetValue(k, out v) ? (string)v : ""; };
            Func<Dictionary<string, object>, string, bool?> flag = (d, k) => { object v; return d.TryGetValue(k, out v) && v != null ? (bool?)(bool)v : null; };
            Func<object, Cell> entry = v => { var d = (Dictionary<string, object>)v; return new Cell((string)d["shortcut"], (string)d["label"], text(d, "icon"), text(d, "color"), flag(d, "showShortcut")); };
            Action<int, int, IEnumerable<Cell>> put = (at, max, cells) => { foreach (var c in cells.Take(max)) l.Cells[at++] = c; };
            if (version == 3)
            {
                var g = (Dictionary<string, object>)o["layout"];
                l.Grid = new PadGrid((int)g["columns"], (int)g["rows"], ((object[])g["knobs"]).Select(Side).ToArray());
                object ids;
                if (g.TryGetValue("keyIds", out ids) && ids != null) l.Grid.KeyIds = ((object[])ids).Select(x => (int)x).ToArray();
                if (l.Grid.Problem != null) throw new FormatException(l.Grid.Problem);
                put(0, PadGrid.MaxKeys, ((object[])o["keys"]).Select(entry));
                int n = 0;
                foreach (object[] k in ((object[])o["knobs"]).Take(PadGrid.MaxKnobs)) put(KnobIndex(n++, 0), 3, k.Select(entry));
            }
            else if (version == 2)
            {
                put(0, PadGrid.MaxKeys, ((object[])o["keys"]).Select(entry));
                put(KnobIndex(0, 0), 3, ((object[])o["knob"]).Select(entry));
            }
            else if (version == 1) // macOS 앱의 예전 형식: ["⌃⌥S", "설명"], 노브는 설명만 있을 수 있음
            {
                Func<object, Cell> pair = v =>
                {
                    var a = (object[])v;
                    string s = a.Length > 0 ? (string)a[0] : "";
                    var p = Shortcut.ParseMac(s);
                    return new Cell(p != null ? p.Name : s, a.Length > 1 ? (string)a[1] : "");
                };
                var zoom = new[] { "cmd+num_plus", "cmd+num_0", "cmd+num_minus" };
                put(0, PadGrid.MaxKeys, ((object[])o["keys"]).Select(pair));
                put(KnobIndex(0, 0), 3, ((object[])o["knob"]).Take(3).Select((v, i) => v is string ? new Cell(zoom[i], (string)v) : pair(v)));
            }
            else throw new FormatException("지원하지 않는 설정 버전: " + version);
            return l;
        }

        static KnobSide Side(object v)
        {
            switch (v as string)
            {
                case "left": return KnobSide.Left;
                case "right": return KnobSide.Right;
                case "top": return KnobSide.Top;
                case "bottom": return KnobSide.Bottom;
                default: throw new FormatException("노브 위치를 알 수 없습니다: " + v);
            }
        }

        // ---- 쓰기
        public string ToJson()
        {
            Func<Cell, string> entry = c => "{ \"shortcut\": " + Quote(c.Shortcut) + ", \"label\": " + Quote(c.Label)
                + (c.Icon.Length > 0 ? ", \"icon\": " + Quote(c.Icon) : "") + (c.Color.Length > 0 ? ", \"color\": " + Quote(c.Color) : "")
                + (c.Shows == null ? "" : ", \"showShortcut\": " + (c.Shows.Value ? "true" : "false")) + " }";
            // 보이는 칸은 모두, 숨은 칸은 내용이 있는 곳까지 저장
            int keys = Grid.KeyCount, knobs = Grid.Knobs.Length;
            for (int i = 0; i < Count; i++)
            {
                if (Cells[i].IsBlank) continue;
                if (i < PadGrid.MaxKeys) keys = Math.Max(keys, i + 1); else knobs = Math.Max(knobs, (i - PadGrid.MaxKeys) / 3 + 1);
            }
            var b = new StringBuilder("{\n  \"version\": 3,\n  \"layout\": {\n");
            b.Append($"    \"columns\": {Grid.Columns},\n    \"rows\": {Grid.Rows},\n    \"knobs\": [");
            b.Append(string.Join(", ", Grid.Knobs.Select(k => Quote(k.ToString().ToLowerInvariant())))).Append("]");
            if (Grid.KeyIds != null) b.Append(",\n    \"keyIds\": [" + string.Join(", ", Grid.KeyIds) + "]");
            b.Append("\n  },\n  \"keys\": [\n    ").Append(string.Join(",\n    ", Cells.Take(keys).Select(entry))).Append("\n  ],\n  \"knobs\": [");
            b.Append(string.Join(",", Enumerable.Range(0, knobs).Select(n => "\n    [\n      " + string.Join(",\n      ", Cells.Skip(KnobIndex(n, 0)).Take(3).Select(entry)) + "\n    ]")));
            return b.Append(knobs > 0 ? "\n  ]\n}\n" : "]\n}\n").ToString();
        }

        static string Quote(string s)
        {
            var b = new StringBuilder("\"");
            foreach (char c in s ?? "")
            {
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c < ' ') b.Append("\\u" + ((int)c).ToString("x4"));
                else b.Append(c);
            }
            return b.Append('"').ToString();
        }
    }
}
