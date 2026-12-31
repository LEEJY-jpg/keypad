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
    // 제목, 설명, 내용, 버튼으로 된 창
    class Dialog : Window
    {
        public static Dialog Current { get; private set; } // 지금 열려 있는 창
        public static bool TopMost;                        // 배열 창이 항상 위일 때 가려지지 않게
        protected readonly StackPanel Body = new StackPanel();
        protected readonly TextBlock Info = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 12) };
        readonly StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        public string Result;

        public Dialog(string title, string info)
        {
            Title = "Keypad Overlay"; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight; ShowInTaskbar = true;
            WindowStartupLocation = WindowStartupLocation.CenterScreen; FontFamily = new FontFamily("Segoe UI, Malgun Gothic"); FontSize = 13;
            Background = SystemColors.WindowBrush; Foreground = SystemColors.WindowTextBrush; Topmost = TopMost;
            Info.Text = info;
            var root = new StackPanel { Margin = new Thickness(20, 16, 20, 16), Width = 380 };
            root.Children.Add(new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            root.Children.Add(Info); root.Children.Add(Body); root.Children.Add(buttons);
            Content = root;
        }

        public Button AddButton(string text, bool isDefault = false, bool isCancel = false)
        {
            var b = new Button { Content = text, MinWidth = 84, Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(8, 0, 0, 0), IsDefault = isDefault, IsCancel = isCancel };
            b.Click += (s, e) => { Result = text; Close(); };
            buttons.Children.Add(b);
            return b;
        }

        // 누른 버튼의 글자를 돌려준다. 창을 그냥 닫으면 null
        public string Run()
        {
            var before = Current; Current = this;
            Loaded += (s, e) => Activate();
            try { ShowDialog(); } finally { Current = before; }
            return Result;
        }

        public static void Message(string title, string info)
        {
            var d = new Dialog(title, info); d.AddButton("확인", true, true); d.Run();
        }

        protected static UIElement Row(string label, params UIElement[] items)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            p.Children.Add(new TextBlock { Text = label, Width = 70, VerticalAlignment = VerticalAlignment.Center });
            foreach (var i in items) p.Children.Add(i);
            return p;
        }
    }

    // 누른 단축키를 기록하는 칸
    sealed class Recorder : TextBox
    {
        string shortcut = "";
        public Recorder() { IsReadOnly = true; IsReadOnlyCaretVisible = false; Cursor = Cursors.Hand; InputMethod.SetIsInputMethodEnabled(this, false); }

        public string Shortcut { get { return shortcut; } set { shortcut = value ?? ""; Text = Core.Shortcut.Show(shortcut); } }

        // true면 이 칸이 처리한 것
        public bool Record(KeyPress k)
        {
            if (k.Mods == 0 && (k.VirtualKey == 0x0D || k.VirtualKey == 0x09 || k.VirtualKey == 0x1B)) return false; // Enter, Tab, Esc는 편집창 조작용
            if (k.Mods == 0 && k.VirtualKey == 0x08) Shortcut = "";
            else if (k.Name != null) Shortcut = k.Name;
            else System.Media.SystemSounds.Beep.Play();
            return true;
        }
    }

    sealed class EditDialog : Dialog
    {
        public readonly TextBox Note = new TextBox { Width = 300, Padding = new Thickness(3) };
        public readonly Recorder Recorder = new Recorder { Width = 300, Padding = new Thickness(3) };
        public readonly ComboBox Picker = new ComboBox { Width = 300 };
        public readonly CheckBox WriteToPad = new CheckBox { Content = "키패드에도 저장 (실제 단축키 변경)", Margin = new Thickness(0, 6, 0, 0) };
        string untouchedNote;

        public EditDialog(string place, Cell old, bool isKey) : base(place + " 수정", "단축키 칸을 선택하고 키를 누르면 입력됩니다. 아래를 체크하지 않으면 창의 표시만 바뀝니다.")
        {
            Note.Text = untouchedNote = old.Label; Recorder.Shortcut = old.Shortcut;
            Picker.Items.Add("볼륨·미디어·확대/축소 고르기");
            foreach (var m in KeyTable.Media) Picker.Items.Add(new ComboBoxItem { Content = m.Title, Tag = new Cell(m.Name, m.Title) });
            Picker.Items.Add(new Separator());
            var names = new[] { "확대", "원래 크기", "축소" };
            for (int i = 0; i < 3; i++) Picker.Items.Add(new ComboBoxItem { Content = names[i], Tag = new Cell(Overlay.ZoomKnob[i].Shortcut, isKey ? names[i] : Overlay.ZoomKnob[i].Label) });
            Picker.SelectedIndex = 0;
            Picker.SelectionChanged += (s, e) =>
            {
                var item = Picker.SelectedItem as ComboBoxItem; if (item == null) return;
                var c = (Cell)item.Tag;
                Recorder.Shortcut = c.Shortcut;
                if (Note.Text == untouchedNote) Note.Text = untouchedNote = c.Label; // 직접 고친 설명은 그대로 둔다.
            };
            Body.Children.Add(Row("설명", Note)); Body.Children.Add(Row("단축키", Recorder)); Body.Children.Add(Row("", Picker)); Body.Children.Add(WriteToPad);
            AddButton("저장", isDefault: true); AddButton("취소", isCancel: true);
            Loaded += (s, e) => { Note.Focus(); Note.SelectAll(); };
        }
    }

    // 키패드에서 실제로 눌러 확인하는 창
    sealed class VerifyDialog : Dialog
    {
        public const string Confirmed = "확인됨";
        public readonly string Expected;

        public VerifyDialog(string place, string shortcut) : base(place + ": 키패드에서 직접 해 보세요", Core.Shortcut.Show(shortcut) + " 전송을 마쳤습니다. 실제로 같은 값이 나오는지 확인합니다.")
        {
            Expected = shortcut;
            if (KeyTable.Media.Any(m => m.Name == shortcut))
            {
                Info.Text = Core.Shortcut.Show(shortcut) + " 전송을 마쳤습니다. 기능이 실행되면 '잘 됩니다'를 누르세요. 입력이 감지되면 자동으로 넘어갑니다.";
                AddButton("잘 됩니다");
            }
            AddButton("나중에 확인", isCancel: true);
        }

        // true면 다른 곳에 전달하지 않음
        public bool Press(KeyPress k)
        {
            if (!k.IsRepeat)
            {
                if (k.Name == Expected) { Result = Confirmed; Dispatcher.BeginInvoke(new Action(Close)); }
                else if (k.VirtualKey == 0x1B && k.Mods == 0) Dispatcher.BeginInvoke(new Action(Close));
                else Info.Text = (k.Name == null ? "알 수 없는 키" : Core.Shortcut.Show(k.Name)) + " 입력이 들어왔습니다. 기대한 값은 " + Core.Shortcut.Show(Expected) + "입니다. 맞게 조작했는데도 이렇게 나오면 다른 키나 노브 동작이 바뀌었을 수 있으니 나머지도 확인해 주세요.";
            }
            return !k.IsMedia; // 볼륨 같은 기능은 실제로 실행되게 둔다.
        }
    }

    // 키 칸 수와 노브 위치를 정하는 창
    sealed class LayoutDialog : Dialog
    {
        static readonly KnobSide[] Sides = { KnobSide.Left, KnobSide.Right, KnobSide.Top, KnobSide.Bottom };
        static readonly string[] SideNames = { "왼쪽", "오른쪽", "위", "아래" };
        static readonly KeyValuePair<string, PadGrid>[] Presets =
        {
            P("3×2, 노브 1개", new PadGrid()),
            P("3×3, 노브 2개", new PadGrid(3, 3, KnobSide.Right, KnobSide.Right)),
            P("4×3, 노브 3개", new PadGrid(4, 3, KnobSide.Right, KnobSide.Right, KnobSide.Right)),
            P("3×4, 노브 2개", new PadGrid(3, 4, KnobSide.Top, KnobSide.Top)),
            P("3×1, 노브 1개", new PadGrid(3, 1, KnobSide.Right)),
            P("4×1, 노브 없음", new PadGrid(4, 1)),
        };
        static KeyValuePair<string, PadGrid> P(string n, PadGrid g) { return new KeyValuePair<string, PadGrid>(n, g); }

        public readonly ComboBox Preset = new ComboBox { Margin = new Thickness(0, 10, 0, 10) }, Columns = Combo(90), Rows = Combo(90), Count = Combo(90);
        public readonly ComboBox[] KnobSides = Enumerable.Range(0, PadGrid.MaxKnobs).Select(_ => Combo(90)).ToArray();
        public readonly CheckBox Custom = new CheckBox { Content = "키 번호 직접 지정", Width = 140, VerticalAlignment = VerticalAlignment.Center };
        public readonly TextBox Ids = new TextBox { Width = 230, Padding = new Thickness(3) };
        public readonly Button Save;
        readonly TextBlock message = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12, MinHeight = 34, Margin = new Thickness(0, 8, 0, 0) };
        readonly PadView preview = new PadView();
        readonly PadLayout layout;
        bool filling;

        static ComboBox Combo(double w) { return new ComboBox { Width = w, Margin = new Thickness(0, 0, 8, 0) }; }

        public LayoutDialog(PadLayout l) : base("키패드 배열", "창에 보이는 배열만 바뀝니다. 키패드에 저장된 단축키는 그대로입니다.")
        {
            layout = l;
            Preset.Items.Add("자주 쓰는 배열 고르기"); foreach (var p in Presets) Preset.Items.Add(p.Key);
            Preset.SelectedIndex = 0;
            for (int i = 1; i <= PadGrid.MaxSide; i++) { Columns.Items.Add(i + "칸"); Rows.Items.Add(i + "칸"); }
            for (int i = 0; i <= PadGrid.MaxKnobs; i++) Count.Items.Add(i == 0 ? "없음" : i + "개");
            foreach (var s in KnobSides) foreach (var n in SideNames) s.Items.Add(n);
            var stage = new Border { Height = 170, Child = preview };
            Body.Children.Add(stage); Body.Children.Add(Preset);
            Body.Children.Add(Row("키 가로", Columns, new TextBlock { Text = "세로", Width = 40, VerticalAlignment = VerticalAlignment.Center }, Rows));
            Body.Children.Add(Row("노브 개수", Count)); Body.Children.Add(Row("위치 1~3", KnobSides));
            var ids = new StackPanel { Orientation = Orientation.Horizontal }; ids.Children.Add(Custom); ids.Children.Add(Ids);
            Body.Children.Add(ids); Body.Children.Add(message);
            Save = AddButton("저장", isDefault: true); AddButton("취소", isCancel: true);
            Fill(l.Grid);
            Preset.SelectionChanged += (s, e) => { if (Preset.SelectedIndex > 0) Fill(Presets[Preset.SelectedIndex - 1].Value); };
            foreach (var c in new[] { Columns, Rows, Count }.Concat(KnobSides)) c.SelectionChanged += (s, e) => Changed();
            Custom.Click += (s, e) => Changed();
            Ids.TextChanged += (s, e) => Changed();
        }

        public PadGrid Grid
        {
            get
            {
                var g = new PadGrid(Columns.SelectedIndex + 1, Rows.SelectedIndex + 1, KnobSides.Take(Count.SelectedIndex).Select(s => Sides[s.SelectedIndex]).ToArray());
                int n;
                if (Custom.IsChecked == true) g.KeyIds = Ids.Text.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => int.TryParse(x, out n) ? n : 0).ToArray();
                return g;
            }
        }

        void Fill(PadGrid g)
        {
            filling = true;
            Columns.SelectedIndex = g.Columns - 1; Rows.SelectedIndex = g.Rows - 1; Count.SelectedIndex = g.Knobs.Length;
            for (int i = 0; i < KnobSides.Length; i++) KnobSides[i].SelectedIndex = Array.IndexOf(Sides, i < g.Knobs.Length ? g.Knobs[i] : KnobSide.Right);
            Custom.IsChecked = g.KeyIds != null;
            if (g.KeyIds != null) Ids.Text = string.Join(" ", g.KeyIds);
            filling = false;
            Changed();
        }

        void Changed()
        {
            if (filling) return;
            var g = Grid;
            filling = true;
            Ids.IsEnabled = Custom.IsChecked == true;
            if (Custom.IsChecked != true) Ids.Text = string.Join(" ", Enumerable.Range(1, g.KeyCount));
            for (int i = 0; i < KnobSides.Length; i++) KnobSides[i].IsEnabled = i < Count.SelectedIndex;
            filling = false;

            string bad = g.Problem;
            Save.IsEnabled = bad == null;
            message.Text = bad ?? (g.KeyIds == null ? "키 번호는 왼쪽 위부터 차례로 매깁니다. 저장한 키가 다른 자리에서 나오면 직접 지정하세요." : "왼쪽 위부터 차례로 키패드의 키 번호를 적습니다.");
            message.Foreground = bad == null ? SystemColors.GrayTextBrush : Brushes.Firebrick;
            if (bad != null) return;
            var l = layout.Clone(); l.Grid = g; preview.Pad = l;
            double f = Math.Min(Math.Min(380 / preview.Geo.Width, 170 / preview.Geo.Height), 1.2);
            preview.Width = preview.Geo.Width * f; preview.Height = preview.Geo.Height * f;
        }
    }
}
