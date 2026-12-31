using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using Keypad.Core;

namespace Keypad.App
{
    struct KeyPress
    {
        public string Name;   // "ctrl+alt+s", 모르는 키면 null
        public int VirtualKey, Mods;
        public bool IsRepeat, IsMedia;
    }

    // 편집하는 동안 이 앱이 맨 앞에 있을 때만 단축키를 가로챈다. Win 키 조합까지 읽으려면 키보드 훅이 필요하다.
    // 편집 모드나 편집창이 닫히면 훅도 없앤다. 누른 키는 저장하거나 내보내지 않는다.
    static class Keys
    {
        public static Func<bool> Capturing = () => false;       // 지금 단축키를 받는 중인지
        public static Func<KeyPress, bool> Pressed = _ => false; // true면 다른 곳에 전달하지 않음
        public static bool AssumeForeground;                     // 자체 시험용

        static readonly HookProc proc = OnHook; // GC로 사라지지 않게 잡아 둔다.
        static readonly HashSet<int> swallowed = new HashSet<int>();
        static IntPtr hook;
        static int users, mods;

        public static void Start()
        {
            if (users++ > 0) return;
            swallowed.Clear(); mods = 0;
            foreach (var vk in new[] { 0x11, 0x10, 0x12, 0x5B, 0x5C }) if (GetAsyncKeyState(vk) < 0) mods |= ModBit(vk);
            hook = SetWindowsHookEx(13 /* WH_KEYBOARD_LL */, proc, GetModuleHandle(null), 0);
            if (hook == IntPtr.Zero) { var e = new Win32Exception(); users--; throw e; }
        }

        public static void Stop()
        {
            if (users == 0 || --users > 0) return;
            UnhookWindowsHookEx(hook); hook = IntPtr.Zero;
        }

        static IntPtr OnHook(int code, IntPtr msg, IntPtr data)
        {
            if (code == 0)
            {
                var k = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(data, typeof(KBDLLHOOKSTRUCT));
                int m = msg.ToInt32();
                if (Process((int)k.vkCode, (int)k.scanCode | ((k.flags & 1) != 0 ? 0x100 : 0), m == 0x100 || m == 0x104)) return new IntPtr(1);
            }
            return CallNextHookEx(IntPtr.Zero, code, msg, data);
        }

        static int ModBit(int vk)
        {
            switch (vk)
            {
                case 0x11: case 0xA2: case 0xA3: return 1;
                case 0x10: case 0xA0: case 0xA1: return 2;
                case 0x12: case 0xA4: case 0xA5: return 4;
                case 0x5B: case 0x5C: return 8;
                default: return 0;
            }
        }

        // 눌림을 막은 키만 뗌도 막는다. 그래야 다른 프로그램에서 키가 눌린 채로 남지 않는다.
        public static bool Process(int vk, int scan, bool down)
        {
            int bit = ModBit(vk);
            if (!down)
            {
                mods &= ~bit;
                return swallowed.Remove(vk);
            }
            mods |= bit;
            bool repeat = swallowed.Contains(vk);
            if (!repeat && !(InForeground() && Capturing())) return false;
            if (bit != 0) { swallowed.Add(vk); return true; }

            var media = KeyTable.Media.FirstOrDefault(x => x.VirtualKey == vk);
            var key = media == null ? KeyTable.Keys.FirstOrDefault(x => x.Scan == scan) : null;
            bool take = Pressed(new KeyPress
            {
                Name = media != null ? media.Name : key != null ? Shortcut.Of(key, mods).Name : null,
                VirtualKey = vk, Mods = mods, IsRepeat = repeat, IsMedia = media != null,
            });
            if (take || repeat) { swallowed.Add(vk); return true; }
            return false;
        }

        static bool InForeground()
        {
            if (AssumeForeground) return true;
            uint pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid);
            return pid == (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        }

        delegate IntPtr HookProc(int code, IntPtr msg, IntPtr data);
        [StructLayout(LayoutKind.Sequential)] struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public UIntPtr extra; }
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr msg, IntPtr data);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w, out uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    }
}
