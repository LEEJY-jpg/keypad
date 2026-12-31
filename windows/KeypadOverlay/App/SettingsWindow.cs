using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Keypad.Core;

namespace Keypad.App
{
    // 설정 창. "모양"은 모든 창에 함께 적용하고, "키패드"는 고른 키패드에만 적용한다.
    sealed class SettingsWindow : Window
    {
        static readonly int[] scales = { 80, 100, 140 }, modes = { 2, 1, 0 };
        public readonly ComboBox Scale = Combo("작게", "보통", "크게"), Mode = Combo("항상 위", "일반 창처럼 (다른 창에 가려짐)", "바탕화면에 붙이기 (맨 아래)"), Which = Combo(), Cap = Combo("검정", "흰색"), Knob = Combo();
        public readonly Slider Alpha = new Slider { Minimum = 30, Maximum = 100, TickFrequency = 5, SmallChange = 5, LargeChange = 10, IsSnapToTickEnabled = true, Width = 180, VerticalAlignment = VerticalAlignment.Center };
        public readonly CheckBox ShowKeys = new CheckBox { Content = "키에 단축키 표시", ToolTip = "키마다 다르게 하려면 그 키를 고칠 때 정합니다." };
        public readonly TabControl Tabs = new TabControl { Margin = new Thickness(10) };
        readonly CheckBox autoStart = new CheckBox { Content = "로그인할 때 자동 실행" };
        readonly TextBlock percent = Text(), name = Text(), shape = Text(), usb = Text();
        readonly Button port, remove;
        readonly StackPanel whichRow, nameRow, knobRow;
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        readonly Controller app;
        PadWindow current;
        bool filling; // 화면을 채우는 동안에는 바뀐 것으로 보지 않는다.

        static ComboBox Combo(params string[] items) { var c = new ComboBox { Width = 230 }; foreach (var i in items) c.Items.Add(i); return c; }
        static TextBlock Text() { return new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) }; }

        public SettingsWindow(Controller c)
        {
            app = c;
            Title = "키패드 배열 창 설정"; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight; WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = Ui.Font; FontSize = 13; Background = SystemColors.WindowBrush; Foreground = SystemColors.WindowTextBrush; Topmost = true;
            port = Ui.Push("다시 지정…", () => Do(Pad.ResetPort)); remove = Ui.Push("이 창 없애기…", () => Do(() => app.Remove(Pad)));
            var add = Ui.Push("키패드 창 추가…", AddPad); var edit = Ui.Push("파일로 편집", () => Pad.EditFile()); var reload = Ui.Push("다시 불러오기", () => Do(Pad.Reload));
            port.Margin = remove.Margin = reload.Margin = new Thickness(8, 0, 0, 0);
            percent.Margin = new Thickness(10, 0, 0, 0); percent.Width = 40;

            StackPanel root = null;
            Action<string> page = t => { root = new StackPanel { Margin = new Thickness(14, 14, 14, 4), MinWidth = 380 }; Tabs.Items.Add(new TabItem { Header = t, Content = root, Padding = new Thickness(14, 4, 14, 4) }); };
            Func<string, UIElement[], StackPanel> row = (t, items) => { var p = Ui.Row(t, items); p.Margin = new Thickness(0, 0, 0, 10); root.Children.Add(p); return p; };
            page("모양");
            row("크기", new UIElement[] { Scale });
            row("불투명도", new UIElement[] { Alpha, percent });
            row("창 위치", new UIElement[] { Mode });
            row("", new UIElement[] { ShowKeys });
            row("", new UIElement[] { autoStart });
            page("키패드");
            whichRow = row("창", new UIElement[] { Which });
            nameRow = row("이름", new UIElement[] { name, Ui.Push("이름 바꾸기…", () => Do(Pad.Rename)) });
            row("배열", new UIElement[] { shape, Ui.Push("배열 바꾸기…", () => Do(Pad.EditLayout)) });
            row("키캡 색", new UIElement[] { Cap });
            row("단축키", new UIElement[] { Ui.Push("키를 눌러 채우기…", () => Pad.StartFill()) });
            knobRow = row("노브", new UIElement[] { Knob });
            row("USB", new UIElement[] { usb, port, new TextBlock { Width = 8 }, Ui.Push("연결 진단…", () => Do(Diagnose)) });
            row("설정 파일", new UIElement[] { edit, reload });
            row("", new UIElement[] { add, remove });
            Tabs.SelectedIndex = 0; Content = Tabs;

            Scale.SelectionChanged += (s, e) => { if (!filling && Scale.SelectedIndex >= 0) app.SetScale(scales[Scale.SelectedIndex]); };
            Alpha.ValueChanged += (s, e) => { if (filling) return; int v = (int)Math.Round(Alpha.Value / 5) * 5; app.SetOpacity(v); percent.Text = v + "%"; };
            Mode.SelectionChanged += (s, e) => { if (!filling && Mode.SelectedIndex >= 0) app.SetMode(modes[Mode.SelectedIndex]); };
            ShowKeys.Click += (s, e) => app.SetShowKeys(ShowKeys.IsChecked == true);
            autoStart.Click += (s, e) => Controller.AutoStart = autoStart.IsChecked == true;
            Which.SelectionChanged += (s, e) => { if (!filling && Which.SelectedIndex >= 0) { current = app.Pads[Which.SelectedIndex]; Controller.Later(Refresh); } };
            Cap.SelectionChanged += (s, e) => { if (!filling && Cap.SelectedIndex >= 0) Pad.SetWhite(Cap.SelectedIndex == 1); };
            Knob.SelectionChanged += (s, e) => { int k = Knob.SelectedIndex - 1; if (!filling && k >= 0) Controller.Later(() => Do(() => Pad.RestoreKnob(k))); };
            // 열려 있는 동안 USB 연결 상태를 갱신한다.
            timer.Tick += (s, e) => RefreshPort(); timer.Start();
        }

        protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (!e.Handled && e.Key == Key.Escape) { e.Handled = true; Close(); } }
        protected override void OnClosed(EventArgs e) { timer.Stop(); app.Settings = null; base.OnClosed(e); }

        // 지금 고른 창. 없어졌으면 첫 창
        PadWindow Pad { get { return app.Pads.Contains(current) ? current : app.Pads[0]; } }
        public void Select(PadWindow p) { current = p; Refresh(); }

        public void Refresh()
        {
            var p = Pad; bool many = app.Pads.Count > 1; var g = p.View.Pad.Grid;
            filling = true;
            Scale.SelectedIndex = Array.IndexOf(scales, app.Prefs.Scale); Mode.SelectedIndex = Array.IndexOf(modes, app.Prefs.Mode);
            Alpha.Value = app.Prefs.Opacity; percent.Text = app.Prefs.Opacity + "%"; autoStart.IsChecked = Controller.AutoStart; ShowKeys.IsChecked = app.Prefs.ShowKeys;
            Which.Items.Clear(); foreach (var i in app.Pads) Which.Items.Add(i.Info.Name);
            Which.SelectedIndex = app.Pads.IndexOf(p);
            name.Text = p.Info.Name; Cap.SelectedIndex = p.View.White ? 1 : 0;
            shape.Text = p.Valid ? $"키 {g.Columns}×{g.Rows}, 노브 {g.Knobs.Length}개" : "설정 파일을 읽지 못했습니다";
            Knob.Items.Clear(); Knob.Items.Add("확대/축소로 되돌리기");
            for (int k = 0; k < g.Knobs.Length; k++) Knob.Items.Add(g.Knobs.Length == 1 ? "이 노브 되돌리기…" : $"노브 {k + 1} 되돌리기…");
            Knob.SelectedIndex = 0;
            whichRow.Visibility = nameRow.Visibility = remove.Visibility = many ? Visibility.Visible : Visibility.Collapsed;
            knobRow.Visibility = p.Valid && g.Knobs.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            filling = false;
            RefreshPort();
        }

        void RefreshPort()
        {
            var now = KeypadHid.Ports(); string at = Pad.Info.Port; bool many = app.Pads.Count > 1;
            usb.Text = at != null ? (now.Contains(at) ? "연결됨" : "지정한 포트에 연결되지 않음")
                : now.Count == 0 ? "연결되지 않음" : many || now.Count > 1 ? "아직 지정하지 않음 · 보낼 때 물어봄" : "연결됨";
            port.IsEnabled = many || at != null || now.Count > 1;
        }

        // 안내창이 뜨는 동작은 끝난 뒤 설정 창으로 돌아온다.
        void Do(Action act)
        {
            act();
            if (app.Settings != this) return;
            Refresh();
            if (app.EditingPad == null) Activate();
        }

        void AddPad()
        {
            int n = app.Pads.Count;
            Do(app.AddPad);
            if (app.Pads.Count > n) Select(app.Pads.Last());
        }

        static void Diagnose()
        {
            if (Dialog.Current != null) return;
            string text = KeypadHid.Diagnose();
            var d = new Dialog("키패드 연결 진단", text + "\n키패드에는 아무것도 쓰지 않았습니다.");
            d.AddButton("복사"); d.AddButton("닫기", true, true);
            if (d.Run() == "복사") try { Clipboard.SetText(text); } catch (COMException) { System.Media.SystemSounds.Beep.Play(); }
        }
    }
}
