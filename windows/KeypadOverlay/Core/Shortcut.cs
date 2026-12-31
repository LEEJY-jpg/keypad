using System.Collections.Generic;
using System.Linq;

namespace Keypad.Core
{
    // "ctrl+alt+s" 같은 공통 표기를 해석한다. 메모리와 파일 모두 이 표기를 쓰고 화면에서만 바꿔 보여 준다.
    public sealed class Shortcut
    {
        public sealed class Mod
        {
            public string Name, Display; public char Mac; public int Bit;
        }

        // 저장하고 보여 주는 순서
        public static readonly Mod[] Mods =
        {
            new Mod { Name = "ctrl", Display = "Ctrl", Mac = '⌃', Bit = 1 },
            new Mod { Name = "alt", Display = "Alt", Mac = '⌥', Bit = 4 },
            new Mod { Name = "shift", Display = "Shift", Mac = '⇧', Bit = 2 },
            new Mod { Name = "cmd", Display = "Win", Mac = '⌘', Bit = 8 },
        };

        public KeyDef Key { get; private set; }
        public MediaDef Media { get; private set; }
        public int ModBits { get; private set; }

        public static Shortcut Parse(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            var media = KeyTable.Media.FirstOrDefault(m => m.Name == s);
            if (media != null) return new Shortcut { Media = media };
            var parts = s.Split('+');
            var key = KeyTable.Keys.FirstOrDefault(k => k.Name == parts[parts.Length - 1]);
            if (key == null) return null;
            int bits = 0;
            foreach (var p in parts.Take(parts.Length - 1))
            {
                var m = Mods.FirstOrDefault(x => x.Name == p);
                if (m == null || (bits & m.Bit) != 0) return null;
                bits |= m.Bit;
            }
            return new Shortcut { Key = key, ModBits = bits };
        }

        // macOS 앱의 예전 설정에 있는 "⌃⌥S" 표시
        public static Shortcut ParseMac(string s)
        {
            s = (s ?? "").Replace(" ", "");
            var media = KeyTable.Media.FirstOrDefault(m => m.MacSymbol.Replace(" ", "") == s);
            if (media != null) return new Shortcut { Media = media };
            int bits = 0, i = 0;
            for (; i < s.Length; i++)
            {
                var m = Mods.FirstOrDefault(x => x.Mac == s[i]);
                if (m == null) break;
                bits |= m.Bit;
            }
            var key = KeyTable.Keys.FirstOrDefault(k => k.MacSymbol == s.Substring(i));
            return key == null ? null : new Shortcut { Key = key, ModBits = bits };
        }

        public static Shortcut Of(KeyDef key, int modBits) { return new Shortcut { Key = key, ModBits = modBits }; }

        public string Name
        {
            get { return Media != null ? Media.Name : string.Join("+", Mods.Where(m => (ModBits & m.Bit) != 0).Select(m => m.Name).Concat(new[] { Key.Name })); }
        }

        // 화면에 나눠 그릴 수 있게 보조키와 키를 따로 준다.
        public string ModText { get { return string.Join("+", Mods.Where(m => (ModBits & m.Bit) != 0).Select(m => m.Display)); } }
        public string KeyText { get { return Media != null ? Media.Display : Key.Display; } }

        // 모르는 글자는 그대로 보여 준다.
        public static string Show(string name)
        {
            var s = Parse(name);
            return s == null ? name ?? "" : s.ModText.Length == 0 ? s.KeyText : s.ModText + "+" + s.KeyText;
        }
    }

    // 키패드에 보낼 데이터를 만든다. 규칙은 docs/protocol.md 참고.
    public static class Packets
    {
        public const int Size = 64;

        // id: 키 1-12, 노브 13-21(노브마다 왼쪽, 누르기, 오른쪽). 보낼 수 없으면 null
        public static List<byte[]> Build(int id, string shortcut)
        {
            var s = Shortcut.Parse(shortcut);
            if (s == null || id < 1 || id > 21) return null;
            byte k = (byte)id;
            var list = new List<byte[]> { new byte[] { 0 }, new byte[] { 3, 0xFE, 1, 1, 1 } };
            if (s.Media != null) list.Add(new byte[] { 3, k, 0x12, s.Media.Usb, 0 });
            else
            {
                list.Add(new byte[] { 3, k, 0x11, 1, 0, 0, 0 });
                list.Add(new byte[] { 3, k, 0x11, 1, 1, (byte)s.ModBits, s.Key.Usb });
            }
            list.Add(new byte[] { 3, 0xAA, 0xAA });
            return list.Select(p => p.Concat(new byte[Size - p.Length]).ToArray()).ToList();
        }
    }
}
