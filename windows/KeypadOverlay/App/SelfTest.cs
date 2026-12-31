using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Keypad.Core;

namespace Keypad.App
{
    // 실제 창을 띄워 편집 흐름을 확인한다. 임시 설정과 가짜 전송만 쓰므로 키패드와 내 설정은 바뀌지 않는다.
    static class SelfTest
    {
        public static int Run(string folder)
        {
            Directory.CreateDirectory(folder);
            string config = Path.Combine(folder, "keys.json");
            File.WriteAllText(config, "{\"version\":2,\"keys\":[" + string.Join(",", new[] { "ctrl+alt+s", "ctrl+alt+u", "ctrl+alt+c", "shift+cmd+r", "ctrl+cmd+p", "cmd+slash" }.Select((s, i) => "{\"shortcut\":\"" + s + "\",\"label\":\"" + (char)('A' + i) + "\"}"))
                + "],\"knob\":[{\"shortcut\":\"ctrl+num_plus\",\"label\":\"확대\"},{\"shortcut\":\"ctrl+num_0\",\"label\":\"원래대로\"},{\"shortcut\":\"ctrl+num_minus\",\"label\":\"축소\"}]}");
            var log = new StringBuilder(); int failures = 0;
            var sent = new List<List<byte[]>>(); bool boom = false;
            KeypadHid.Send = p => { if (boom) throw new IOException("시험용 실패"); sent.Add(p); };
            Keys.AssumeForeground = true;

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var w = new Overlay(config, new Prefs(Path.Combine(folder, "window.txt")));
            w.Show();

            Action<string, bool> check = (n, ok) => { log.AppendLine((ok ? "ok   " : "FAIL ") + n); if (!ok) failures++; };
            Action<int, int, int[]> key = (vk, scan, mods) =>
            {
                foreach (var m in mods) Keys.Process(m, 0, true);
                Keys.Process(vk, scan, true); Keys.Process(vk, scan, false);
                foreach (var m in mods) Keys.Process(m, 0, false);
            };
            int[] none = { }, ctrl = { 0xA2 }, ctrlAlt = { 0xA2, 0xA4 }, ctrlWin = { 0xA2, 0x5B };
            Func<IEnumerable<DependencyObject>> all = () => Dialog.Current == null ? new DependencyObject[0] : Tree(Dialog.Current);
            Func<string> text = () => string.Join("\n", all().OfType<TextBlock>().Select(t => t.Text));
            Action<string> press = t =>
            {
                var b = all().OfType<Button>().FirstOrDefault(x => x.Content as string == t);
                if (b == null) { check("버튼 있음: " + t, false); return; }
                b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            };
            Func<EditDialog> edit = () => Dialog.Current as EditDialog;
            Func<LayoutDialog> grid = () => Dialog.Current as LayoutDialog;
            Action<string> pick = t => edit().Picker.SelectedItem = edit().Picker.Items.OfType<ComboBoxItem>().First(i => (string)i.Content == t);
            Action<Action> later = a => w.Dispatcher.BeginInvoke(a);
            Func<List<byte[]>, List<byte[]>, bool> same = (a, b) => a != null && b != null && a.Count == b.Count && a.Zip(b, (x, y) => x.SequenceEqual(y)).All(x => x);
            Action<string> snap = n => Program.Snapshot((FrameworkElement)Dialog.Current.Content, Path.Combine(folder, n));
            Func<string> file = () => File.ReadAllText(config);
            Func<bool> fits = () => Math.Abs(w.ActualWidth - w.View.Geo.Width * w.Prefs.Scale / 100) < 1 && Math.Abs(w.ActualHeight - w.View.Geo.Height * w.Prefs.Scale / 100) < 1;
            Point small = new Point();

            var steps = new Queue<Action>(new Action[]
            {
                () => { check("메뉴", w.BuildMenu().Items.Count > 15); Program.Snapshot(w.View, Path.Combine(folder, "overlay.png")); w.SetEditing(true); key(0x43, 0x2E, ctrlAlt); },
                () => { check("키를 누르면 편집창이 열림", text().Contains("윗줄 오른쪽 키 수정")); edit().Recorder.Focus(); },
                () => { key(0x4D, 0x32, ctrlWin); check("Win 조합 기록", edit().Recorder.Shortcut == "ctrl+cmd+m" && edit().Recorder.Text == "Ctrl+Win+M"); snap("edit.png"); press("저장"); },
                () => { check("체크하지 않으면 보내지 않음", sent.Count == 0); check("설정 저장", file().Contains("ctrl+cmd+m")); boom = true; key(0x53, 0x1F, ctrlAlt); },
                () => edit().Recorder.Focus(),
                () => { key(0x58, 0x2D, ctrl); edit().WriteToPad.IsChecked = true; press("저장"); },
                () => { check("전송 실패를 알림", text().Contains("시험용 실패")); check("실패하면 표시 유지", w.View.Pad.Cells[0].Shortcut == "ctrl+alt+s"); press("확인"); },
                () => { boom = false; for (int i = 0; i < 4; i++) key(0x6B, 0x4E, ctrl); },
                () => { check("노브로 편집창이 열림", text().Contains("노브 왼쪽으로 돌리기 수정")); pick("볼륨 내리기"); edit().WriteToPad.IsChecked = true; press("저장"); },
                () => { check("노브에 볼륨 전송", same(sent.LastOrDefault(), Packets.Build(13, "volume_down"))); check("미디어 키는 막지 않음", !Keys.Process(0xAF, 0, true)); Keys.Process(0xAF, 0, false); },
                () => { check("다른 입력이면 안내", text().Contains("볼륨+ 입력이 들어왔습니다")); snap("verify.png"); key(0xAE, 0, none); },
                () => { check("같은 입력이면 확인", text().Contains("키패드에 저장됐습니다")); press("확인"); },
                () => { sent.Clear(); later(() => w.RestoreKnob(0)); },
                () => press("취소"),
                () => { check("되돌리기 취소", sent.Count == 0 && w.View.Pad.Cells[12].Shortcut == "volume_down"); later(() => w.RestoreKnob(0)); },
                () => press("되돌리기"),
                () => { check("노브 되돌리기", sent.Count == 1 && sent[0].Count == 15 && w.View.Pad.Cells[12].Equals(Overlay.ZoomKnob[0])); press("확인"); },
                () => { small = new Point(w.Left + w.Width, w.Top + w.Height); later(w.EditLayout); },
                () => { check("배열창이 지금 배열로 열림", grid().Save.IsEnabled && grid().Grid.Same(new PadGrid())); grid().Columns.SelectedIndex = 5; grid().Rows.SelectedIndex = 5; check("너무 많으면 저장 막음", !grid().Save.IsEnabled && text().Contains("12개까지")); grid().Preset.SelectedIndex = 2; },
                () => { check("고른 배열은 저장 가능", grid().Save.IsEnabled); snap("layout.png"); press("취소"); },
                () => { check("배열 취소", w.View.Pad.Grid.Same(new PadGrid())); later(w.EditLayout); },
                () => { grid().Preset.SelectedIndex = 2; press("저장"); },
                () => { check("배열 저장과 창 크기", w.View.Geo.Keys.Length == 9 && fits() && file().Contains("\"rows\": 3")); sent.Clear(); var b = w.View.CellBox(8); int i = w.View.IndexAt(new Point(b.X + b.W / 2, b.Y + b.H / 2)); check("칸 위치 찾기", i == 8); later(() => w.Prompt(i)); },
                () => { check("새 키 편집창", text().Contains("3행 3열 키 수정")); edit().Recorder.Focus(); },
                () => { key(0x46, 0x21, ctrl); edit().WriteToPad.IsChecked = true; press("저장"); },
                () => { check("새 키는 9번으로 전송", same(sent.LastOrDefault(), Packets.Build(9, "ctrl+f"))); press("나중에 확인"); },
                () => later(() => w.Prompt(PadLayout.KnobIndex(1, 1))),
                () => { check("둘째 노브 편집창", text().Contains("노브 2 누르기 수정")); pick("음소거"); edit().WriteToPad.IsChecked = true; press("저장"); },
                () => { check("둘째 노브는 17번으로 전송", same(sent.LastOrDefault(), Packets.Build(17, "mute"))); press("잘 됩니다"); },
                () => { Program.Snapshot(w.View, Path.Combine(folder, "overlay-3x3.png")); later(w.EditLayout); },
                () => { grid().Preset.SelectedIndex = 1; grid().Custom.IsChecked = true; grid().Ids.Text = "1 2 3 4 5 5"; check("겹친 번호는 저장 막음", !grid().Save.IsEnabled && text().Contains("두 번")); grid().Ids.Text = "6 5 4 3 2 1"; press("저장"); },
                () => { check("줄여도 숨은 내용 유지", fits() && file().Contains("\"ctrl+f\"")); check("원래 자리로 돌아옴", Math.Abs(w.Left + w.Width - small.X) < 1 && Math.Abs(w.Top + w.Height - small.Y) < 1); sent.Clear(); later(() => w.Prompt(0)); },
                () => { edit().WriteToPad.IsChecked = true; press("저장"); },
                () => { check("지정한 번호로 전송", sent.Count == 1 && sent[0][2][1] == 6); press("나중에 확인"); },
                () => key(0x1B, 0x01, none),
                () => { check("Esc로 편집 모드 끝내기", !w.View.Editing); check("편집이 끝나면 키를 받지 않음", !Keys.Process(0x41, 0x1E, true)); Keys.Process(0x41, 0x1E, false); },
                () => { string d = KeypadHid.Diagnose(); log.AppendLine(d); check("연결 진단", d.Contains("HID 장치: ")); },
            });
            Action finish = () => { log.AppendLine(failures == 0 ? "PASS" : "FAILED: " + failures); File.WriteAllText(Path.Combine(folder, "log.txt"), log.ToString()); Environment.Exit(failures == 0 ? 0 : 1); };
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            timer.Tick += (s, e) =>
            {
                if (steps.Count == 0) { finish(); return; }
                try { steps.Dequeue()(); } catch (Exception x) { check(x.ToString(), false); finish(); }
            };
            app.DispatcherUnhandledException += (s, e) => { check(e.Exception.ToString(), false); finish(); };
            timer.Start();
            return app.Run();
        }

        static IEnumerable<DependencyObject> Tree(DependencyObject o)
        {
            yield return o;
            foreach (var c in LogicalTreeHelper.GetChildren(o).OfType<DependencyObject>())
                foreach (var x in Tree(c)) yield return x;
        }
    }
}
