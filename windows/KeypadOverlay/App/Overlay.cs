using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Keypad.Core;
using Microsoft.Win32;

namespace Keypad.App
{
    // 배열을 보여 주는 창
    sealed class Overlay : Window
    {
        // Windows의 확대/축소는 Ctrl 조합이다. macOS 앱은 ⌘을 쓴다.
        public static readonly Cell[] ZoomKnob = { new Cell("ctrl+num_plus", "↺ 확대"), new Cell("ctrl+num_0", "● 원래대로"), new Cell("ctrl+num_minus", "↻ 축소") };
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "KeypadOverlay";

        public readonly PadView View = new PadView();
        public readonly Prefs Prefs;
        readonly string config;
        bool valid;
        string quietName; DateTime quietUntil;

        public Overlay(string configPath, Prefs prefs)
        {
            config = configPath; Prefs = prefs;
            Title = "Keypad Overlay"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false; ShowActivated = false; Content = View; Opacity = prefs.Opacity / 100.0; UseLayoutRounding = true;
            Load();
            Size s = Wanted;
            Width = s.Width; Height = s.Height;
            var a = SystemParameters.WorkArea;
            Left = a.Right - Width - 20; Top = a.Bottom - Height - 20;
            var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            if (prefs.X.HasValue && prefs.Y.HasValue && screen.Contains(new Point(prefs.X.Value + Width / 2, prefs.Y.Value + Height / 2))) { Left = prefs.X.Value; Top = prefs.Y.Value; }
            SourceInitialized += (o, e) =>
            {
                var h = new WindowInteropHelper(this).Handle;
                SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x80); // WS_EX_TOOLWINDOW: Alt+Tab에 나오지 않게
                HwndSource.FromHwnd(h).AddHook(OnMessage);
                ApplyMode();
            };
            Keys.Capturing = Capturing;
            Keys.Pressed = OnKey;
        }

        Size Wanted { get { return new Size(View.Geo.Width * Prefs.Scale / 100.0, View.Geo.Height * Prefs.Scale / 100.0); } }

        // ---- 설정
        public void Load()
        {
            try { View.Pad = PadLayout.Parse(File.ReadAllText(config)); valid = true; }
            catch (Exception e) when (e is FormatException || e is IOException || e is UnauthorizedAccessException)
            {
                valid = false;
                var l = new PadLayout(); l.Cells[0] = new Cell("오류", "keys.json"); l.Cells[PadLayout.KnobIndex(0, 1)] = new Cell("", "형식 확인");
                View.Pad = l;
            }
        }

        void Save() { Files.Write(config, View.Pad.ToJson()); }

        // 배열이나 크기에 맞춰 창 크기를 바꾼다. 오른쪽 아래를 기준으로 하고 화면 밖으로 나가지 않게 한다.
        public void Fit()
        {
            Size s = Wanted;
            if (Math.Abs(Width - s.Width) < 0.5 && Math.Abs(Height - s.Height) < 0.5) return;
            double x = Left + Width - s.Width, y = Top + Height - s.Height;
            Rect v = MonitorArea();
            Width = s.Width; Height = s.Height;
            Left = Math.Max(v.Left, Math.Min(x, v.Right - s.Width)); Top = Math.Max(v.Top, Math.Min(y, v.Bottom - s.Height));
            Prefs.X = Left; Prefs.Y = Top; Prefs.Save();
        }

        // 이 창이 있는 모니터의 작업 영역
        Rect MonitorArea()
        {
            var source = PresentationSource.FromVisual(this) as HwndSource;
            var info = new MONITORINFO { size = 40 };
            if (source == null || !GetMonitorInfo(MonitorFromWindow(source.Handle, 2), ref info)) return SystemParameters.WorkArea;
            var m = source.CompositionTarget.TransformFromDevice;
            return new Rect(m.Transform(new Point(info.l2, info.t2)), m.Transform(new Point(info.r2, info.b2)));
        }

        // ---- 창 위치: 2 항상 위, 1 일반, 0 맨 아래
        void ApplyMode() { Dialog.TopMost = Topmost = Prefs.Mode == 2; if (Prefs.Mode == 0) SendToBottom(); }
        void SendToBottom() { SetWindowPos(new WindowInteropHelper(this).Handle, new IntPtr(1), 0, 0, 0, 0, 0x13); }

        IntPtr OnMessage(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == 0x46 /* WM_WINDOWPOSCHANGING */ && Prefs.Mode == 0 && !View.Editing)
            {
                var p = (WINDOWPOS)Marshal.PtrToStructure(l, typeof(WINDOWPOS));
                if ((p.flags & 4) == 0) { p.after = new IntPtr(1); Marshal.StructureToPtr(p, l, false); }
            }
            return IntPtr.Zero;
        }

        // ---- 마우스
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            if (View.Editing) { int i = View.IndexAt(e.GetPosition(View)); if (i >= 0) Later(() => Prompt(i)); return; }
            DragMove();
            Prefs.X = Left; Prefs.Y = Top; Prefs.Save();
        }

        protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) { var m = BuildMenu(); m.PlacementTarget = this; m.IsOpen = true; }

        public ContextMenu BuildMenu()
        {
            var m = new ContextMenu();
            Action<string, bool, Action> add = (t, on, act) => { var i = new MenuItem { Header = t, IsChecked = on }; i.Click += (s, e) => act(); m.Items.Add(i); };
            Action line = () => m.Items.Add(new Separator());
            foreach (var p in new[] { new { T = "작게", V = 80 }, new { T = "보통", V = 100 }, new { T = "크게", V = 140 } }) add(p.T, Prefs.Scale == p.V, () => { Prefs.Scale = p.V; Prefs.Save(); Fit(); });
            line();
            foreach (var v in new[] { 100, 80, 60 }) add($"불투명도 {v}%", Prefs.Opacity == v, () => { Prefs.Opacity = v; Prefs.Save(); Opacity = v / 100.0; });
            line();
            foreach (var p in new[] { new { T = "항상 위", V = 2 }, new { T = "일반 창처럼 (가려짐)", V = 1 }, new { T = "바탕화면에 붙이기 (맨 아래)", V = 0 } }) add(p.T, Prefs.Mode == p.V, () => { Prefs.Mode = p.V; Prefs.Save(); ApplyMode(); });
            line();
            add("편집 모드", View.Editing, () => SetEditing(!View.Editing));
            add("키패드 배열…", false, EditLayout);
            int n = View.Pad.Grid.Knobs.Length;
            for (int k = 0; k < n; k++) { int knob = k; add(n == 1 ? "노브를 확대/축소로 되돌리기…" : $"노브 {k + 1}을 확대/축소로 되돌리기…", false, () => RestoreKnob(knob)); }
            add("파일로 편집", false, () => Process.Start("notepad.exe", "\"" + config + "\""));
            add("다시 불러오기", false, () => { Load(); Fit(); });
            line();
            add("로그인할 때 자동 실행", AutoStart, () => AutoStart = !AutoStart);
            add("키패드 연결 진단…", false, Diagnose);
            line();
            add("종료", false, Close);
            return m;
        }

        static bool AutoStart
        {
            get { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue(RunName) as string == ExePath; }
            set
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                    if (value) k.SetValue(RunName, ExePath); else k.DeleteValue(RunName, false);
            }
        }
        static string ExePath { get { return "\"" + typeof(Overlay).Assembly.Location + "\""; } }

        void Diagnose()
        {
            if (Dialog.Current != null) return;
            string text = KeypadHid.Diagnose();
            var d = new Dialog("키패드 연결 진단", text + "\n키패드에는 아무것도 쓰지 않았습니다.");
            d.AddButton("복사"); d.AddButton("닫기", true, true);
            if (d.Run() == "복사") try { Clipboard.SetText(text); } catch (COMException) { System.Media.SystemSounds.Beep.Play(); }
        }

        // ---- 편집
        void Later(Action a) { Dispatcher.BeginInvoke(a); }

        public void SetEditing(bool on)
        {
            if (on == View.Editing) return;
            if (on)
            {
                Load(); Fit();
                if (!valid) { System.Media.SystemSounds.Beep.Play(); return; }
                Keys.Start(); View.Editing = true; Activate();
            }
            else { View.Editing = false; Keys.Stop(); ApplyMode(); }
        }

        protected override void OnClosed(EventArgs e) { SetEditing(false); base.OnClosed(e); Application.Current.Shutdown(); }

        bool Capturing()
        {
            if (Dialog.Current is VerifyDialog) return true;
            var edit = Dialog.Current as EditDialog;
            return edit != null ? edit.Recorder.IsKeyboardFocused : Dialog.Current == null && View.Editing;
        }

        // 노브를 돌리면 같은 입력이 이어서 들어오므로 잠깐 무시한다.
        void Quiet(string name) { quietName = name; quietUntil = DateTime.UtcNow.AddSeconds(0.5); }

        bool OnKey(KeyPress k)
        {
            if (k.Name != null && k.Name == quietName && DateTime.UtcNow < quietUntil) { Quiet(k.Name); return !k.IsMedia; }
            var verify = Dialog.Current as VerifyDialog;
            if (verify != null) { if (k.Name == verify.Expected) Quiet(k.Name); return verify.Press(k); }
            var edit = Dialog.Current as EditDialog;
            if (edit != null) return edit.Recorder.Record(k);
            if (k.IsRepeat) return true;
            if (k.VirtualKey == 0x1B && k.Mods == 0) { Later(() => SetEditing(false)); return true; }
            int i = View.IndexOf(k.Name);
            if (i >= 0) { Quiet(k.Name); Later(() => Prompt(i)); }
            else if (!k.IsMedia) System.Media.SystemSounds.Beep.Play();
            return i >= 0 || !k.IsMedia;
        }

        public void Prompt(int i)
        {
            if (Dialog.Current != null) return;
            var pad = View.Pad; string place = pad.Place(i);
            var d = new EditDialog(place, pad.Cells[i], i < PadGrid.MaxKeys);
            Keys.Start();
            try
            {
                if (d.Run() != "저장") return;
                string shortcut = d.Recorder.Shortcut; bool write = d.WriteToPad.IsChecked == true;
                if (write)
                {
                    var packets = Packets.Build(pad.DeviceId(i), shortcut);
                    if (packets == null) { Dialog.Message("키패드에 저장할 수 없는 단축키입니다", "단축키 칸을 선택하고 원하는 키를 직접 누르거나, 미디어 키를 메뉴에서 골라 주세요. 바뀐 것은 없습니다."); return; }
                    try { KeypadHid.Send(packets); }
                    catch (IOException e) { Dialog.Message("키패드에 저장하지 못했습니다", e.Message + "\n창의 표시는 바꾸지 않았습니다."); return; }
                }
                var old = pad.Cells[i]; pad.Cells[i] = new Cell(shortcut, d.Note.Text);
                if (!TrySave()) pad.Cells[i] = old;
                View.Refresh();
                if (!write) return;
                if (new VerifyDialog(place, shortcut).Run() == VerifyDialog.Confirmed) Dialog.Message("키패드에 저장됐습니다", $"{place}에서 {Shortcut.Show(shortcut)} 입력을 확인했습니다.");
            }
            finally { Keys.Stop(); if (View.Editing) Activate(); }
        }

        bool TrySave()
        {
            try { Save(); return true; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Dialog.Message("설정을 저장하지 못했습니다", e.Message); return false; }
        }

        public void EditLayout()
        {
            if (Dialog.Current != null) return;
            Load(); Fit();
            if (!valid) { System.Media.SystemSounds.Beep.Play(); return; }
            var d = new LayoutDialog(View.Pad);
            if (d.Run() == "저장" && d.Grid.Problem == null)
            {
                var old = View.Pad.Grid; View.Pad.Grid = d.Grid;
                if (!TrySave()) View.Pad.Grid = old;
                View.Refresh(); Fit();
            }
            if (View.Editing) Activate();
        }

        public void RestoreKnob(int n)
        {
            if (Dialog.Current != null) return;
            Load(); Fit();
            if (!valid || n >= View.Pad.Grid.Knobs.Length) { System.Media.SystemSounds.Beep.Play(); return; }
            var d = new Dialog((View.Pad.Grid.Knobs.Length > 1 ? $"노브 {n + 1}" : "노브") + ": 확대/축소로 되돌릴까요?", "키패드에 저장된 이 노브의 동작 세 개를 바꿉니다.\n왼쪽으로 돌리기: 확대 (Ctrl+Num +)\n누르기: 원래 크기 (Ctrl+Num 0)\n오른쪽으로 돌리기: 축소 (Ctrl+Num -)\n다른 키는 그대로입니다.");
            d.AddButton("되돌리기", isDefault: true); d.AddButton("취소", isCancel: true);
            if (d.Run() != "되돌리기") return;
            try { KeypadHid.Send(Enumerable.Range(0, 3).SelectMany(a => Packets.Build(PadLayout.KnobIndex(n, a) + 1, ZoomKnob[a].Shortcut)).ToList()); }
            catch (IOException e) { Dialog.Message("노브를 되돌리지 못했습니다", e.Message + "\n일부만 바뀌었을 수 있으니 연결을 확인하고 다시 시도해 주세요. 창의 표시는 바꾸지 않았습니다."); return; }
            for (int a = 0; a < 3; a++) View.Pad.Cells[PadLayout.KnobIndex(n, a)] = ZoomKnob[a];
            View.Refresh();
            if (TrySave()) Dialog.Message("노브에 확대/축소를 다시 저장했습니다", "노브를 돌리고 눌러서 잘 되는지 확인해 주세요.");
        }

        [StructLayout(LayoutKind.Sequential)] struct WINDOWPOS { public IntPtr hwnd, after; public int x, y, cx, cy; public uint flags; }
        [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int size, l, t, r, b, l2, t2, r2, b2; public uint flags; }
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO info);
    }

    static class Files
    {
        // 도중에 꺼져도 원래 파일이 깨지지 않게 옆에 쓰고 바꾼다.
        public static void Write(string path, string text)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, text, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
        }
    }
}
