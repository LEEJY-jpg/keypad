using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Keypad.Core
{
    // 칸에 보여 줄 아이콘. 그림과 글자 중 하나만 있다.
    public sealed class IconPick
    {
        public readonly IconDef Def;
        public readonly string Text;
        public IconPick(IconDef def) { Def = def; }
        public IconPick(string text) { Text = text; }
    }

    // macOS 앱의 Look.swift와 같은 규칙이다.
    public static class Icons
    {
        public const int MaxText = 3;

        // 없으면 null
        public static IconPick Of(Cell c)
        {
            if (c.Icon == "none") return null;
            if (c.Icon.StartsWith("text:", StringComparison.Ordinal)) return new IconPick(Clip(c.Icon.Substring(5)));
            // 고르지 않았거나, 새 버전에서 저장한 모르는 이름이면 자동으로 고른다.
            var d = IconTable.Icons.FirstOrDefault(x => x.Name == c.Icon) ?? Suggest(c).FirstOrDefault();
            return d == null ? null : new IconPick(d);
        }

        // 눈에 보이는 글자 단위로 나눈다. .NET Framework는 이어 붙인 이모지(가족, 피부색, 국기)를 여러 글자로 세므로 직접 잇는다.
        static List<string> Letters(string s)
        {
            var list = new List<string>();
            Func<string, int> code = t => char.IsSurrogatePair(t, 0) ? char.ConvertToUtf32(t, 0) : t[0];
            Func<int, bool> flag = c => c >= 0x1F1E6 && c <= 0x1F1FF;
            var e = StringInfo.GetTextElementEnumerator(s);
            while (e.MoveNext())
            {
                string t = e.GetTextElement(), last = list.LastOrDefault();
                int c = t.Length > 1 ? code(t) : t[0];
                bool join = last != null && (c == 0x200D || last[last.Length - 1] == 0x200D || (c >= 0x1F3FB && c <= 0x1F3FF)
                    || (flag(c) && last.Length == 2 && flag(code(last))));
                if (join) list[list.Count - 1] = last + t; else list.Add(t);
            }
            return list;
        }
        public static int Length(string s) { return Letters(s).Count; }
        public static string Clip(string s) { return string.Concat(Letters(s).Take(MaxText)); }

        // 설명에 든 단어로 고른다. 긴 단어, 앞에 나온 단어가 먼저다. 설명에 없으면 미디어 키 이름으로 고른다.
        public static List<IconDef> Suggest(Cell c)
        {
            var found = Match(c.Label);
            if (found.Count > 0) return found;
            var m = KeyTable.Media.FirstOrDefault(x => x.Name == c.Shortcut);
            return m == null ? found : Match(m.Title);
        }

        static List<IconDef> Match(string label)
        {
            string text = label.ToLowerInvariant();
            return IconTable.Icons
                .Select(d => new { Def = d, Best = d.Keywords.Select(k => new { k.Length, At = Find(k, text) }).Where(h => h.At >= 0).OrderByDescending(h => h.Length).ThenBy(h => h.At).FirstOrDefault() })
                .Where(x => x.Best != null).OrderByDescending(x => x.Best.Length).ThenBy(x => x.Best.At).Select(x => x.Def).ToList();
        }

        // 영어는 단어 단위로만 찾는다. "shortcut"에서 "cut"을 찾지 않게 하기 위해서다.
        static int Find(string k, string text)
        {
            bool ascii = k.All(c => c < 128);
            Func<int, bool> letter = i => i >= 0 && i < text.Length && text[i] >= 'a' && text[i] <= 'z';
            for (int at = text.IndexOf(k, StringComparison.Ordinal); at >= 0; at = text.IndexOf(k, at + 1, StringComparison.Ordinal))
                if (!ascii || (!letter(at - 1) && !letter(at + k.Length))) return at;
            return -1;
        }

        // 이름, 제목, 단어에 검색어가 든 것
        public static List<IconDef> Search(string q)
        {
            string t = q.Trim().ToLowerInvariant();
            return IconTable.Icons.Where(d => d.Title.Contains(t) || d.Name.Contains(t) || d.Keywords.Any(k => k.Contains(t))).ToList();
        }
    }

    public sealed class CellColor
    {
        public readonly string Name, Title;
        public readonly int Rgb;
        CellColor(string name, string title, int rgb) { Name = name; Title = title; Rgb = rgb; }

        public static readonly CellColor[] All =
        {
            new CellColor("teal", "청록", 0x0B5F4E), new CellColor("purple", "보라", 0x4A3FA6), new CellColor("orange", "주황", 0x8A3A17),
            new CellColor("blue", "파랑", 0x15508A), new CellColor("pink", "분홍", 0x8B2E52), new CellColor("green", "초록", 0x35600F),
        };

        // 키마다 보여 줄 색. 없으면 null. 고르지 않았으면 같은 단어로 시작하는 키("SVN 커밋", "SVN 동기화")끼리 같은 색을 준다.
        public static CellColor[] ForKeys(PadLayout l)
        {
            var shown = l.Cells.Take(l.Grid.KeyCount).ToArray();
            var group = shown.Select(c =>
            {
                var w = c.Label.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                return c.Color.Length == 0 && w.Length > 1 ? w[0].ToLowerInvariant() : null;
            }).ToArray();
            var free = new Queue<CellColor>(All.Where(c => shown.All(s => s.Color != c.Name)));
            var given = new Dictionary<string, CellColor>();
            foreach (var g in group)
                if (g != null && !given.ContainsKey(g) && group.Count(x => x == g) > 1 && free.Count > 0) given[g] = free.Dequeue();
            return shown.Select((c, i) =>
            {
                CellColor auto = null;
                if (group[i] != null) given.TryGetValue(group[i], out auto);
                return All.FirstOrDefault(x => x.Name == c.Color) ?? auto;
            }).ToArray();
        }
    }
}
