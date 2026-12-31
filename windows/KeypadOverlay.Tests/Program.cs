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
        foreach (var t in new Action[] { Table, Vectors, RoundTrip, OldSettings, BadSettings, Hidden, DeviceIds, Geometry, Examples })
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
        Check("default size", d.Width == 268 && d.Height == 104);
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
                    ok = ok && g.Actions.All(a => a.Length == 3 && a.All(b => b.H >= 15 && b.W >= 45));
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
}
