using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Keypad.Core;

namespace Keypad.App
{
    // 키패드의 키를 차례로 눌러 배열을 채우는 창. 들어온 값은 배열 창에 바로 보이고, 저장을 눌러야 파일에 남는다.
    // 키패드에 저장된 단축키가 그대로 들어오므로 버튼은 마우스로만 누르고, Esc만 취소로 쓴다.
    sealed class FillWindow : Callout
    {
        public readonly FillSession Session;
        public readonly PadWindow Pad;
        public readonly Button SameButton, SaveButton;
        readonly Button back, skip;
        readonly Controller app;
        readonly bool wasEditing;
        readonly string name;
        readonly TextBlock step = new TextBlock { FontSize = 11, Foreground = SystemColors.GrayTextBrush };
        readonly TextBlock what = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 4, 0, 6) };
        readonly TextBlock note = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, Height = 52 };
        string pending, message = "";

        public FillWindow(Controller c, PadWindow w, string prefix, bool editing) : base(w, 330, -1)
        {
            app = c; Pad = w; name = prefix; wasEditing = editing; Session = new FillSession(w.View.Pad);
            ShowActivated = false; // 키 입력은 배열 창이 앞에 있는 채로 받는다.
            var cancel = Ui.Push("취소", () => Finish(false));
            back = Ui.Push("이전", () => { Session.Back(); Clear(); });
            SameButton = Ui.Push("이 칸도 같음", () => { int j; if (pending != null) Session.Press(pending, out j, true); Clear(); });
            skip = Ui.Push("건너뛰기", () => { Session.Skip(); Clear(); });
            SaveButton = Ui.Push("저장", () => Finish(true));
            var line = Ui.Line(cancel, back, SameButton, skip, SaveButton); line.HorizontalAlignment = HorizontalAlignment.Right;
            foreach (Button b in line.Children) { b.Focusable = false; b.Margin = new Thickness(6, 0, 0, 0); }
            foreach (var e in new UIElement[] { step, what, note, line }) Body.Children.Add(e);
        }

        public void Open() { Update(); Show(); Pad.Activate(); }

        // 들어온 단축키. null이면 표에 없는 키
        public void Got(string s)
        {
            if (Session.Current < 0) return;
            pending = null; message = "";
            int other;
            switch (Session.Press(s, out other))
            {
                case FillResult.Filled: app.Quiet(s); break;
                case FillResult.Same:
                    app.Quiet(s); pending = s;
                    message = $"{Shortcut.Show(s)}은(는) '{Pad.View.Pad.Place(other)}'에 이미 넣었습니다. 이 칸도 같으면 '이 칸도 같음'을 누르세요.";
                    break;
                default: message = "이 앱이 저장할 수 없는 키가 들어왔습니다. 다시 누르거나 건너뛰세요."; break;
            }
            Update();
        }

        public void Go(int i) { Session.Go(i); Clear(); }
        void Clear() { pending = null; message = ""; Update(); }

        void Update()
        {
            if (app.Fill != this) return;
            var l = Session.Layout; int i = Session.Current, n = Session.Order.Length, left = Session.Skipped;
            Pad.View.Selected = i; Pad.View.Pad = l;
            if (i >= 0)
            {
                bool key = i < PadGrid.MaxKeys;
                step.Text = $"{name}{Session.Step + 1} / {n}"; what.Text = l.Place(i) + (key ? "를 누르세요" : "");
                note.Text = message.Length > 0 ? message : (key || (i - PadGrid.MaxKeys) % 3 == 1 ? "키패드에서 한 번 누르세요." : "노브를 한 칸만 돌리세요.") + " 비어 있거나 아무 반응이 없으면 건너뛰세요.";
            }
            else
            {
                step.Text = name + "모두 끝났습니다"; what.Text = left == n ? "채운 칸이 없습니다" : $"{n - left}칸을 채웠습니다";
                bool bare = Session.Got.Keys.Any(k => l.Cells[k].Label.Length == 0);
                note.Text = (left > 0 ? $"건너뛴 {left}칸은 그대로 둡니다. " : "") + (bare ? "설명이 없는 칸은 저장한 뒤 클릭해서 적을 수 있습니다." : "배열 창을 보고 맞으면 저장하세요.");
            }
            note.Foreground = message.Length == 0 ? SystemColors.WindowTextBrush : Ui.Warn;
            back.IsEnabled = Session.Step > 0;
            SameButton.Visibility = pending == null ? Visibility.Collapsed : Visibility.Visible;
            skip.Visibility = i >= 0 ? Visibility.Visible : Visibility.Collapsed;
            SaveButton.Visibility = i >= 0 ? Visibility.Collapsed : Visibility.Visible;
            SaveButton.IsEnabled = left < n;
        }

        // Esc는 키패드의 키에서도 들어올 수 있어, 채운 칸이 있으면 버리기 전에 묻는다. Enter와 Esc는 모두 계속 채우기로 본다.
        public void Escape()
        {
            if (app.Fill != this || Dialog.Current != null) return;
            if (Session.Got.Count > 0)
            {
                var d = new Dialog($"채운 {Session.Got.Count}칸을 버릴까요?", "Esc가 들어왔습니다. 키패드의 키에서 나온 것이면 계속 채우고 그 칸은 건너뛰세요.");
                d.AddButton("계속 채우기", isDefault: true, isCancel: true); d.AddButton("버리기");
                if (d.Run() != "버리기") { Pad.Activate(); return; }
            }
            Finish(false);
        }

        public void Finish(bool save)
        {
            if (app.Fill != this) return;
            app.Fill = null; CloseNow(); Pad.View.Selected = -1;
            Pad.Filled(save ? Session : null, Session.Old, save || wasEditing);
        }
        protected override void Dismiss() { Finish(false); }
    }
}
