using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Keypad.Core;

namespace Keypad.App
{
    // 실제 창을 띄워 편집 흐름을 확인한다. 임시 설정과 가짜 전송만 쓰므로 키패드와 내 설정은 바뀌지 않는다.
    static class SelfTest
    {
        public static int Run(string folder)
        {
            // 전에 남은 파일이 결과를 바꾸지 않게 매번 새 폴더에서 시작한다.
            string data = Path.Combine(folder, "data-" + DateTime.Now.ToString("yyyyMMddHHmmss"));
            Directory.CreateDirectory(data);
            string config = Path.Combine(data, "keys.json"), config2 = Path.Combine(data, "keys-2.json");
            File.WriteAllText(config, "{\"version\":2,\"keys\":[" + string.Join(",", new[] { "ctrl+alt+s", "ctrl+alt+u", "ctrl+alt+c", "shift+cmd+r", "ctrl+cmd+p", "cmd+slash" }.Select((s, i) => "{\"shortcut\":\"" + s + "\",\"label\":\"" + (char)('A' + i) + "\"}"))
                + "],\"knob\":[{\"shortcut\":\"ctrl+num_plus\",\"label\":\"확대\"},{\"shortcut\":\"ctrl+num_0\",\"label\":\"원래대로\"},{\"shortcut\":\"ctrl+num_minus\",\"label\":\"축소\"}]}");
            var log = new StringBuilder(); int failures = 0;
            var sent = new List<List<byte[]>>(); var ports = new List<string>(); var plugged = new List<string> { "A" };
            bool boom = false; int failAfter = -1;
            KeypadHid.Send = (p, port) =>
            {
                if (boom || failAfter == 0) throw new IOException("시험용 실패");
                if (failAfter > 0) failAfter--;
                sent.Add(p); ports.Add(port);
            };
            KeypadHid.Ports = () => plugged.ToList();
            Controller.Discard = File.Delete;
            Keys.AssumeForeground = true;

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var c = new Controller(data, autoOffer: false);
            c.Start();
            Func<PadWindow> p0 = () => c.Pads[0], p1 = () => c.Pads[1];

            Action<string, bool> check = (n, ok) => { log.AppendLine((ok ? "ok   " : "FAIL ") + n); if (!ok) failures++; };
            Action<int, int, int[]> key = (vk, scan, mods) =>
            {
                foreach (var m in mods) Keys.Process(m, 0, true);
                Keys.Process(vk, scan, true); Keys.Process(vk, scan, false);
                foreach (var m in mods) Keys.Process(m, 0, false);
            };
            int[] none = { }, ctrl = { 0xA2 }, ctrlAlt = { 0xA2, 0xA4 }, ctrlWin = { 0xA2, 0x5B };
            Func<Window> top = () => Dialog.Current ?? (Window)c.Editor ?? c.Fill;
            Func<Window, IEnumerable<FrameworkElement>> parts = w => w == null ? new FrameworkElement[0] : Tree(w).OfType<FrameworkElement>().Where(x => x.IsVisible);
            Func<Window, string> textIn = w => string.Join("\n", parts(w).OfType<TextBlock>().Select(t => t.Text));
            Func<string> text = () => textIn(top());
            Func<Window, string, Button> button = (w, t) => parts(w).OfType<Button>().FirstOrDefault(x => x.Content as string == t);
            Action<Button> hit = b => b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Action<Window, string> pressIn = (w, t) => { var b = button(w, t); check("버튼 있음: " + t, b != null && b.IsEnabled); if (b != null) hit(b); };
            Action<string> press = t => pressIn(top(), t);
            Func<LayoutDialog> grid = () => Dialog.Current as LayoutDialog;
            Func<IconDialog> icons = () => Dialog.Current as IconDialog;
            Action<string> pick = t => c.Editor.Picker.SelectedItem = c.Editor.Picker.Items.OfType<ComboBoxItem>().First(i => (string)i.Content == t);
            Func<int, Point> middle = i => { var r = p0().View.CellRect(i); return new Point(r.X + r.Width / 2, r.Y + r.Height / 2); };
            Action<int> click = i => { p0().View.Press(middle(i)); p0().View.Release(middle(i)); };
            Action<int, Point> drag = (i, to) => { p0().View.Press(middle(i)); p0().View.MoveTo(to); p0().View.Release(to); };
            Func<List<byte[]>, List<byte[]>, bool> same = (a, b) => a != null && b != null && a.Count == b.Count && a.Zip(b, (x, y) => x.SequenceEqual(y)).All(x => x);
            Action<FrameworkElement, string> snap = (v, n) => Program.Snapshot(v, Path.Combine(folder, n + ".png"));
            Action<string> snapTop = n => snap((FrameworkElement)top().Content, n);
            Func<string> file = () => File.ReadAllText(config);
            Func<int, Cell> cell = i => p0().View.Pad.Cells[i];
            Func<int[], bool> dots = want => p0().Unsent.SequenceEqual(want);
            Func<bool> fits = () => { var s = p0().View.Base; double f = c.Prefs.Scale / 100.0; return Math.Abs(p0().ActualWidth - s.Width * f) < 1.5 && Math.Abs(p0().ActualHeight - s.Height * f) < 1.5; };
            Func<Window, Rect> frame = w => new Rect(w.Left, w.Top, w.ActualWidth, w.ActualHeight);
            Func<Rect, Rect, bool> near = (a, b) => Math.Abs(a.X - b.X) < 1.5 && Math.Abs(a.Y - b.Y) < 1.5 && Math.Abs(a.Width - b.Width) < 1.5 && Math.Abs(a.Height - b.Height) < 1.5;
            Rect small = new Rect(), big = new Rect();
            string saved = ""; PadLayout keep = null;
            Action wait = () => { }; // 이어서 들어온 같은 입력을 무시하는 0.5초가 지나게 한다.
            Action<bool> chain = on => { c.Editor.Chain.IsChecked = on; c.Editor.Chain.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); };
            Func<string[]> trayTitles = () => Tray.Entries(c).Where(x => x.Title != null && x.Enabled).Select(x => x.Title).ToArray();
            Action<bool> showKey = on => { c.Editor.ShowBox.IsChecked = on; c.Editor.ShowBox.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); };
            Action<int> digits = n => { for (int i = 0; i < n; i++) key(i % 10 == 9 ? 0x30 : 0x31 + i % 10, 0x02 + i % 10, none); };
            // 그림으로 남길 예시 배열
            Dictionary<int, string> sentBefore = null;
            Action<PadGrid> sample = g =>
            {
                var l = new PadLayout { Grid = g };
                var cells = new[] { new Cell("ctrl+c", "복사"), new Cell("ctrl+v", "붙여넣기"), new Cell("ctrl+s", "저장"), new Cell("ctrl+shift+r", "SVN 커밋", "", "purple"), new Cell("shift+cmd+s", "캡처"), new Cell("ctrl+f", "찾기"),
                    new Cell("ctrl+t", "새 탭"), new Cell("ctrl+w", "창 닫기"), new Cell("ctrl+z", "실행 취소"), new Cell("ctrl+p", "인쇄"), new Cell("ctrl+a", "전체 선택"), new Cell("ctrl+alt+s", ""),
                    new Cell("ctrl+num_minus", "축소"), new Cell("ctrl+num_0", "원래 크기"), new Cell("ctrl+num_plus", "확대"), new Cell("volume_down", "볼륨 내리기"), new Cell("mute", "음소거"), new Cell("volume_up", "볼륨 올리기") };
                for (int i = 0; i < cells.Length; i++) l.Cells[i] = cells[i];
                File.WriteAllText(config, l.ToJson()); c.Infos[0].Sent = l.AsSent; p0().Reload();
            };
            int zoomIn = PadLayout.KnobIndex(0, 0);

            // 안내창을 여는 동작은 그 창이 닫힐 때까지 돌아오지 않으므로 단계의 마지막에 둔다.
            var steps = new List<Action>
            {
                // ---- 편집
                () => { check("처음에는 점이 없음", dots(new int[0]) && c.Infos[0].Sent.Count == 9); snap(p0().View, "overlay"); small = frame(p0()); p0().SetEditing(true); key(0x43, 0x2E, ctrlAlt); },
                () => { check("키를 누르면 편집창이 열림", text().Contains("윗줄 오른쪽 키")); check("편집 모드에서 창 크기와 버튼", fits() && !p0().SendButton.IsEnabled);
                    var r = Rect.Intersect(frame(p0()), frame(c.Editor)); check("편집창이 배열을 가리지 않음", r.IsEmpty || r.Width < 1 || r.Height < 1); c.Editor.Recorder.Focus(); },
                () => { key(0x4D, 0x32, ctrlWin); check("단축키 기록과 미리보기", c.Editor.Recorder.Text == "Ctrl+Win+M" && cell(2).Shortcut == "ctrl+cmd+m" && !file().Contains("ctrl+cmd+m"));
                    check("저장 상태 안내", text().Contains("아직 보내지 않음 · 키패드에는 Ctrl+Alt+C") && p0().SendButton.IsEnabled); snap(p0().View, "editing"); snapTop("editor"); press("취소"); },
                () => { check("취소하면 원래대로", c.Editor == null && p0().View.Editing && cell(2).Shortcut == "ctrl+alt+c" && dots(new int[0])); click(2); },
                () => c.Editor.Recorder.Focus(),
                () => { key(0x4D, 0x32, ctrlWin); press("완료"); },
                () => { check("완료해도 보내지 않고 점만 표시", c.Editor == null && sent.Count == 0 && dots(new[] { 2 }) && (string)p0().SendButton.Content == "키패드에 보내기 (1)" && file().Contains("ctrl+cmd+m")); drag(0, middle(1)); },
                () => { check("끌어서 자리 바꾸기", cell(0).Equals(new Cell("ctrl+alt+u", "B")) && cell(1).Equals(new Cell("ctrl+alt+s", "A")) && dots(new[] { 0, 1, 2 }) && c.Editor == null); boom = true; hit(p0().SendButton); },
                () => { check("전송 실패를 알림", text().Contains("시험용 실패") && !text().Contains("저장했고")); check("실패하면 점이 남음", dots(new[] { 0, 1, 2 })); press("확인"); },
                () => { boom = false; failAfter = 1; p0().SendAll(); },
                () => { check("일부만 되면 개수 안내", text().Contains("1개는 저장했고 2개가 남았습니다") && dots(new[] { 1, 2 })); press("확인"); },
                () => { failAfter = -1; sent.Clear(); p0().SendAll(); },
                () => { check("남은 것만 보냄", sent.Count == 2 && same(sent[0], Packets.Build(2, "ctrl+alt+s")) && same(sent[1], Packets.Build(3, "ctrl+cmd+m")) && dots(new int[0]));
                    check("누를 목록", text().Contains("○ 윗줄 가운데 키: Ctrl+Alt+S") && text().Contains("○ 윗줄 오른쪽 키: Ctrl+Win+M"));
                    key(0x41, 0x1E, ctrl); check("다른 입력이면 안내", text().Contains("Ctrl+A 입력이 들어왔습니다"));
                    key(0x4D, 0x32, ctrlWin); check("하나씩 확인됨", text().Contains("✓ 윗줄 오른쪽 키") && text().Contains("○ 윗줄 가운데 키")); snapTop("verify"); key(0x53, 0x1F, ctrlAlt); },
                () => { check("모두 누르면 끝남", text().Contains("키패드에 저장됐습니다")); press("확인"); },
                () => { drag(0, middle(1)); check("두 칸 모두 점", dots(new[] { 0, 1 })); drag(0, middle(1)); check("되돌려 놓으면 점이 사라짐", dots(new int[0]));
                    drag(0, new Point(1, 1)); check("칸 밖에 놓으면 그대로", dots(new int[0]) && c.Editor == null && cell(0).Label == "B"); sent.Clear(); for (int i = 0; i < 4; i++) key(0x6B, 0x4E, ctrl); },
                () => { check("노브로 편집창이 열림", text().Contains("노브 왼쪽으로 돌리기")); pick("볼륨 내리기"); press("완료"); p0().SendAll(); },
                () => { check("노브에 볼륨 전송", sent.Count == 1 && same(sent[0], Packets.Build(13, "volume_down"))); check("미디어 키는 막지 않음", !Keys.Process(0xAF, 0, true)); Keys.Process(0xAF, 0, false);
                    check("다른 미디어 입력이면 안내", text().Contains("볼륨+ 입력이 들어왔습니다")); key(0xAE, 0, none); },
                () => { check("같은 입력이면 확인", text().Contains("키패드에 저장됐습니다")); press("확인"); },

                // ---- 노브 되돌리기와 배열
                () => { sent.Clear(); p0().RestoreKnob(0); },
                () => press("취소"),
                () => { check("되돌리기 취소", sent.Count == 0 && cell(zoomIn).Shortcut == "volume_down"); p0().RestoreKnob(0); },
                () => press("되돌리기"),
                () => { check("노브 되돌리기", sent.Count == 3 && dots(new int[0]) && Enumerable.Range(0, 3).All(a => cell(zoomIn + a).Equals(Controller.ZoomKnob[a]))); press("확인"); },
                () => { big = frame(p0()); p0().EditLayout(); },
                () => { check("배열창이 지금 배열로 열림", grid().Save.IsEnabled && grid().Grid.Same(new PadGrid())); grid().Columns.SelectedIndex = 5; grid().Rows.SelectedIndex = 5; check("너무 많으면 저장 막음", !grid().Save.IsEnabled && text().Contains("12개까지")); grid().Preset.SelectedIndex = 2; },
                () => { check("고른 배열은 저장 가능", grid().Save.IsEnabled); snapTop("layout"); press("취소"); },
                () => { check("배열 취소", p0().View.Pad.Grid.Same(new PadGrid())); p0().EditLayout(); },
                () => { grid().Preset.SelectedIndex = 2; press("저장"); },
                () => { check("배열 저장과 창 크기", p0().View.Geo.Keys.Length == 9 && fits() && file().Contains("\"rows\": 3")); sent.Clear(); click(8); },
                () => { check("새 키 편집창", text().Contains("3행 3열 키")); c.Editor.Recorder.Focus(); },
                () => { key(0x46, 0x21, ctrl); press("완료"); p0().SendAll(); },
                () => { check("새 키는 9번으로 전송", same(sent.LastOrDefault(), Packets.Build(9, "ctrl+f"))); press("나중에 확인"); },
                () => click(PadLayout.KnobIndex(1, 1)),
                () => { check("둘째 노브 편집창", text().Contains("노브 2 누르기")); pick("음소거"); press("완료"); p0().SendAll(); },
                () => { check("둘째 노브는 17번으로 전송", same(sent.LastOrDefault(), Packets.Build(17, "mute"))); press("잘 됩니다"); },
                () => { snap(p0().View, "overlay-3x3"); p0().EditLayout(); },
                () => { grid().Preset.SelectedIndex = 1; grid().Custom.IsChecked = true; grid().Ids.Text = "1 2 3 4 5 5"; check("겹친 번호는 저장 막음", !grid().Save.IsEnabled && text().Contains("두 번")); grid().Ids.Text = "6 5 4 3 2 1"; press("저장"); },
                () => { check("줄여도 숨은 내용 유지", fits() && file().Contains("\"ctrl+f\"")); check("원래 자리로 돌아옴", near(frame(p0()), big)); check("번호가 바뀌면 점 표시", p0().Unsent.Count == 6); sent.Clear(); p0().SendAll(); },
                () => { check("지정한 번호로 전송", sent.Count == 6 && same(sent[0], Packets.Build(6, cell(0).Shortcut))); press("나중에 확인"); },
                () => key(0x1B, 0x01, none),
                () => { check("Esc로 편집 모드 끝내기", !p0().View.Editing && near(frame(p0()), small)); check("편집이 끝나면 키를 받지 않음", !Keys.Process(0x41, 0x1E, true)); Keys.Process(0x41, 0x1E, false); },

                // ---- 아이콘과 색
                () => p0().Prompt(3),
                () => { c.Editor.Note.Text = "SVN 커밋"; check("설명에 맞춰 아이콘 추천", c.Editor.IconText.Text == "자동: 커밋"); check("덜 쓰는 항목은 접혀 있음", !c.Editor.ShowBox.IsVisible); snapTop("editor"); hit(c.Editor.MoreButton); },
                () => { check("펼치면 보임", c.Editor.ShowBox.IsVisible && c.Editor.Swatches[0].IsVisible); snapTop("editor-more"); var r = Rect.Intersect(frame(p0()), frame(c.Editor)); check("펼쳐도 배열을 가리지 않음", r.IsEmpty || r.Width < 1 || r.Height < 1);
                    hit(c.Editor.MoreButton); check("다시 접힘", !c.Editor.ShowBox.IsVisible); hit(c.Editor.IconButton); },
                () => { check("아이콘 고르기 창", icons() != null && !button(top(), "글자로 쓰기").IsEnabled && text().Contains("추천")); snapTop("icons"); icons().Search.Text = "없는말"; check("찾은 것이 없으면 안내", text().Contains("맞는 아이콘이 없습니다")); icons().Search.Text = "copy"; },
                () => { var found = Tree(icons().Page).OfType<Button>().ToList(); check("영어로도 찾음", found.Count == 1 && (string)found[0].ToolTip == "복사"); hit(found[0]); },
                () => { check("고른 아이콘 표시", c.Editor.IconText.Text == "복사"); hit(c.Editor.Swatches.First(b => (string)b.ToolTip == "보라")); snapTop("editor2"); press("완료"); },
                () => { check("아이콘과 색 저장", cell(3).Equals(new Cell("shift+cmd+r", "SVN 커밋", "copy", "purple")) && file().Contains("\"icon\": \"copy\", \"color\": \"purple\"")); p0().Prompt(3); },
                () => hit(c.Editor.IconButton),
                () => { icons().Letters.Text = "ABCD"; press("글자로 쓰기"); },
                () => { check("글자 아이콘은 3자까지", c.Editor.IconText.Text == "글자: ABC"); hit(c.Editor.IconButton); },
                () => press("자동으로"),
                () => { check("자동으로 되돌리기", c.Editor.IconText.Text == "자동: 커밋"); press("취소"); },
                // ---- 키마다 단축키 표시
                () => { check("취소하면 그대로", cell(3).Icon == "copy"); p0().SetEditing(false); p0().Prompt(3); },
                () => { check("키별 표시는 설정을 따라 시작", c.Editor.ShowBox.IsChecked == true && cell(3).Shows == null); showKey(false);
                    check("이 키만 숨김으로 바뀜", !p0().View.Shows(cell(3)) && p0().View.Shows(cell(4))); snapTop("showbox");
                    showKey(true); check("다시 켜면 설정을 따름", cell(3).Shows == null); showKey(false); press("완료"); },
                () => { check("키별 숨김 저장", cell(3).Shows == false && file().Contains("\"showShortcut\": false") && p0().Unsent.Count == 0); check("편집하는 동안에는 숨긴 키도 보임", p0().View.Editing && p0().View.Subtitle(cell(3)) != ""); snap(p0().View, "hide-one-edit");
                    p0().SetEditing(false); check("편집이 끝나면 그 키만 숨김", p0().View.Subtitle(cell(3)) == "" && p0().View.Subtitle(cell(4)) != ""); snap(p0().View, "hide-one"); c.SetShowKeys(false); p0().Prompt(4); },
                () => { check("설정에서 끄면 꺼진 채로 시작", c.Editor.ShowBox.IsChecked == false); showKey(true); press("완료"); },
                () => { p0().SetEditing(false); check("이 키만 표시", cell(4).Shows == true && p0().View.Subtitle(cell(4)) != "" && p0().View.Subtitle(cell(3)) == "" && p0().View.Subtitle(cell(0)) == ""); snap(p0().View, "show-one"); p0().Prompt(4); },
                () => { showKey(false); press("완료"); c.SetShowKeys(true); p0().Prompt(3); },
                () => { showKey(true); press("완료"); check("표시 시험 전으로 되돌림", !file().Contains("showShortcut")); p0().Prompt(PadLayout.KnobIndex(0, 1)); },
                () => { check("노브에는 키별 표시가 없음", !c.Editor.ShowBox.IsLoaded); press("취소"); },

                // ---- 여러 키 이어서 입력
                () => { p0().SetEditing(true); p0().Prompt(4); },
                () => { check("이어서 입력은 꺼진 채로 시작", c.Editor.Chain.IsChecked == false); chain(true); },
                () => { digits(11); check("숫자 10개까지 이어서 기록", c.Editor.Recorder.Text == "1234567890" && cell(4).Shortcut == "1 2 3 4 5 6 7 8 9 0"); check("6개부터 안내", text().Contains("이어서 5개까지만 나오는 키패드도 있습니다")); snapTop("chain");
                    key(0x08, 0x0E, none); key(0x43, 0x2E, ctrl); check("지우기는 마지막 하나만", c.Editor.Recorder.Text == "123456789"); key(0x30, 0x0B, none); press("완료"); sent.Clear(); p0().SendAll(); },
                () => { check("이어서 입력을 한 번에 전송", sent.Count == 1 && same(sent[0], Packets.Build(p0().View.Pad.DeviceId(4), "1 2 3 4 5 6 7 8 9 0")) && file().Contains("1 2 3 4 5 6 7 8 9 0") && text().Contains("○ 아랫줄 가운데 키: 1234567890")); digits(5); },
                wait,
                () => { check("일부만 들어오면 안내", text().Contains("12345 입력이 들어왔습니다")); digits(10); },
                () => { check("열 개가 다 들어오면 확인", text().Contains("키패드에 저장됐습니다")); snap(p0().View, "chain-pad"); press("확인"); },
                () => digits(10),
                () => { check("편집 모드에서 눌러 열기", c.Editor != null && text().Contains("아랫줄 가운데 키") && c.Editor.Chain.IsChecked == true); chain(false); },
                () => { key(0x50, 0x19, ctrlWin); press("완료"); p0().SendAll(); },
                () => press("나중에 확인"),
                // ---- 보내지 않고 편집 끝내기
                () => { drag(0, middle(1)); key(0x1B, 0x01, none); },
                () => { check("보내지 않고 끝내면 알림", text().Contains("2개를 아직 보내지 않았습니다") && p0().View.Editing); snapTop("unsent"); press("나중에"); },
                () => { check("나중에를 고르면 점만 남기고 끝냄", !p0().View.Editing && dots(new[] { 0, 1 })); p0().SetEditing(true); boom = true; hit(p0().EndButton); },
                () => press("보내기"),
                () => { check("보내지 못하면 알림", text().Contains("시험용 실패")); press("확인"); },
                () => { check("보내지 못하면 편집 모드에 남음", p0().View.Editing && dots(new[] { 0, 1 })); boom = false; sent.Clear(); hit(p0().EndButton); },
                () => press("보내기"),
                () => { check("알림에서 바로 보냄", sent.Count == 2 && text().Contains("○ 윗줄 왼쪽 키")); press("나중에 확인"); },
                () => { check("다 보내면 편집을 끝냄", !p0().View.Editing && dots(new int[0]) && Dialog.Current == null); p0().SetEditing(true); drag(0, middle(1)); p0().SendAll(); },
                () => press("나중에 확인"),
                () => { key(0x1B, 0x01, none); },
                () => { check("보낼 것이 없으면 바로 끝냄", !p0().View.Editing && Dialog.Current == null); },
                () => { check("시험 전으로 되돌림", dots(new int[0]) && cell(4).Equals(new Cell("ctrl+cmd+p", "E"))); p0().SetEditing(false); check("한 개일 때는 포트를 묻지 않음", ports.Distinct().SequenceEqual(new[] { "A" }) && c.Infos[0].Port == null && p0().View.Title.Length == 0);
                    var m = p0().BuildMenu(0).Items.OfType<MenuItem>().Select(x => (string)x.Header).ToArray(); check("짧은 우클릭 메뉴", m.SequenceEqual(new[] { "윗줄 왼쪽 키 고치기…", "편집 모드", "설정…", "종료" }));
                    check("알림 영역 메뉴", trayTitles().SequenceEqual(new[] { "배열 창 보이기", "편집 모드", "설정…", "종료" }));
                    p0().Hover(true); check("마우스를 올리면 버튼이 나옴", p0().Bar.IsVisible); snap((FrameworkElement)p0().Content, "hover"); hit(p0().EditTool); },
                () => { check("편집 버튼", p0().View.Editing && !p0().Bar.IsVisible); p0().SetEditing(false); check("편집이 끝나면 다시 나옴", p0().Bar.IsVisible); p0().Hover(false); check("마우스가 나가면 숨김", !p0().Bar.IsVisible); hit(p0().SettingsTool); },
                () => { check("모양부터 열림", textIn(c.Settings).Contains("불투명도") && !textIn(c.Settings).Contains("USB")); snap((FrameworkElement)c.Settings.Content, "settings-look"); c.Settings.Tabs.SelectedIndex = 1; },

                // ---- 설정 창
                () => { var s = c.Settings; check("설정 창이 열림", !textIn(s).Contains("불투명도") && textIn(s).Contains("키 3×2, 노브 1개") && textIn(s).Contains("연결됨")); snap((FrameworkElement)s.Content, "settings");
                    s.Scale.SelectedIndex = 2; s.Alpha.Value = 72; s.Mode.SelectedIndex = 0; },
                () => { check("크기 바꾸기", c.Prefs.Scale == 140 && fits()); check("불투명도는 5% 단위로 바로 적용", c.Prefs.Opacity == 70 && Math.Abs(p0().View.BackAlpha - 0.7) < 0.001); check("창 위치 바꾸기", c.Prefs.Mode == 2 && p0().Topmost);
                    c.Settings.Scale.SelectedIndex = 1; c.SetOpacity(100);
                    var named = new Cell("ctrl+c", "복사"); var bare = new Cell("ctrl+c", ""); var box = c.Settings.ShowKeys; var before = p0().View.Base;
                    Action<bool> tick = on => { box.IsChecked = on; box.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); };
                    check("단축키 표시가 기본", box.IsChecked == true && c.Prefs.ShowKeys && p0().View.Subtitle(named) == "Ctrl+C"); tick(false);
                    check("단축키 숨기기", !c.Prefs.ShowKeys && !new Prefs(Path.Combine(data, "window.txt")).ShowKeys && p0().View.Subtitle(named) == "" && p0().View.Subtitle(bare) == "" && p0().View.Base == before);
                    snap(p0().View, "nokeys");
                    p0().View.Editing = true; check("편집하는 동안에는 단축키가 보임", p0().View.Subtitle(named) == "Ctrl+C"); p0().View.Editing = false; check("편집이 끝나면 다시 숨김", p0().View.Subtitle(named) == "");
                    tick(true); check("단축키 다시 표시", c.Prefs.ShowKeys && p0().View.Subtitle(named) == "Ctrl+C");
                    pressIn(c.Settings, "배열 바꾸기…"); },
                () => { check("설정에서 배열 바꾸기", grid() != null); press("취소"); },
                () => pressIn(c.Settings, "키패드 창 추가…"),
                () => press("취소"),
                () => { check("취소하면 이름도 그대로", c.Pads.Count == 1 && c.Infos[0].Name.Length == 0); pressIn(c.Settings, "키패드 창 추가…"); },

                // ---- 키패드 여러 개
                () => { check("추가 창", (Dialog.Current as NameDialog)?.Input.Text == "키패드 2"); press("추가"); },
                () => { check("추가한 키패드가 설정에 나옴", textIn(c.Settings).Contains("키패드 2") && textIn(c.Settings).Contains("아직 지정하지 않음")); snap((FrameworkElement)c.Settings.Content, "settings2"); c.Settings.Close(); },
                () => { check("창 두 개와 이름", c.Settings == null && c.Pads.Count == 2 && p0().View.Title == "키패드 1" && p1().View.Title == "키패드 2" && trayTitles().Contains("키패드 2 · 편집 모드") && fits() && File.Exists(config2)); check("창이 겹치지 않음", !frame(p0()).IntersectsWith(frame(p1())));
                    ports.Clear(); plugged = new List<string> { "A", "B" }; p1().Prompt(0); },
                () => { check("안내에 이름 표시", text().Contains("키패드 2 · ")); c.Editor.Recorder.Focus(); },
                () => { key(0x46, 0x21, ctrl); check("새 창은 점으로 시작", text().Contains("아직 키패드에 보내지 않았습니다")); press("완료"); p1().SendAll(); },
                () => { check("모르면 다시 꽂으라고 물음", text().Contains("'키패드 2'의 키패드를 뺐다가") && ports.Count == 0 && !button(top(), "지금 꽂힌 키패드입니다").IsEnabled); snapTop("port"); plugged.Remove("B"); },
                wait,
                () => { check("빼면 개수 표시", text().Contains("1개")); plugged.Add("B"); },
                wait,
                () => { check("다시 꽂은 키패드로 전송", ports.SequenceEqual(new[] { "B" }) && c.Infos[1].Port == "B" && c.Infos[0].Port == null); press("나중에 확인"); },
                () => p1().Prompt(0),
                () => { pick("음소거"); press("완료"); p1().SendAll(); },
                () => { check("다음부터는 묻지 않음", ports.SequenceEqual(new[] { "B", "B" })); press("나중에 확인"); },
                () => { p1().SetEditing(false); p0().Prompt(0); },
                () => { pick("재생/정지"); press("완료"); p0().SendAll(); },
                () => { check("첫 창도 처음에는 물음", text().Contains("'키패드 1'")); press("취소"); },
                () => { check("취소하면 보내지 않음", ports.Count == 2 && dots(new[] { 0 })); plugged = new List<string> { "B" }; p0().SendAll(); },
                () => { check("다른 창의 포트면 알림", text().Contains("'키패드 2' 창에 지정")); press("지금 꽂힌 키패드입니다"); },
                () => { check("포트를 옮겨 전송", ports.SequenceEqual(new[] { "B", "B", "B" }) && c.Infos[0].Port == "B" && c.Infos[1].Port == null); press("나중에 확인"); },
                () => p0().Prompt(0),
                () => { plugged.Clear(); pick("음소거"); press("완료"); p0().SendAll(); },
                () => { check("없으면 알림", text().Contains("키패드에 저장하지 못했습니다") && ports.Count == 3 && dots(new[] { 0 })); press("확인"); },
                () => ClickMenu(p0(), "키패드와 이미 같음…"),
                () => { check("같음으로 표시하기 전에 물음", text().Contains("이미 같나요")); press("이미 같습니다"); },
                () => { check("보내지 않고 점만 지움", dots(new int[0]) && ports.Count == 3); p1().SetEditing(true); check("편집 모드는 한 창만", !p0().View.Editing && p1().View.Editing); p1().Rename(); },
                () => { ((NameDialog)Dialog.Current).Input.Text = "키패드 1"; press("저장"); },
                () => { check("같은 이름 막음", text().Contains("이미 있는 이름") && c.Infos[1].Name == "키패드 2"); press("확인"); },
                () => { var l = PadInfo.ParseList(File.ReadAllText(Path.Combine(data, "pads.json"))); check("창 목록 저장", l.Count == 2 && l[0].Port == "B" && l[1].Name == "키패드 2" && l[1].Sent[6] == "mute"); c.Remove(p1()); },
                () => { check("없애기 전에 물음", text().Contains("없앨까요")); press("없애기"); },
                () => { check("하나 남으면 이름 줄 없음", c.Pads.Count == 1 && c.Infos.Count == 1 && p0().View.Title.Length == 0 && fits() && File.Exists(config) && !File.Exists(config2));

                // ---- 눌러서 채우기
                    PadInfo.Assign(c.Infos, 0, "A"); plugged = new List<string> { "A" }; c.Infos[0].Asked = false; c.OfferFill(); check("내용이 있으면 묻지 않음", !c.Infos[0].Asked);
                    keep = p0().View.Pad; File.WriteAllText(config, new PadLayout().ToJson()); c.Infos[0].Sent = new Dictionary<int, string>(); p0().Reload();
                    plugged.Clear(); c.OfferFill(); check("키패드가 없으면 묻지 않음", !c.Infos[0].Asked); plugged.Add("A"); c.OfferFill(); },
                () => { check("빈 배열에 연결되면 물음", text().Contains("키를 눌러 채울까요")); press("나중에"); },
                () => { c.OfferFill(); check("한 번만 물음", Dialog.Current == null); sent.Clear(); p0().StartFill(); },
                () => { check("채우기 시작", c.Fill != null && p0().View.Editing && text().Contains("윗줄 왼쪽 키를 누르세요") && !p0().SendButton.IsEnabled && !p0().EndButton.IsEnabled && p0().View.Selected == 0 && trayTitles().SequenceEqual(new[] { "배열 창 보이기", "종료" }));
                    key(0x43, 0x2E, ctrl); check("들어온 값으로 채우고 다음 칸으로", cell(0).Equals(new Cell("ctrl+c", "복사")) && text().Contains("2 / 9") && !file().Contains("ctrl+c")); key(0x43, 0x2E, ctrl); check("이어서 들어온 같은 입력은 무시", c.Fill.Session.Step == 1 && !text().Contains("이미 넣었습니다")); },
                wait, wait,
                () => { key(0x43, 0x2E, ctrl); check("이미 넣은 값이면 확인", text().Contains("이미 넣었습니다")); snapTop("fill-same"); press("이 칸도 같음"); check("같은 값 넣기", cell(1).Shortcut == "ctrl+c" && c.Fill.Session.Step == 2);
                    press("이전"); key(0x53, 0x1F, ctrlAlt); check("이전 칸을 다시 채움", cell(1).Equals(new Cell("ctrl+alt+s", "")) && c.Fill.Session.Step == 2);
                    key(0x07, 0x7F, none); check("모르는 키 안내", text().Contains("저장할 수 없는 키") && c.Fill.Session.Step == 2); snap(p0().View, "fill"); snapTop("fill-window"); press("건너뛰기");
                    click(5); check("칸을 눌러 옮기기", text().Contains("아랫줄 오른쪽 키")); key(0xAD, 0, none); check("미디어 키도 채움", cell(5).Shortcut == "mute" && text().Contains("한 칸만"));
                    for (int i = 0; i < 3; i++) key(0x6B, 0x4E, ctrl); check("노브를 여러 칸 돌려도 하나만", c.Fill.Session.Step == 7 && cell(zoomIn).Label == "확대"); key(0x60, 0x52, ctrl); key(0x6D, 0x4A, ctrl);
                    check("끝나면 요약", text().Contains("6칸을 채웠습니다") && text().Contains("건너뛴 3칸")); snapTop("fill-end"); press("저장"); },
                () => { check("채운 값 저장", c.Fill == null && p0().View.Editing && file().Contains("ctrl+alt+s") && file().Contains("mute") && cell(2).Shortcut.Length == 0); check("점이 없고 키패드에 보내지 않음", dots(new int[0]) && sent.Count == 0 && c.Infos[0].Sent.Count == 6 && c.Infos[0].Sent[6] == "mute");
                    p0().SetEditing(false); saved = file(); p0().StartFill(); },
                () => digits(3),
                wait,
                () => { check("이어서 들어온 숫자는 한 칸에", cell(0).Equals(new Cell("1 2 3", "")) && c.Fill.Session.Step == 1); press("이전"); key(0x56, 0x2F, ctrl); check("다시 채우기 미리보기", cell(0).Shortcut == "ctrl+v");
                    key(0x1B, 0x01, ctrlAlt); check("조합 Esc는 저장할 수 없는 키로 안내", c.Fill != null && text().Contains("저장할 수 없는 키")); key(0x32, 0x03, none); key(0x1B, 0x01, none); },
                () => { check("Esc가 들어오면 버릴지 물음", text().Contains("채운 2칸을 버릴까요") && cell(1).Shortcut == "2"); snapTop("discard"); press("계속 채우기"); },
                () => { check("계속 채우면 그대로", c.Fill != null && c.Fill.Session.Step == 2 && cell(0).Shortcut == "ctrl+v"); key(0x1B, 0x01, none); },
                () => press("버리기"),
                () => { check("Esc로 취소하면 원래대로", c.Fill == null && !p0().View.Editing && cell(0).Shortcut == "ctrl+c" && file() == saved && fits()); p0().StartFill(); key(0x1B, 0x01, none); },
                () => { check("채운 것이 없으면 Esc로 바로 취소", c.Fill == null && Dialog.Current == null && file() == saved); p0().StartFill(); p0().SetEditing(false); check("편집을 끝내면 함께 취소", c.Fill == null && !p0().View.Editing && file() == saved);
                    c.StartBlank(c.Infos[0]); c.StartBlank(new PadInfo { File = "keys-9.json" }); check("설정 파일이 없을 때만 빈 배열로 만듦", file() == saved && PadLayout.Parse(File.ReadAllText(Path.Combine(data, "keys-9.json"))).IsBlank);

                // ---- 키캡 색과 노브 그림
                    sentBefore = c.Infos[0].Sent; sample(new PadGrid()); c.OpenSettings(p0()); },
                () => { var s = c.Settings; check("키캡은 검정으로 시작", s.Cap.SelectedIndex == 0 && !p0().View.White); s.Tabs.SelectedIndex = 1; s.Cap.SelectedIndex = 1;
                    check("흰 키캡 저장", p0().View.White && PadInfo.ParseList(File.ReadAllText(Path.Combine(data, "pads.json")))[0].Cap == "white"); snap((FrameworkElement)s.Content, "settings-cap"); s.Close(); },
                () => { snap(p0().View, "white-3x2"); c.SetOpacity(30); snap(p0().View, "white-3x2-30"); c.SetOpacity(100); p0().SetEditing(true); c.Infos[0].Sent.Remove(3); p0().Changed(); p0().View.Selected = 1; },
                () => { check("흰 키캡에서도 점 표시", dots(new[] { 2 })); snap((FrameworkElement)p0().Content, "white-3x2-edit"); p0().View.Selected = -1; p0().SetEditing(false);
                    c.Infos[0].Sent = p0().View.Pad.AsSent; p0().Changed(); p0().SetWhite(false); check("다시 검정으로", !p0().View.White && c.Infos[0].Cap == null); },
                () => { snap(p0().View, "black-3x2"); c.SetOpacity(30); snap(p0().View, "black-3x2-30"); p0().SetEditing(true); },
                () => { snap((FrameworkElement)p0().Content, "all-sent-30"); c.SetOpacity(100); snap((FrameworkElement)p0().Content, "all-sent");
                    check("다 보냈으면 버튼 대신 상태 표시", (string)p0().SendButton.Content == "✓ 모두 보냄" && p0().SendButton.Background == Brushes.Transparent && !p0().SendButton.IsEnabled); p0().SetEditing(false); },
                () => p0().EditLayout(),
                () => { grid().Preset.SelectedIndex = 3; snapTop("layout-4x3"); press("저장"); },
                () => { check("4×3에 노브 2개", p0().View.Pad.Grid.Same(new PadGrid(4, 3, KnobSide.Right, KnobSide.Right)) && fits() && p0().View.Geo.Panels.All(x => PadGeometry.Style(x) == PanelStyle.Dial)); sample(p0().View.Pad.Grid); },
                () => { snap(p0().View, "black-4x3"); p0().SetWhite(true); snap(p0().View, "white-4x3"); p0().SetWhite(false); p0().SetEditing(true); c.Infos[0].Sent.Remove(6); p0().Changed(); },
                () => { snap((FrameworkElement)p0().Content, "black-4x3-edit"); p0().SetEditing(false); sample(new PadGrid(3, 2, KnobSide.Top)); },
                () => { snap(p0().View, "black-top"); c.Infos[0].Sent = sentBefore;

                // ---- 좁은 배열
                    keep.Grid = new PadGrid(1, 2); File.WriteAllText(config, keep.ToJson()); c.SetScale(80); p0().SetEditing(true); },
                () => { var v = p0().View; var b = new[] { p0().SendButton, p0().EndButton }.Select(x => new Rect(x.TranslatePoint(new Point(), v), x.RenderSize)).ToArray(); var inside = new Rect(v.RenderSize);
                    check("좁은 배열에서도 버튼이 들어감", fits() && b.All(inside.Contains) && !b[0].IntersectsWith(b[1]) && !b.Any(x => v.CellRect(0).IntersectsWith(x) || v.CellRect(1).IntersectsWith(x))); snap((FrameworkElement)p0().Content, "narrow"); p0().SetEditing(false); p0().Hover(true); },
                () => { check("좁은 배열에서도 마우스 버튼이 들어감", new Rect(p0().View.RenderSize).Contains(new Rect(p0().Bar.TranslatePoint(new Point(), p0().View), p0().Bar.RenderSize))); p0().Hover(false); sample(new PadGrid()); },
                () => { snap(p0().View, "small"); c.SetShowKeys(false); p0().SetEditing(true); },
                () => { snap((FrameworkElement)p0().Content, "small-hidden-edit"); p0().SetEditing(false); },
                () => { string d = KeypadHid.Diagnose(); log.AppendLine(d); check("연결 진단", d.Contains("HID 장치: ")); },
            };

            Action finish = () => { log.AppendLine(failures == 0 ? "PASS" : "FAILED: " + failures); File.WriteAllText(Path.Combine(folder, "log.txt"), log.ToString()); Environment.Exit(failures == 0 ? 0 : 1); };
            int next = 0;
            // 타이머는 처리가 끝나야 다시 돌기 때문에, 안내창을 여는 단계가 멈추지 않도록 단계는 따로 실행한다.
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            timer.Tick += (s, e) =>
            {
                if (next == steps.Count) { finish(); return; }
                var step = steps[next++];
                Controller.Later(() => { try { step(); } catch (Exception x) { check(next + "단계: " + x, false); finish(); } });
            };
            app.DispatcherUnhandledException += (s, e) => { check(e.Exception.ToString(), false); finish(); };
            timer.Start();
            return app.Run();
        }

        static void ClickMenu(PadWindow w, string title)
        {
            w.BuildMenu(-1).Items.OfType<MenuItem>().First(i => (string)i.Header == title).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        }

        static IEnumerable<DependencyObject> Tree(DependencyObject o)
        {
            yield return o;
            foreach (var c in LogicalTreeHelper.GetChildren(o).OfType<DependencyObject>())
                foreach (var x in Tree(c)) yield return x;
        }
    }
}
