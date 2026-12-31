using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Keypad.Core;

namespace Keypad.App
{
    // 칸 하나를 고치는 창. 고치는 내용은 배열 창에 바로 보이고, 닫을 때 파일에 저장한다.
    sealed class EditorWindow : Callout
    {
        static readonly string[] colorNames = new[] { "", "none" }.Concat(CellColor.All.Select(c => c.Name)).ToArray();

        public readonly TextBox Note = new TextBox { Width = 210, Padding = new Thickness(3) };
        public readonly Recorder Recorder = new Recorder { Width = 210, Padding = new Thickness(3) };
        public readonly CheckBox Chain = new CheckBox { Content = $"여러 키 이어서 입력 ({Shortcut.MaxStrokes}개까지)", ToolTip = "숫자나 글자를 차례로 누르면 뒤에 붙습니다. 지우기 키는 마지막 하나를 지웁니다." };
        public readonly CheckBox ShowBox = new CheckBox { Content = "이 키에 단축키 표시", ToolTip = "이 키에만 적용합니다. 설명이 없는 키에는 단축키가 계속 보입니다." };
        public readonly ComboBox Picker = new ComboBox { Width = 210 };
        public readonly TextBlock IconText = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        public readonly Button IconButton;
        public readonly List<Button> Swatches = new List<Button>();
        readonly IconView iconView = new IconView { Width = 17, Height = 17, Margin = new Thickness(0, 0, 6, 0) };
        readonly TextBlock status = new TextBlock { FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 10) };
        readonly Controller app;
        readonly PadWindow owner;
        readonly int index;
        readonly Cell old;
        // 키에서 덜 쓰는 항목은 접어 둔다. 펼치면 앱을 끌 때까지 다음 편집창도 펼쳐서 연다.
        static bool opened;
        public readonly StackPanel Folded = new StackPanel();
        public readonly Button MoreButton = Ui.Flat("");
        string untouched, icon, color;
        bool? shows;

        public EditorWindow(Controller c, PadWindow w, int i, string place) : base(w, 280, i)
        {
            app = c; owner = w; index = i; old = w.View.Pad.Cells[i];
            untouched = old.Label; icon = old.Icon; color = old.Color; shows = old.Shows;
            Note.Text = old.Label; Recorder.Shortcut = old.Shortcut;
            var before = Shortcut.Parse(old.Shortcut);
            Chain.IsChecked = Recorder.Chain = before != null && before.Strokes.Length > 1;
            Chain.Click += (s, e) => { Recorder.Chain = Chain.IsChecked == true; Recorder.Focus(); };

            Picker.Items.Add("볼륨·미디어·확대/축소 고르기");
            foreach (var m in KeyTable.Media) Picker.Items.Add(new ComboBoxItem { Content = m.Title, Tag = new Cell(m.Name, m.Title) });
            Picker.Items.Add(new Separator());
            foreach (var z in Controller.ZoomKnob) Picker.Items.Add(new ComboBoxItem { Content = z.Label, Tag = z });
            Picker.SelectedIndex = 0;

            IconButton = new Button { Content = Ui.Line(iconView, IconText), Width = 210, Padding = new Thickness(6, 3, 6, 3) };
            IconButton.Click += (s, e) => PickIcon();

            Body.Children.Add(new TextBlock { Text = place, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 0, 10) });
            Body.Children.Add(Ui.Row("설명", Note));
            Body.Children.Add(Ui.Row("아이콘", IconButton));
            bool isKey = i < PadGrid.MaxKeys;
            if (isKey)
            {
                var line = Ui.Row("묶음 색");
                foreach (var name in colorNames)
                {
                    var b = Ui.Flat(new Swatch()); string pick = name; var known = CellColor.All.FirstOrDefault(x => x.Name == name);
                    b.ToolTip = name.Length == 0 ? "자동: 같은 단어로 시작하는 키끼리 같은 색" : known == null ? "없음" : known.Title;
                    b.Padding = new Thickness(1); b.Tag = name;
                    b.Click += (s, e) => { color = pick; Update(); };
                    Swatches.Add(b); line.Children.Add(b);
                }
                Folded.Children.Add(line);
            }
            Body.Children.Add(Ui.Row("단축키", Recorder));
            if (!isKey) Body.Children.Add(Ui.Row("", Chain));
            Body.Children.Add(Ui.Row("", Picker));
            if (isKey)
            {
                Folded.Children.Add(Ui.Row("", Chain));
                ShowBox.IsChecked = w.View.Shows(old);
                // 설정과 같게 고르면 따로 정하지 않은 것으로 둔다.
                ShowBox.Click += (s, e) => { bool on = ShowBox.IsChecked == true; shows = on == owner.View.ShowKeys ? (bool?)null : on; Update(); };
                Folded.Children.Add(Ui.Row("", ShowBox));
                MoreButton.Foreground = SystemColors.GrayTextBrush; MoreButton.Click += (s, e) => { opened = Folded.Visibility != Visibility.Visible; Fold(!opened); };
                Body.Children.Add(Ui.Row("", MoreButton)); Body.Children.Add(Folded);
                // 이미 쓰고 있는 항목은 숨기지 않는다.
                Fold(!(opened || old.Color.Length > 0 || old.Shows != null || Recorder.Chain));
            }
            Recorder.ToolTip = "이 칸을 선택하고 단축키를 누르세요";
            Body.Children.Add(status);

            var cancel = Ui.Push("취소", () => Finish(false)); var ok = Ui.Push("완료", () => Finish(true));
            cancel.IsCancel = true; ok.IsDefault = true; cancel.MinWidth = ok.MinWidth = 76; ok.Margin = new Thickness(8, 0, 0, 0);
            var buttons = Ui.Line(cancel, ok); buttons.HorizontalAlignment = HorizontalAlignment.Right;
            Body.Children.Add(buttons);

            Note.TextChanged += (s, e) => Update();
            Recorder.TextChanged += (s, e) => Update();
            Picker.SelectionChanged += (s, e) =>
            {
                var item = Picker.SelectedItem as ComboBoxItem; if (item == null) return;
                var v = (Cell)item.Tag;
                Chain.IsChecked = Recorder.Chain = false; Recorder.Shortcut = v.Shortcut;
                // 설명을 아직 고치지 않았으면 새 기능 이름으로 채운다.
                if (Note.Text == untouched) { untouched = v.Label; Note.Text = v.Label; }
                Controller.Later(() => Picker.SelectedIndex = 0); // 같은 것을 다시 고를 수 있게
            };
        }

        void Fold(bool on)
        {
            Folded.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
            MoreButton.Content = on ? "▸ 더 보기: 색, 이어서 입력, 표시" : "▾ 접기";
        }

        Cell Now { get { return new Cell(Recorder.Shortcut, Note.Text, icon, color, shows); } }

        public void Open()
        {
            owner.View.Selected = index; Update();
            Show(); Activate();
            Note.Focus(); Note.SelectAll();
        }

        public void Finish(bool save)
        {
            if (app.Editor != this) return;
            var now = save ? Now : old;
            app.Editor = null; CloseNow();
            owner.View.Selected = -1;
            owner.Apply(index, now, old);
            if (owner.View.Editing) owner.Activate();
        }
        protected override void Dismiss() { Finish(false); }

        void Update()
        {
            if (app.Editor != this) return;
            var c = Now;
            owner.View.Pad.Cells[index] = c; owner.Changed();
            var pick = Icons.Of(c); string auto = icon.Length == 0 ? "자동: " : "";
            iconView.Def = pick == null ? null : pick.Def;
            IconText.Text = pick == null ? auto + "없음" : pick.Def != null ? auto + pick.Def.Title : "글자: " + pick.Text;
            foreach (var b in Swatches)
            {
                var l = owner.View.Pad.Clone(); string name = (string)b.Tag;
                l.Cells[index] = new Cell(c.Shortcut, c.Label, c.Icon, name, c.Shows);
                ((Swatch)b.Content).Set(name, CellColor.ForKeys(l)[index], name == color);
            }
            bool warn;
            status.Text = owner.Status(index, out warn);
            var typed = Shortcut.Parse(Recorder.Shortcut);
            if (typed != null && typed.Strokes.Length > Shortcut.SureStrokes) { status.Text = $"이어서 {Shortcut.SureStrokes}개까지만 나오는 키패드도 있습니다"; warn = true; }
            status.ToolTip = status.Text;
            status.Foreground = warn ? Ui.Warn : SystemColors.GrayTextBrush;
        }

        void PickIcon()
        {
            string s = new IconDialog(Now).Pick();
            if (s != null) { icon = s; Update(); }
            Activate();
        }

        // 묶음 색을 고르는 동그라미
        sealed class Swatch : FrameworkElement
        {
            string name = ""; CellColor fill; bool on;
            public Swatch() { Width = Height = 23; }
            public void Set(string n, CellColor c, bool selected) { name = n; fill = c; on = selected; InvalidateVisual(); }
            protected override void OnRender(DrawingContext c)
            {
                var center = new Point(11.5, 11.5);
                c.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 23, 23)); // 모서리도 눌리게
                c.DrawEllipse(fill == null ? Ui.Gray(0.4) : Ui.Rgb(fill.Rgb), null, center, 8, 8);
                var inside = new Rect(6, 6, 11, 11);
                if (name.Length == 0) Ui.Shape(c, IconTable.Wand, inside, 11, Brushes.White);
                if (name == "none") Ui.Shape(c, "M6 6l12 12M18 6l-12 12", inside, 9, Brushes.White);
                if (on) c.DrawEllipse(null, new Pen(SystemColors.WindowTextBrush, 2), center, 10.5, 10.5);
            }
        }
    }

    // 누른 단축키를 기록하는 칸
    sealed class Recorder : TextBox
    {
        string shortcut = "";
        public bool Chain; // 켜면 누른 키를 바꾸지 않고 뒤에 붙인다.
        public Recorder() { IsReadOnly = true; IsReadOnlyCaretVisible = false; Cursor = Cursors.Hand; InputMethod.SetIsInputMethodEnabled(this, false); }

        public string Shortcut { get { return shortcut; } set { shortcut = value ?? ""; Text = Core.Shortcut.Show(shortcut); } }

        // true면 이 칸이 처리한 것
        public bool Record(KeyPress k)
        {
            if (k.Mods == 0 && (k.VirtualKey == 0x0D || k.VirtualKey == 0x09 || k.VirtualKey == 0x1B)) return false; // Enter, Tab, Esc는 편집창 조작용
            var now = Core.Shortcut.Parse(shortcut); var keys = now == null ? new Core.Shortcut[0] : now.Strokes;
            if (k.Mods == 0 && k.VirtualKey == 0x08)
            {
                var left = Chain && keys.Length > 1 ? Core.Shortcut.Join(keys.Take(keys.Length - 1)) : null;
                Shortcut = left == null ? "" : left.Name;
                return true;
            }
            if (Chain && k.IsRepeat) return true;
            if (k.Name != null && !Chain) { Shortcut = k.Name; return true; }
            var all = k.Name == null ? null : Core.Shortcut.Join(keys.Concat(new[] { Core.Shortcut.Parse(k.Name) }));
            if (all != null) Shortcut = all.Name; else System.Media.SystemSounds.Beep.Play();
            return true;
        }
    }
}
