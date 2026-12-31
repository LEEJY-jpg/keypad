using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using Keypad.Core;

// 추가 패키지 없이 실행하는 테스트. 실패가 있으면 1을 돌려준다.
static class Program
{
    static int failures;
    static string shared;

    static void Check(string name, bool ok) { if (!ok) { failures++; Console.WriteLine("FAIL " + name); } }
    static bool Throws(string json) { try { PadLayout.Parse(json); return false; } catch (FormatException) { return true; } }
    static Dictionary<string, object> Json(string f) { return (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(File.ReadAllText(Path.Combine(shared, f))); }
    static bool Same(PadLayout a, PadLayout b) { return a.Grid.Same(b.Grid) && a.Cells.SequenceEqual(b.Cells); }

    static int Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        for (var d = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory); d != null && shared == null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "shared", "test-vectors.json"))) shared = Path.Combine(d.FullName, "shared");
        foreach (var t in new Action[] { Table, Vectors, RoundTrip, Sequences, Shows, OldSettings, BadSettings, Hidden, DeviceIds, Geometry, Examples, IconList, IconSuggestion, KeyColors, UnsentKeys, Ports, Filling })
        {
            int before = failures;
            try { t(); } catch (Exception e) { failures++; Console.WriteLine(e); }
            Console.WriteLine((failures == before ? "ok   " : "FAIL ") + t.Method.Name);
        }
        Console.WriteLine(failures == 0 ? "PASS" : "FAILED: " + failures);
        return failures == 0 ? 0 : 1;
    }

    static void Table()
    {
        var j = Json("keycodes.json");
        Func<string, string> flat = k => string.Join(",", ((Dictionary<string, object>)j[k]).OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value));
        Check("keys", flat("keys") == string.Join(",", KeyTable.Keys.OrderBy(k => k.Name, StringComparer.Ordinal).Select(k => $"{k.Name}=0x{k.Usb:X2}")));
        Check("media", flat("media") == string.Join(",", KeyTable.Media.OrderBy(k => k.Name, StringComparer.Ordinal).Select(k => $"{k.Name}=0x{k.Usb:X2}")));
        Check("modifiers", flat("modifiers") == string.Join(",", Shortcut.Mods.OrderBy(m => m.Name, StringComparer.Ordinal).Select(m => m.Name + "=" + m.Bit)));
        Check("scan", KeyTable.Keys.Select(k => k.Scan).Distinct().Count() == KeyTable.Keys.Length);
    }

    static void Vectors()
    {
        var j = Json("test-vectors.json");
        int size = (int)j["packetSize"];
        var controls = Enumerable.Range(1, 12).Select(i => "key" + i).Concat(new[] { "knob", "knob2", "knob3" }.SelectMany(k => new[] { "left", "press", "right" }.Select(a => k + "_" + a))).ToList();
        var vectors = (object[])j["vectors"];
        Check("not empty", vectors.Length > 20);
        foreach (Dictionary<string, object> v in vectors)
        {
            var want = ((object[])v["packets"]).Cast<string>().Select(p => p.PadRight(size * 2, '0'));
            var got = Packets.Build(controls.IndexOf((string)v["control"]) + 1, (string)v["shortcut"]);
            Check($"{v["control"]} {v["shortcut"]}", got != null && got.Select(p => string.Concat(p.Select(b => b.ToString("x2")))).SequenceEqual(want));
        }
        foreach (string s in (object[])j["invalid"]) Check("invalid " + s, Shortcut.Parse(s) == null && Packets.Build(1, s) == null);
        Check("id range", Packets.Build(0, "a") == null && Packets.Build(22, "a") == null);
    }

    static void RoundTrip()
    {
        foreach (var k in KeyTable.Keys)
            for (int bits = 0; bits < 16; bits++)
            {
                var name = Shortcut.Of(k, bits).Name;
                var p = Shortcut.Parse(name);
                Check(name, p != null && p.Key == k && p.ModBits == bits);
                var mac = string.Concat(Shortcut.Mods.Where(m => (bits & m.Bit) != 0).Select(m => m.Mac)) + k.MacSymbol;
                Check("mac " + name, Shortcut.ParseMac(mac)?.Name == name);
            }
        foreach (var m in KeyTable.Media) Check(m.Name, Shortcut.Parse(m.Name)?.Name == m.Name && Shortcut.ParseMac(m.MacSymbol)?.Name == m.Name);
        Check("display", Shortcut.Show("ctrl+alt+s") == "Ctrl+Alt+S" && Shortcut.Show("cmd+slash") == "Win+/" && Shortcut.Show("메모") == "메모");
    }

    static void Shows()
    {
        var l = new PadLayout();
        l.Cells[0] = new Cell("ctrl+c", "복사", shows: false); l.Cells[1] = new Cell("ctrl+v", "붙여넣기", shows: true); l.Cells[2] = new Cell("ctrl+x", "오려두기");
        string s = l.ToJson();
        Check("written", s.Contains("\"showShortcut\": false") && s.Contains("\"showShortcut\": true") && s.Split(new[] { "showShortcut" }, StringSplitOptions.None).Length == 3);
        Check("read", Same(PadLayout.Parse(s), l) && !l.Cells[0].Equals(new Cell("ctrl+c", "복사")));
    }

    static void Sequences()
    {
        var shown = new Dictionary<string, string> { { "1 2 3 4 5", "12345" }, { "a", "A" }, { "f 1", "F 1" }, { "shift+a b", "Shift+A B" }, { "1 1", "11" } };
        foreach (var s in shown) Check(s.Key, Shortcut.Parse(s.Key)?.Name == s.Key && Shortcut.Show(s.Key) == s.Value);
        Check("strokes", Shortcut.Parse("1 2").Strokes.Length == 2 && Shortcut.Parse("1").Strokes.Length == 1 && Shortcut.Parse("ctrl+c").Strokes.Length == 0 && Shortcut.Parse("mute").Strokes.Length == 0);
        Check("empty", Shortcut.Join(new Shortcut[0]) == null);
        // 두 키를 이은 표시는 모두 다르다.
        var all = KeyTable.Keys.SelectMany(a => KeyTable.Keys.Select(b => Shortcut.Show(a.Name + " " + b.Name))).Concat(KeyTable.Keys.Select(k => k.Display)).ToList();
        Check("distinct", all.Distinct().Count() == all.Count);
        var l = new PadLayout(); int other; var f = new FillSession(l);
        Check("fill", f.Press("1 2 3 4 5", out other) == FillResult.Filled && f.Sent[1] == "1 2 3 4 5" && PadLayout.Parse(f.Layout.ToJson()).Cells[0].Equals(new Cell("1 2 3 4 5", "")));
    }

    static void OldSettings()
    {
        var a = PadLayout.Parse("{\"keys\":[[\"⌃⌥S\",\"동기화\"],[\"메모\"]],\"knob\":[\"확대\",\"원래대로\",\"축소\"]}");
        Check("grid", a.Grid.Same(new PadGrid()));
        Check("v1 keys", a.Cells[0].Equals(new Cell("ctrl+alt+s", "동기화")) && a.Cells[1].Equals(new Cell("메모", "")) && a.Cells[2].IsBlank);
        Check("v1 knob", a.Cells[12].Equals(new Cell("cmd+num_plus", "확대")) && a.Cells[14].Equals(new Cell("cmd+num_minus", "축소")));
        var b = PadLayout.Parse("{\"keys\":[],\"knob\":[[\"볼륨-\",\"내리기\"]]}");
        Check("v1 knob pair", b.Cells[12].Equals(new Cell("volume_down", "내리기")));
        var c = PadLayout.Parse("{\"version\":2,\"keys\":[{\"shortcut\":\"ctrl+alt+s\",\"label\":\"x\"}],\"knob\":[{\"shortcut\":\"mute\",\"label\":\"y\"}]}");
        Check("v2", c.Cells[0].Equals(new Cell("ctrl+alt+s", "x")) && c.Cells[12].Equals(new Cell("mute", "y")));
        Check("round trip", Same(PadLayout.Parse(a.ToJson()), a) && a.ToJson().Contains("\"version\": 3"));
        a.Cells[0] = new Cell("a", "따옴표\" 역슬래시\\ 줄\n바꿈");
        Check("escape", Same(PadLayout.Parse(a.ToJson()), a));
    }

    static void BadSettings()
    {
        foreach (var l in new[] { "{\"columns\":4,\"rows\":4,\"knobs\":[]}", "{\"columns\":0,\"rows\":2,\"knobs\":[]}", "{\"columns\":2,\"rows\":1,\"knobs\":[\"middle\"]}",
            "{\"columns\":2,\"rows\":1,\"knobs\":[\"left\",\"left\",\"left\",\"left\"]}", "{\"columns\":2,\"rows\":1,\"knobs\":[],\"keyIds\":[1,1]}",
            "{\"columns\":2,\"rows\":1,\"knobs\":[],\"keyIds\":[1]}", "{\"columns\":2,\"rows\":1,\"knobs\":[],\"keyIds\":[1,13]}", "{\"columns\":\"3\",\"rows\":1,\"knobs\":[]}" })
            Check(l, Throws("{\"version\":3,\"layout\":" + l + ",\"keys\":[],\"knobs\":[]}"));
        foreach (var s in new[] { "", "[]", "{", "{}", "{\"version\":4,\"keys\":[],\"knobs\":[]}" }) Check("bad " + s, Throws(s));
    }

    static void Hidden()
    {
        var l = new PadLayout { Grid = new PadGrid(4, 3, KnobSide.Left, KnobSide.Top) };
        l.Cells[11] = new Cell("ctrl+f", "찾기");
        l.Cells[PadLayout.KnobIndex(1, 2)] = new Cell("mute", "조용히");
        l.Grid = new PadGrid(1, 1);
        Check("visible", l.Visible.SequenceEqual(new[] { 0 }));
        Check("kept", Same(PadLayout.Parse(l.ToJson()), l));
        Check("empty", Same(PadLayout.Parse(new PadLayout { Grid = new PadGrid(1, 1) }.ToJson()), new PadLayout { Grid = new PadGrid(1, 1) }));
    }

    static void DeviceIds()
    {
        var l = new PadLayout { Grid = new PadGrid(2, 1, KnobSide.Left, KnobSide.Left, KnobSide.Left) { KeyIds = new[] { 2, 1 } } };
        Check("ids", l.Visible.Select(l.DeviceId).SequenceEqual(new[] { 2, 1 }.Concat(Enumerable.Range(13, 9))));
        Check("ids saved", PadLayout.Parse(l.ToJson()).Grid.Same(l.Grid));
    }

    // 가능한 모든 배열에서 칸이 창 안에 있고 서로 겹치지 않아야 한다.
    static void Geometry()
    {
        var d = new PadGeometry(new PadGrid());
        Check("default size", d.Width == 342 && d.Height == 137);
        Check("round knobs", new PadGeometry(new PadGrid(4, 3, KnobSide.Right, KnobSide.Right)).Panels.All(p => PadGeometry.Style(p) == PanelStyle.Dial)
            && new PadGeometry(new PadGrid(4, 3, KnobSide.Right, KnobSide.Right, KnobSide.Right)).Panels.All(p => PadGeometry.Style(p) == PanelStyle.Rows));
        var all = new List<KnobSide[]> { new KnobSide[0] };
        var last = all.ToList();
        for (int i = 0; i < PadGrid.MaxKnobs; i++)
        {
            last = last.SelectMany(s => Enum.GetValues(typeof(KnobSide)).Cast<KnobSide>().Select(k => s.Concat(new[] { k }).ToArray())).ToList();
            all.AddRange(last);
        }
        int n = 0;
        for (int c = 1; c <= PadGrid.MaxSide; c++) for (int r = 1; r <= PadGrid.MaxSide; r++)
            {
                if (c * r > PadGrid.MaxKeys) continue;
                foreach (var k in all)
                {
                    var g = new PadGeometry(new PadGrid(c, r, k));
                    var f = g.Keys.Concat(g.Panels).ToArray();
                    bool ok = f.Length == c * r + k.Length && f.All(b => b.X > 7.99 && b.Y > 7.99 && b.Right < g.Width - 7.99 && b.Bottom < g.Height - 7.99);
                    for (int i = 0; i < f.Length; i++) for (int j = i + 1; j < f.Length; j++)
                            if (Math.Min(f[i].Right, f[j].Right) - Math.Max(f[i].X, f[j].X) > 0.01 && Math.Min(f[i].Bottom, f[j].Bottom) - Math.Max(f[i].Y, f[j].Y) > 0.01) ok = false;
                    ok = ok && g.Actions.All(a => a.Length == 3 && a.All(b => b.H >= 15 && b.W >= 40));
                    Check($"{c}x{r} {string.Join(",", k)}", ok);
                    n++;
                }
            }
        Check("count", n > 1000);
    }

    static void Examples()
    {
        foreach (var p in new[] { Path.Combine(shared, "keys.example.json"), Path.Combine(shared, "..", "windows", "KeypadOverlay", "keys.default.json") })
        {
            var l = PadLayout.Parse(File.ReadAllText(p));
            Check(p, l.Visible.Count() == 9 && l.Visible.All(i => Packets.Build(l.DeviceId(i), l.Cells[i].Shortcut) != null));
        }
    }

    static void IconList()
    {
        var list = (object[])Json("icons.json")["icons"];
        Check("count", list.Length == IconTable.Icons.Length && IconTable.Icons.Select(d => d.Name).Distinct().Count() == list.Length);
        for (int i = 0; i < Math.Min(list.Length, IconTable.Icons.Length); i++)
        {
            var a = (Dictionary<string, object>)list[i]; var b = IconTable.Icons[i];
            Check("icon " + b.Name, (string)a["name"] == b.Name && (string)a["category"] == b.Category && (string)a["title"] == b.Title && ((object[])a["keywords"]).Cast<string>().SequenceEqual(b.Keywords));
            Check("first keyword " + b.Name, Name(new Cell("", b.Keywords[0])) == b.Name);
        }
    }

    static string Name(Cell c) { var p = Icons.Of(c); return p == null ? null : p.Def != null ? p.Def.Name : "글자 " + p.Text; }

    static void IconSuggestion()
    {
        var want = new Dictionary<string, string>
        {
            { "SVN 동기화", "sync" }, { "SVN 업뎃", "update" }, { "SVN 커밋", "commit" }, { "리소스 열기", "open" }, { "Git Pull", "pull" }, { "주석", "comment" },
            { "↺ 확대", "zoom_in" }, { "● 원래대로", "zoom_reset" }, { "실행 취소", "undo" }, { "볼륨 올리기", "volume_up" }, { "PULL", "pull" },
            { "shortcut", null }, { "회의록", "camera" }, { "메모", null }, { "", null },
        };
        foreach (var w in want) Check(w.Key, Name(new Cell("ctrl+a", w.Key)) == w.Value);
        Check("media", Name(new Cell("volume_down", "")) == "volume_down" && Name(new Cell("volume_down", "조용하게")) == "volume_down");
        Check("chosen", Name(new Cell("", "커밋", "save")) == "save" && Name(new Cell("", "커밋", "none")) == null && Name(new Cell("", "커밋", "모르는이름")) == "commit");
        const string family = "\U0001F468\u200D\U0001F469\u200D\U0001F467", korea = "\U0001F1F0\U0001F1F7", thumb = "\U0001F44D\U0001F3FD";
        Check("text", Name(new Cell("", "", "text:ABCD")) == "글자 ABC" && Name(new Cell("", "", "text:" + family)) == "글자 " + family);
        Check("letters", Icons.Length("") == 0 && Icons.Length("가A") == 2 && Icons.Length(family) == 1 && Icons.Length(korea) == 1 && Icons.Length(thumb) == 1);
        Check("clip", Icons.Clip(korea + family + thumb + "A") == korea + family + thumb);
        Check("search", Icons.Search("COPY").Select(d => d.Name).SequenceEqual(new[] { "copy" }));
    }

    static void KeyColors()
    {
        var l = new PadLayout(); var labels = new[] { "SVN 동기화", "SVN 업뎃", "svn 커밋", "리소스 열기", "Git Pull", "주석" };
        for (int i = 0; i < labels.Length; i++) l.Cells[i] = new Cell("", labels[i]);
        Func<string> colors = () => string.Join(",", CellColor.ForKeys(l).Select(c => c == null ? "-" : c.Name));
        Check("group", colors() == "teal,teal,teal,-,-,-");
        l.Cells[4] = new Cell("", labels[4], "text:G", "teal"); l.Cells[2] = new Cell("", labels[2], "", "none");
        Check("chosen", colors() == "purple,purple,-,-,teal,-");
        string json = l.ToJson();
        Check("saved", Same(PadLayout.Parse(json), l) && json.Split(new[] { "\"icon\"" }, StringSplitOptions.None).Length == 2);
    }

    static void UnsentKeys()
    {
        var l = PadLayout.Parse("{\"version\":2,\"keys\":[{\"shortcut\":\"ctrl+alt+s\",\"label\":\"가\"},{\"shortcut\":\"ctrl+c\",\"label\":\"나\"},{\"shortcut\":\"\",\"label\":\"빈칸\"},{\"shortcut\":\"메모\",\"label\":\"\"}],\"knob\":[{\"shortcut\":\"volume_up\",\"label\":\"\"}]}");
        int knob = PadLayout.KnobIndex(0, 0);
        var sent = l.AsSent;
        Check("as sent", sent.Count == 3 && sent[1] == "ctrl+alt+s" && sent[2] == "ctrl+c" && sent[13] == "volume_up");
        Check("none", l.Unsent(sent).Count == 0 && l.Unsent(new Dictionary<int, string>()).SequenceEqual(new[] { 0, 1, knob }));
        l.Cells[0] = new Cell(l.Cells[0].Shortcut, "이름만 바꿈"); Check("label only", l.Unsent(sent).Count == 0);
        l.Swap(0, 1); Check("swap", l.Unsent(sent).SequenceEqual(new[] { 0, 1 }) && l.Cells[1].Label == "이름만 바꿈");
        l.Swap(0, knob); Check("swap knob", l.Unsent(sent).SequenceEqual(new[] { 0, 1, knob }));
        l.Cells[0] = new Cell("", ""); Check("blank", l.Unsent(sent).SequenceEqual(new[] { 1, knob }));
    }

    // 여러 키패드 중 어디에 저장할지. 확실하지 않으면 null이어야 한다.
    static void Ports()
    {
        string[] none = { }, a = { "A" }, b = { "B" }, both = { "A", "B" };
        var one = new List<PadInfo> { new PadInfo() };
        Check("only one", PadInfo.KnownPort(one, 0, a) == "A" && PadInfo.KnownPort(one, 0, both) == null && PadInfo.KnownPort(one, 0, none) == null);
        PadInfo.Assign(one, 0, "B");
        Check("assigned", PadInfo.KnownPort(one, 0, both) == "B" && PadInfo.KnownPort(one, 0, a) == null);
        var two = new List<PadInfo> { new PadInfo { Name = "키패드 1", Port = "A" }, new PadInfo { File = "keys-2.json" } };
        Check("unknown", PadInfo.KnownPort(two, 1, b) == null);
        PadInfo.Assign(two, 1, "A");
        Check("moved", two[0].Port == null && two[1].Port == "A" && PadInfo.FreeName(two) == "키패드 2");

        two[0].X = -12.5; two[0].Y = 7; two[0].Asked = true; two[1].Cap = "white"; two[1].Sent = new Dictionary<int, string> { { 13, "mute" } };
        var r = PadInfo.ParseList(PadInfo.ToJson(two));
        Check("saved", r.Count == 2 && r[0].File == "keys.json" && r[0].Name == "키패드 1" && r[0].Port == null && r[0].X == -12.5 && r[0].Y == 7 && r[0].Asked && r[0].Sent == null
            && r[1].File == "keys-2.json" && r[1].Port == "A" && r[1].X == null && !r[1].Asked && r[1].Sent.Count == 1 && r[1].Sent[13] == "mute" && r[0].Cap == null && r[1].Cap == "white");
        Check("old list", PadInfo.ParseList("[{\"file\":\"keys.json\"}]").Single().Cap == null);
        Check("broken", PadInfo.ParseList("{").Count == 0 && PadInfo.ParseList("").Count == 0 && PadInfo.ParseList("[{}]").Count == 0);
    }

    static void Filling()
    {
        var l = new PadLayout(); int other;
        l.Cells[0] = new Cell("ctrl+c", "내 복사", "save", "teal"); l.Cells[3] = new Cell("ctrl+v", "옮긴 것");
        var f = new FillSession(l);
        Check("start", f.Current == 0 && f.Order.Length == 9 && f.Skipped == 9);
        Check("first", f.Press("ctrl+c", out other) == FillResult.Filled && f.Current == 1 && f.Layout.Cells[0].Equals(l.Cells[0]));
        Check("same", f.Press("ctrl+c", out other) == FillResult.Same && other == 0 && f.Current == 1);
        Check("unknown", f.Press(null, out other) == FillResult.Unknown && f.Press("메모", out other) == FillResult.Unknown && f.Current == 1);
        f.Press("ctrl+v", out other); f.Press("ctrl+s", out other);
        Check("labels", f.Layout.Cells[1].Label == "옮긴 것" && f.Layout.Cells[2].Label == "저장");
        f.Back(); Check("back", f.Current == 2); f.Skip(); Check("skip clears", !f.Got.ContainsKey(2) && f.Current == 3);
        f.Go(PadLayout.KnobIndex(0, 2)); f.Press("mute", out other);
        Check("end", f.Current == -1 && f.Skipped == 6 && f.Sent.Count == 3 && f.Sent[15] == "mute" && f.Press("ctrl+a", out other) == FillResult.Unknown);
        foreach (var c in FillSession.CommonLabels) Check("common " + c.Key, Shortcut.Parse(c.Key)?.Name == c.Key);
    }
}
