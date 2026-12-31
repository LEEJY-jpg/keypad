// 키 이름과 코드 표. 이름과 USB 코드는 shared/keycodes.json과 같아야 하며, 테스트가 이를 확인한다.
namespace Keypad.Core
{
    public sealed class KeyDef
    {
        public readonly string Name, Display, MacSymbol;
        public readonly byte Usb;
        public readonly int Scan; // 스캔 코드(세트 1). 0x100은 확장 키
        public KeyDef(string name, string display, string mac, byte usb, int scan) { Name = name; Display = display; MacSymbol = mac; Usb = usb; Scan = scan; }
    }

    public sealed class MediaDef
    {
        public readonly string Name, Display, Title, MacSymbol;
        public readonly byte Usb;
        public readonly int VirtualKey;
        public MediaDef(string name, string display, string title, string mac, byte usb, int vk) { Name = name; Display = display; Title = title; MacSymbol = mac; Usb = usb; VirtualKey = vk; }
    }

    public static class KeyTable
    {
        public static readonly KeyDef[] Keys =
        {
            new KeyDef("a", "A", "A", 0x04, 0x1E),
            new KeyDef("b", "B", "B", 0x05, 0x30),
            new KeyDef("c", "C", "C", 0x06, 0x2E),
            new KeyDef("d", "D", "D", 0x07, 0x20),
            new KeyDef("e", "E", "E", 0x08, 0x12),
            new KeyDef("f", "F", "F", 0x09, 0x21),
            new KeyDef("g", "G", "G", 0x0A, 0x22),
            new KeyDef("h", "H", "H", 0x0B, 0x23),
            new KeyDef("i", "I", "I", 0x0C, 0x17),
            new KeyDef("j", "J", "J", 0x0D, 0x24),
            new KeyDef("k", "K", "K", 0x0E, 0x25),
            new KeyDef("l", "L", "L", 0x0F, 0x26),
            new KeyDef("m", "M", "M", 0x10, 0x32),
            new KeyDef("n", "N", "N", 0x11, 0x31),
            new KeyDef("o", "O", "O", 0x12, 0x18),
            new KeyDef("p", "P", "P", 0x13, 0x19),
            new KeyDef("q", "Q", "Q", 0x14, 0x10),
            new KeyDef("r", "R", "R", 0x15, 0x13),
            new KeyDef("s", "S", "S", 0x16, 0x1F),
            new KeyDef("t", "T", "T", 0x17, 0x14),
            new KeyDef("u", "U", "U", 0x18, 0x16),
            new KeyDef("v", "V", "V", 0x19, 0x2F),
            new KeyDef("w", "W", "W", 0x1A, 0x11),
            new KeyDef("x", "X", "X", 0x1B, 0x2D),
            new KeyDef("y", "Y", "Y", 0x1C, 0x15),
            new KeyDef("z", "Z", "Z", 0x1D, 0x2C),
            new KeyDef("1", "1", "1", 0x1E, 0x02),
            new KeyDef("2", "2", "2", 0x1F, 0x03),
            new KeyDef("3", "3", "3", 0x20, 0x04),
            new KeyDef("4", "4", "4", 0x21, 0x05),
            new KeyDef("5", "5", "5", 0x22, 0x06),
            new KeyDef("6", "6", "6", 0x23, 0x07),
            new KeyDef("7", "7", "7", 0x24, 0x08),
            new KeyDef("8", "8", "8", 0x25, 0x09),
            new KeyDef("9", "9", "9", 0x26, 0x0A),
            new KeyDef("0", "0", "0", 0x27, 0x0B),
            new KeyDef("enter", "Enter", "↩", 0x28, 0x1C),
            new KeyDef("backspace", "Backspace", "⌫", 0x2A, 0x0E),
            new KeyDef("tab", "Tab", "⇥", 0x2B, 0x0F),
            new KeyDef("space", "Space", "Space", 0x2C, 0x39),
            new KeyDef("minus", "-", "-", 0x2D, 0x0C),
            new KeyDef("equal", "=", "=", 0x2E, 0x0D),
            new KeyDef("left_bracket", "[", "[", 0x2F, 0x1A),
            new KeyDef("right_bracket", "]", "]", 0x30, 0x1B),
            new KeyDef("backslash", "\\", "\\", 0x31, 0x2B),
            new KeyDef("semicolon", ";", ";", 0x33, 0x27),
            new KeyDef("quote", "'", "'", 0x34, 0x28),
            new KeyDef("backquote", "`", "`", 0x35, 0x29),
            new KeyDef("comma", ",", ",", 0x36, 0x33),
            new KeyDef("dot", ".", ".", 0x37, 0x34),
            new KeyDef("slash", "/", "/", 0x38, 0x35),
            new KeyDef("f1", "F1", "F1", 0x3A, 0x3B),
            new KeyDef("f2", "F2", "F2", 0x3B, 0x3C),
            new KeyDef("f3", "F3", "F3", 0x3C, 0x3D),
            new KeyDef("f4", "F4", "F4", 0x3D, 0x3E),
            new KeyDef("f5", "F5", "F5", 0x3E, 0x3F),
            new KeyDef("f6", "F6", "F6", 0x3F, 0x40),
            new KeyDef("f7", "F7", "F7", 0x40, 0x41),
            new KeyDef("f8", "F8", "F8", 0x41, 0x42),
            new KeyDef("f9", "F9", "F9", 0x42, 0x43),
            new KeyDef("f10", "F10", "F10", 0x43, 0x44),
            new KeyDef("f11", "F11", "F11", 0x44, 0x57),
            new KeyDef("f12", "F12", "F12", 0x45, 0x58),
            new KeyDef("home", "Home", "Home", 0x4A, 0x147),
            new KeyDef("page_up", "PgUp", "PgUp", 0x4B, 0x149),
            new KeyDef("delete", "Del", "⌦", 0x4C, 0x153),
            new KeyDef("end", "End", "End", 0x4D, 0x14F),
            new KeyDef("page_down", "PgDn", "PgDn", 0x4E, 0x151),
            new KeyDef("right", "→", "→", 0x4F, 0x14D),
            new KeyDef("left", "←", "←", 0x50, 0x14B),
            new KeyDef("down", "↓", "↓", 0x51, 0x150),
            new KeyDef("up", "↑", "↑", 0x52, 0x148),
            new KeyDef("num_divide", "Num /", "Num/", 0x54, 0x135),
            new KeyDef("num_multiply", "Num *", "Num*", 0x55, 0x37),
            new KeyDef("num_minus", "Num -", "Num-", 0x56, 0x4A),
            new KeyDef("num_plus", "Num +", "Num+", 0x57, 0x4E),
            new KeyDef("num_enter", "Num Enter", "Num↩", 0x58, 0x11C),
            new KeyDef("num_1", "Num 1", "Num1", 0x59, 0x4F),
            new KeyDef("num_2", "Num 2", "Num2", 0x5A, 0x50),
            new KeyDef("num_3", "Num 3", "Num3", 0x5B, 0x51),
            new KeyDef("num_4", "Num 4", "Num4", 0x5C, 0x4B),
            new KeyDef("num_5", "Num 5", "Num5", 0x5D, 0x4C),
            new KeyDef("num_6", "Num 6", "Num6", 0x5E, 0x4D),
            new KeyDef("num_7", "Num 7", "Num7", 0x5F, 0x47),
            new KeyDef("num_8", "Num 8", "Num8", 0x60, 0x48),
            new KeyDef("num_9", "Num 9", "Num9", 0x61, 0x49),
            new KeyDef("num_0", "Num 0", "Num0", 0x62, 0x52),
            new KeyDef("num_dot", "Num .", "Num.", 0x63, 0x53),
            new KeyDef("num_equal", "Num =", "Num=", 0x67, 0x59),
            new KeyDef("f13", "F13", "F13", 0x68, 0x64),
            new KeyDef("f14", "F14", "F14", 0x69, 0x65),
            new KeyDef("f15", "F15", "F15", 0x6A, 0x66),
            new KeyDef("f16", "F16", "F16", 0x6B, 0x67),
            new KeyDef("f17", "F17", "F17", 0x6C, 0x68),
            new KeyDef("f18", "F18", "F18", 0x6D, 0x69),
            new KeyDef("f19", "F19", "F19", 0x6E, 0x6A),
        };

        public static readonly MediaDef[] Media =
        {
            new MediaDef("volume_up", "볼륨+", "볼륨 올리기", "볼륨+", 0xE9, 0xAF),
            new MediaDef("volume_down", "볼륨-", "볼륨 내리기", "볼륨-", 0xEA, 0xAE),
            new MediaDef("mute", "음소거", "음소거", "음소거", 0xE2, 0xAD),
            new MediaDef("play_pause", "재생", "재생/정지", "재생", 0xCD, 0xB3),
            new MediaDef("next_track", "다음 곡", "다음 곡", "다음 곡", 0xB5, 0xB0),
            new MediaDef("previous_track", "이전 곡", "이전 곡", "이전 곡", 0xB6, 0xB1),
        };
    }
}
