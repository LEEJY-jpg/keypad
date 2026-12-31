using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Keypad.Core;

namespace Keypad.App
{
    // 키패드 하나를 맡은 창
    sealed class PadWindow : Window
    {
        public readonly PadView View = new PadView();
        public readonly PadInfo Info;
        public readonly string ConfigFile;
        public readonly Button SendButton = Ui.Flat(""), EndButton = Ui.Flat("편집 끝내기");
        // 마우스를 올리면 오른쪽 위에 나오는 편집, 설정 버튼
        public readonly Border Bar;
        public readonly Button EditTool, SettingsTool;
        bool inside;
        public bool Valid { get; private set; }
        readonly Controller app;
        double lift; // 편집 버튼 줄이 화면에 들어오도록 창을 올린 만큼

        public PadWindow(Controller c, PadInfo info, PadWindow last)
        {
            app = c; Info = info; ConfigFile = Path.Combine(c.Folder, info.File);
            Title = "Keypad Overlay"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false; ShowActivated = false; UseLayoutRounding = true; FontFamily = Ui.Font; FontSize = 11;

            var over = new Canvas();
            foreach (var b in new[] { SendButton, EndButton }) { b.Focusable = false; b.Height = 22; b.Foreground = Brushes.White; b.Background = Ui.Gray(0.36); over.Children.Add(b); }
            SendButton.Click += (s, e) => SendAll();
            EndButton.Click += (s, e) => EndEditing();
            EditTool = Tool("edit", "편집 모드", () => { if (!View.Editing) SetEditing(true); });
            SettingsTool = Tool("settings", "설정", () => app.OpenSettings(this));
            Bar = new Border { Child = Ui.Line(EditTool, SettingsTool), Background = Ui.Gray(0.08, 0.94), BorderBrush = Ui.Gray(1, 0.3), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(1), Visibility = Visibility.Collapsed };
            Canvas.SetRight(Bar, 5); Canvas.SetTop(Bar, 5); over.Children.Add(Bar);
            var root = new Grid(); root.Children.Add(View); root.Children.Add(over);
            Content = root;
            SizeChanged += (s, e) => PlaceButtons();

            View.BackAlpha = c.Prefs.Opacity / 100.0; View.ShowKeys = c.Prefs.ShowKeys; View.White = info.Cap == "white";
            View.Unsent = () => Unsent;
            View.Filling = () => Filling ? app.Fill.Session : null;
            View.Touched = () => { if (app.Editor != null) app.Editor.Finish(true); };
            View.Clicked = i => { if (Filling) app.Fill.Go(i); else Controller.Later(() => Prompt(i)); };
            View.Dropped = Swap;

            Load();
            Size size = Wanted;
            Width = size.Width; Height = size.Height;
            var a = SystemParameters.WorkArea;
            if (info.X.HasValue && info.Y.HasValue) { Left = info.X.Value; Top = info.Y.Value; }
            else if (last != null) { Left = last.Left + last.Width - Width; Top = last.Top - Height - 25; }
            else { Left = a.Right - Width - 20; Top = a.Bottom - Height - 20; }
            SourceInitialized += (s, e) =>
            {
                var h = Handle;
                SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x80); // WS_EX_TOOLWINDOW: Alt+Tab에 나오지 않게
                HwndSource.FromHwnd(h).AddHook(OnMessage);
                ApplyMode();
            };
            // 새 버전에서 창이 커졌거나 화면이 바뀌었어도 화면 안에 다 보이게 한다.
            Loaded += (s, e) => MoveTo(Left, Top);
            UpdateButtons();
        }

        static Button Tool(string icon, string tip, Action act)
        {
            var b = Ui.Flat(new IconView { Brush = Brushes.White, Def = IconTable.Icons.First(d => d.Name == icon), Width = 16, Height = 16 });
            b.Width = 28; b.Height = 24; b.Focusable = false; b.ToolTip = tip; AutomationProperties.SetName(b, tip);
            b.Click += (s, e) => Controller.Later(act);
            return b;
        }
        protected override void OnMouseEnter(MouseEventArgs e) { base.OnMouseEnter(e); Hover(true); }
        protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); Hover(false); }
        // 자체 시험에서도 쓴다.
        public void Hover(bool on) { inside = on; Bar.Visibility = on && !View.Editing ? Visibility.Visible : Visibility.Collapsed; }

        IntPtr Handle { get { return new WindowInteropHelper(this).Handle; } }
        Size Wanted { get { return new Size(View.Base.Width * app.Prefs.Scale / 100.0, View.Base.Height * app.Prefs.Scale / 100.0); } }
        // 창이 여럿이면 안내에 이름을 붙인다.
        string Prefix { get { return app.Pads.Count > 1 ? Info.Name + " · " : ""; } }

        protected override void OnClosed(EventArgs e) { base.OnClosed(e); if (app.Pads.Contains(this)) app.Quit(); }

        // ---- 설정 파일
        void Load()
        {
            try { View.Pad = PadLayout.Parse(File.ReadAllText(ConfigFile)); Valid = true; }
            catch (Exception e) when (e is FormatException || e is IOException || e is UnauthorizedAccessException)
            {
                Valid = false;
                var l = new PadLayout(); l.Cells[0] = new Cell("오류", Info.File); l.Cells[PadLayout.KnobIndex(0, 1)] = new Cell("", "형식 확인");
                View.Pad = l;
            }
        }
        bool Save() { return Controller.Try(() => Files.Write(ConfigFile, View.Pad.ToJson()), "설정을 저장하지 못했습니다"); }

        public void Reload()
        {
            if (app.Editor != null) app.Editor.Finish(true);
            if (Filling) app.Fill.Finish(false);
            Load(); Fit(); RememberFirst();
        }
        public void EditFile() { Process.Start("notepad.exe", "\"" + ConfigFile + "\""); }

        // ---- 키패드에 저장한 값
        public bool Filling { get { return app.Fill != null && app.Fill.Pad == this; } }
        public List<int> Unsent { get { return Valid && !Filling && Info.Sent != null ? View.Pad.Unsent(Info.Sent) : new List<int>(); } }

        // 처음 쓰는 버전에서는 지금 표시가 키패드와 같다고 보고 시작한다.
        public void RememberFirst()
        {
            if (Valid && Info.Sent == null) { Info.Sent = View.Pad.AsSent; app.SaveInfos(); }
            Changed();
        }
        public void SetWhite(bool on) { Info.Cap = on ? "white" : null; View.White = on; app.SaveInfos(); }
        public void Changed() { View.Refresh(); UpdateButtons(); }

        // 칸의 저장 상태. warn이면 눈에 띄게 보여 준다.
        public string Status(int i, out bool warn)
        {
            string now = View.Pad.Neutral(i), was = null;
            if (Info.Sent != null) Info.Sent.TryGetValue(View.Pad.DeviceId(i), out was);
            warn = now == null ? View.Pad.Cells[i].Shortcut.Length > 0 : now != was;
            if (now == null) return warn ? "키패드에 저장할 수 없는 단축키입니다" : was != null ? $"키패드에는 {Shortcut.Show(was)}이(가) 그대로 남아 있습니다" : "단축키가 없습니다";
            if (!warn) return "키패드에 저장된 값과 같습니다";
            return was != null ? $"아직 보내지 않음 · 키패드에는 {Shortcut.Show(was)}" : "아직 키패드에 보내지 않았습니다";
        }

        // 이 창의 키패드에 칸마다 하나씩 보내고 기록한다. 어느 키패드인지 확실하지 않으면 먼저 묻고, 취소하면 false를 돌려준다.
        bool Send(List<(int Id, string Shortcut)> list)
        {
            var now = KeypadHid.Ports();
            if (now.Count == 0) throw new IOException(KeypadHid.WhyNone());
            string port = PadInfo.KnownPort(app.Infos, app.Infos.IndexOf(Info), now) ?? ChoosePort();
            if (port == null) return false;
            try
            {
                foreach (var x in list)
                {
                    var packets = Packets.Build(x.Id, x.Shortcut);
                    if (packets == null) throw new IOException($"{x.Shortcut}은(는) 키패드에 저장할 수 없습니다.");
                    // 도중에 실패하면 이 칸에 무엇이 남았는지 알 수 없다.
                    Info.Sent.Remove(x.Id); app.SaveInfos();
                    KeypadHid.Send(packets, port);
                    Info.Sent[x.Id] = x.Shortcut;
                }
            }
            finally { app.SaveInfos(); Changed(); }
            return true;
        }

        public void SendAll()
        {
            if (Dialog.Current != null || Filling) return;
            if (app.Editor != null) app.Editor.Finish(true);
            var l = View.Pad; var list = Unsent;
            if (list.Count == 0) return;
            try { if (!Send(list.Select(i => (l.DeviceId(i), l.Neutral(i))).ToList())) return; }
            catch (IOException e)
            {
                int left = Unsent.Count, done = list.Count - left;
                Dialog.Message("키패드에 저장하지 못했습니다", e.Message + (done > 0 ? $"\n{done}개는 저장했고 {left}개가 남았습니다." : "") + "\n남은 키는 점으로 표시되어 있습니다. 연결을 확인하고 다시 보내 주세요.");
                return;
            }
            app.Verify(list.Select(i => (Prefix + l.Place(i), l.Neutral(i))).ToList());
            if (View.Editing) Activate();
        }

        void MarkSame()
        {
            if (Dialog.Current != null) return;
            if (app.Editor != null) app.Editor.Finish(true);
            var d = new Dialog("지금 표시가 키패드와 이미 같나요?", $"키를 직접 눌러 확인했을 때만 고르세요. 점 {Unsent.Count}개를 지우고, 키패드에는 아무것도 보내지 않습니다.");
            d.AddButton("이미 같습니다", isDefault: true); d.AddButton("취소", isCancel: true);
            if (d.Run() == "이미 같습니다") Record(View.Pad.AsSent);
        }
        void Record(Dictionary<int, string> sent) { foreach (var s in sent) Info.Sent[s.Key] = s.Value; app.SaveInfos(); Changed(); }

        string ChoosePort()
        {
            string p = new PortDialog(app.Pads.Count > 1 ? Info.Name : "", x => app.Infos.Where(i => i != Info && i.Port == x).Select(i => i.Name).FirstOrDefault()).Pick();
            if (p == null) return null;
            PadInfo.Assign(app.Infos, app.Infos.IndexOf(Info), p); app.SaveInfos();
            return p;
        }
        public void ResetPort()
        {
            if (Dialog.Current != null || ChoosePort() == null) return;
            Dialog.Message("이 창의 키패드를 지정했습니다", "앞으로 이 USB 포트에 꽂힌 키패드에 저장합니다. 다른 포트로 옮기면 저장할 때 다시 묻습니다.");
        }
        public void Rename()
        {
            if (Dialog.Current != null) return;
            string n = app.AskName("키패드 이름", "창 위쪽과 안내에 표시됩니다.", Info.Name, "저장", Info);
            if (n != null) { Info.Name = n; app.SaveInfos(); app.RefreshTitles(); }
        }

        // ---- 창 크기와 위치
        // 배열이나 크기에 맞춰 창 크기를 바꾼다. 오른쪽 아래를 기준으로 하되, top이면 위쪽을 그대로 두고 down만큼 내린다.
        public void Fit(bool top = false, double down = 0)
        {
            Size s = Wanted;
            if (Math.Abs(Width - s.Width) < 0.5 && Math.Abs(Height - s.Height) < 0.5) return;
            double x = Left + Width - s.Width, y = top ? Top + down : Top + Height - s.Height;
            Width = s.Width; Height = s.Height;
            MoveTo(x, y);
            if (!View.Editing) Remember();
        }

        // 화면 밖으로 나가지 않게 옮긴다.
        void MoveTo(double x, double y)
        {
            Rect v = MonitorArea();
            Left = Math.Max(v.Left, Math.Min(x, v.Right - Width)); Top = Math.Max(v.Top, Math.Min(y, v.Bottom - Height));
        }
        void Remember() { Info.X = Left; Info.Y = Top; app.SaveInfos(); }

        // 이 창이 있는 모니터의 작업 영역
        public Rect MonitorArea()
        {
            var source = Handle == IntPtr.Zero ? null : HwndSource.FromHwnd(Handle); // 열기 전이나 닫은 뒤에는 없다.
            var info = new MONITORINFO { size = 40 };
            if (source == null || source.CompositionTarget == null || !GetMonitorInfo(MonitorFromWindow(source.Handle, 2), ref info)) return SystemParameters.WorkArea;
            var m = source.CompositionTarget.TransformFromDevice;
            return new Rect(m.Transform(new Point(info.l2, info.t2)), m.Transform(new Point(info.r2, info.b2)));
        }

        // 2 항상 위, 1 일반, 0 맨 아래. 편집하는 동안에는 항상 위에 둔다.
        public void ApplyMode()
        {
            Topmost = app.Prefs.Mode == 2 || View.Editing;
            if (app.Prefs.Mode == 0 && !View.Editing) SetWindowPos(Handle, new IntPtr(1), 0, 0, 0, 0, 0x13);
        }

        IntPtr OnMessage(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == 0x46 /* WM_WINDOWPOSCHANGING */ && app.Prefs.Mode == 0 && !View.Editing)
            {
                var p = (WINDOWPOS)Marshal.PtrToStructure(l, typeof(WINDOWPOS));
                if ((p.flags & 4) == 0) { p.after = new IntPtr(1); Marshal.StructureToPtr(p, l, false); }
            }
            return IntPtr.Zero;
        }

        // ---- 마우스와 메뉴. 편집 모드의 마우스는 PadView가 받는다.
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            if (View.Editing || e.ButtonState != MouseButtonState.Pressed) return;
            DragMove(); Remember();
        }

        protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
        {
            if (Filling || Dialog.Current != null) return;
            var m = BuildMenu(View.IndexAt(e.GetPosition(View))); m.PlacementTarget = this; m.IsOpen = true;
        }

        public ContextMenu BuildMenu(int at)
        {
            var m = new ContextMenu(); int n = Unsent.Count;
            Action<string, bool, Action> add = (t, on, act) => { var i = new MenuItem { Header = t, IsChecked = on }; i.Click += (s, e) => act(); m.Items.Add(i); };
            if (at >= 0 && Valid) add(View.Pad.Place(at) + " 고치기…", false, () => Prompt(at));
            add("편집 모드", View.Editing, () => { if (View.Editing) EndEditing(); else SetEditing(true); });
            if (n > 0) { add($"키패드에 보내기 ({n})", false, SendAll); add("키패드와 이미 같음…", false, MarkSame); }
            m.Items.Add(new Separator()); add("설정…", false, () => app.OpenSettings(this));
            m.Items.Add(new Separator()); add("종료", false, app.Quit);
            return m;
        }

        // ---- 편집 모드의 버튼 줄
        void UpdateButtons()
        {
            int n = View.Editing ? Unsent.Count : 0; bool narrow = View.Stacked;
            SendButton.Content = Filling ? (narrow ? "채우는 중" : "키를 눌러 채우는 중") : n == 0 ? "✓ 모두 보냄" : narrow ? $"보내기 {n}" : $"키패드에 보내기 ({n})";
            EndButton.Content = narrow ? "끝내기" : "편집 끝내기";
            SendButton.IsEnabled = n > 0; EndButton.IsEnabled = !Filling;
            // 보낼 것이 없거나 채우는 중이면 꺼진 버튼이 아니라 상태 글자로 보이게 한다.
            SendButton.Background = n > 0 ? Ui.Rgb(PadLook.Send) : Brushes.Transparent;
            SendButton.Foreground = n > 0 ? Brushes.White : Ui.Rgb(PadLook.OnPlate);
            EndButton.Opacity = Filling ? 0.6 : 1;
            SendButton.Visibility = EndButton.Visibility = View.Editing ? Visibility.Visible : Visibility.Collapsed;
            Hover(inside);
            PlaceButtons();
        }

        void PlaceButtons()
        {
            if (!View.Editing) return;
            double f = Width / View.Base.Width, m = 8 * f - (View.Stacked ? 5 : 0), y = (View.Geo.Height + View.Header) * f - 4 * f + 2, w = Width - m * 2;
            Action<Button, double, double, double> put = (b, x, top, width) => { Canvas.SetLeft(b, x); Canvas.SetTop(b, top); b.Width = Math.Max(0, width); };
            const double end = 92;
            if (View.Stacked) { put(SendButton, m, y, w); put(EndButton, m, y + 28 * f, w); }
            else { put(SendButton, m, y, w - end - 6); put(EndButton, m + w - end, y, end); }
        }

        // ---- 편집. 아래에 버튼 줄이 생기므로 위쪽을 기준으로 늘리고, 화면에 맞추느라 올린 만큼은 끝날 때 되돌린다.
        public void SetEditing(bool on)
        {
            if (on == View.Editing) return;
            if (on)
            {
                if (app.EditingPad != null) app.EditingPad.SetEditing(false);
                Reload();
                if (!Valid) { System.Media.SystemSounds.Beep.Play(); return; }
                Keys.Start(); View.Editing = true;
                double was = Top; Fit(true); lift = was - Top;
                UpdateButtons(); ApplyMode(); Activate();
                return;
            }
            if (app.Editor != null) app.Editor.Finish(true);
            if (Filling) app.Fill.Finish(false);
            if (!View.Editing) return;
            View.Editing = false; Keys.Stop();
            Fit(true, lift); lift = 0;
            UpdateButtons(); ApplyMode();
        }

        // 사용자가 편집을 끝낼 때. 보내지 않은 키가 있으면 먼저 알린다. 다 보내지 못하면 편집 모드에 그대로 둔다.
        public void EndEditing()
        {
            if (!View.Editing || Dialog.Current != null) return;
            if (app.Editor != null) app.Editor.Finish(true);
            int n = Unsent.Count;
            if (n > 0)
            {
                var d = new Dialog($"{Prefix}{n}개를 아직 보내지 않았습니다", "지금 키패드를 누르면 배열 창의 표시와 다르게 동작합니다. 나중에 보내도 바꾼 내용은 남아 있습니다.");
                d.AddButton("보내기", isDefault: true); d.AddButton("나중에", isCancel: true);
                if (d.Run() == "보내기") { SendAll(); if (Unsent.Count > 0) return; }
            }
            SetEditing(false);
        }

        // 칸 하나의 편집창을 연다.
        public void Prompt(int i)
        {
            if (Dialog.Current != null || Filling) return;
            if (app.Editor != null) app.Editor.Finish(true);
            SetEditing(true);
            if (!View.Editing || !View.Pad.Visible.Contains(i)) return;
            app.Editor = new EditorWindow(app, this, i, Prefix + View.Pad.Place(i));
            app.Editor.Open();
        }

        // 편집창에서 정한 값. 바뀌었으면 파일에 저장한다.
        public void Apply(int i, Cell now, Cell old)
        {
            View.Pad.Cells[i] = now;
            if (!now.Equals(old) && !Save()) View.Pad.Cells[i] = old;
            Changed();
        }

        void Swap(int a, int b)
        {
            View.Pad.Swap(a, b);
            if (!Save()) View.Pad.Swap(a, b);
            Changed();
        }

        // ---- 키를 차례로 눌러 채우기
        public void StartFill()
        {
            if (Dialog.Current != null) return;
            if (app.Editor != null) app.Editor.Finish(true);
            if (app.Fill != null) app.Fill.Finish(false);
            bool was = View.Editing;
            SetEditing(true);
            if (!View.Editing) return;
            if (app.Settings != null) app.Settings.Close();
            app.Fill = new FillWindow(app, this, Prefix, was);
            Changed(); app.Fill.Open();
        }

        // s가 null이면 취소한 것
        public void Filled(FillSession s, PadLayout old, bool keepEditing)
        {
            View.Pad = s == null ? old : s.Layout;
            if (s != null) { if (Save()) { Info.Asked = true; Record(s.Sent); } else View.Pad = old; }
            Changed();
            if (keepEditing) Activate(); else SetEditing(false);
        }

        // ---- 배열과 노브
        public void EditLayout()
        {
            if (Dialog.Current != null) return;
            Reload();
            if (!Valid) { System.Media.SystemSounds.Beep.Play(); return; }
            var d = new LayoutDialog(View.Pad, View.White);
            if (d.Run() == "저장" && d.Grid.Problem == null)
            {
                var old = View.Pad.Grid; View.Pad.Grid = d.Grid;
                if (!Save()) View.Pad.Grid = old;
                Changed(); Fit(); PlaceButtons();
            }
            if (View.Editing) Activate();
        }

        public void RestoreKnob(int n)
        {
            if (Dialog.Current != null) return;
            Reload();
            if (!Valid || n >= View.Pad.Grid.Knobs.Length) { System.Media.SystemSounds.Beep.Play(); return; }
            var d = new Dialog(Prefix + (View.Pad.Grid.Knobs.Length > 1 ? $"노브 {n + 1}" : "노브") + ": 확대/축소로 되돌릴까요?", "키패드에 저장된 이 노브의 동작 세 개를 바꿉니다.\n왼쪽으로 돌리기: 확대 (Ctrl+Num +)\n누르기: 원래 크기 (Ctrl+Num 0)\n오른쪽으로 돌리기: 축소 (Ctrl+Num -)\n다른 키는 그대로입니다.");
            d.AddButton("되돌리기", isDefault: true); d.AddButton("취소", isCancel: true);
            if (d.Run() != "되돌리기") return;
            try { if (!Send(Enumerable.Range(0, 3).Select(a => (PadLayout.KnobIndex(n, a) + 1, Controller.ZoomKnob[a].Shortcut)).ToList())) return; }
            catch (IOException e) { Dialog.Message("노브를 되돌리지 못했습니다", e.Message + "\n일부만 바뀌었을 수 있으니 연결을 확인하고 다시 시도해 주세요. 창의 표시는 바꾸지 않았습니다."); return; }
            for (int a = 0; a < 3; a++) View.Pad.Cells[PadLayout.KnobIndex(n, a)] = Controller.ZoomKnob[a];
            Changed();
            if (Save()) Dialog.Message("노브에 확대/축소를 다시 저장했습니다", "노브를 돌리고 눌러서 잘 되는지 확인해 주세요.");
        }

        [StructLayout(LayoutKind.Sequential)] struct WINDOWPOS { public IntPtr hwnd, after; public int x, y, cx, cy; public uint flags; }
        [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int size, l, t, r, b, l2, t2, r2, b2; public uint flags; }
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO info);
    }

    // 배열 창 옆에 뜨는 작은 창
    class Callout : Window
    {
        readonly PadWindow pad;
        readonly int near; // 가운데를 맞출 칸. 없으면 -1
        bool finished;
        protected readonly StackPanel Body = new StackPanel();

        protected Callout(PadWindow p, double width, int cell)
        {
            pad = p; near = cell; Owner = p;
            Title = "Keypad Overlay"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false; SizeToContent = SizeToContent.WidthAndHeight; FontFamily = Ui.Font; FontSize = 13; Foreground = SystemColors.WindowTextBrush;
            Body.Width = width;
            Content = new Border { Child = Body, Padding = new Thickness(14, 12, 14, 12), CornerRadius = new CornerRadius(8), Background = SystemColors.WindowBrush, BorderBrush = Ui.Gray(0.6), BorderThickness = new Thickness(1) };
            SizeChanged += (s, e) => Place();
        }

        // 배열을 가리지 않게 창의 위나 아래에 둔다.
        void Place()
        {
            Rect v = pad.MonitorArea();
            double x = near < 0 ? pad.Left + pad.Width / 2 : pad.Left + pad.View.CellRect(near).X + pad.View.CellRect(near).Width / 2;
            Left = Math.Max(v.Left, Math.Min(x - ActualWidth / 2, v.Right - ActualWidth));
            Top = pad.Top - ActualHeight - 8 >= v.Top ? pad.Top - ActualHeight - 8 : pad.Top + pad.Height + 8;
        }

        protected virtual void Dismiss() { }
        protected void CloseNow() { finished = true; Close(); }

        // Alt+F4로 닫으면 취소로 본다. 닫히는 도중에는 창을 다시 닫을 수 없어 미룬다.
        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            base.OnClosing(e);
            if (!finished) { e.Cancel = true; Controller.Later(Dismiss); }
        }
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
