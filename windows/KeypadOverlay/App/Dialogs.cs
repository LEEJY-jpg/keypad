using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Keypad.Core;

namespace Keypad.App
{
    // 제목, 설명, 내용, 버튼으로 된 창
    class Dialog : Window
    {
        public static Dialog Current { get; private set; } // 지금 열려 있는 창
        protected readonly StackPanel Body = new StackPanel();
        protected readonly TextBlock Info = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 12) };
        readonly StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        public string Result;

        public Dialog(string title, string info)
        {
            Title = "Keypad Overlay"; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight; ShowInTaskbar = true;
            WindowStartupLocation = WindowStartupLocation.CenterScreen; FontFamily = Ui.Font; FontSize = 13;
            Background = SystemColors.WindowBrush; Foreground = SystemColors.WindowTextBrush; Topmost = true;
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
    }

    // 이름을 적는 창
    sealed class NameDialog : Dialog
    {
        public readonly TextBox Input = new TextBox { Padding = new Thickness(3) };
        public NameDialog(string title, string info, string old, string button) : base(title, info)
        {
            Input.Text = old; Body.Children.Add(Input);
            AddButton(button, isDefault: true); AddButton("취소", isCancel: true);
            Loaded += (s, e) => { Input.Focus(); Input.SelectAll(); };
        }
    }

    // 보낸 뒤 키패드에서 하나씩 눌러 확인하는 창
    sealed class VerifyDialog : Dialog
    {
        public const string Confirmed = "확인됨";
        readonly List<(string Place, string Shortcut)> list;
        readonly bool[] done;
        readonly TextBlock hint = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) };

        public VerifyDialog(List<(string Place, string Shortcut)> items) : base(items.Count == 1 ? "키패드에서 직접 해 보세요" : $"바뀐 {items.Count}개를 키패드에서 하나씩 해 보세요", "")
        {
            list = items; done = new bool[items.Count];
            hint.Text = "누른 값이 맞으면 ✓로 바뀝니다.";
            if (items.Any(x => KeyTable.Media.Any(m => m.Name == x.Shortcut)))
            {
                hint.Text = "미디어 키는 입력이 감지되지 않을 수 있습니다. 기능이 모두 실행되면 '잘 됩니다'를 누르세요.";
                AddButton("잘 됩니다");
            }
            AddButton("나중에 확인", isCancel: true);
            Body.Children.Add(hint);
            Show(null);
        }

        void Show(string extra)
        {
            Info.Text = string.Join("\n", list.Select((x, i) => (done[i] ? "✓ " : "○ ") + x.Place + ": " + Core.Shortcut.Show(x.Shortcut)));
            if (extra != null) hint.Text = extra;
        }

        // 기다리던 입력이면 true
        public bool Press(string name, bool escape)
        {
            int i = Enumerable.Range(0, list.Count).Where(n => !done[n] && list[n].Shortcut == name).DefaultIfEmpty(-1).First();
            if (i >= 0)
            {
                done[i] = true; Show("누른 값이 맞으면 ✓로 바뀝니다.");
                if (done.All(x => x)) { Result = Confirmed; Dispatcher.BeginInvoke(new Action(Close)); }
                return true;
            }
            if (list.Any(x => x.Shortcut == name)) return false; // 이미 확인한 것
            if (escape) Dispatcher.BeginInvoke(new Action(Close));
            else Show((name == null ? "알 수 없는 키" : Core.Shortcut.Show(name)) + " 입력이 들어왔습니다. 맞게 눌렀는데도 이렇게 나오면 다른 자리에 저장됐을 수 있으니 나머지 키도 확인해 주세요.");
            return false;
        }
    }

    // 아이콘을 고르는 창. 누르면 바로 정해진다.
    sealed class IconDialog : Dialog
    {
        const string UseText = "글자로 쓰기";
        public readonly TextBox Search = new TextBox { Width = 170, Padding = new Thickness(3) }, Letters = new TextBox { Width = 90, Padding = new Thickness(3) };
        public readonly StackPanel Page = new StackPanel { Margin = new Thickness(4) };
        readonly ScrollViewer scroll = new ScrollViewer { Height = 270, Margin = new Thickness(0, 0, 0, 10), BorderThickness = new Thickness(1), BorderBrush = Ui.Gray(0.75) };
        readonly Button use;
        readonly Cell cell;
        string picked;

        public IconDialog(Cell c) : base("아이콘 고르기", "'자동으로'를 고르면 설명에 맞춰 따라 바뀝니다.")
        {
            cell = c;
            var auto = Ui.Push("자동으로", () => Done("")); var none = Ui.Push("없음", () => Done("none"));
            auto.Margin = none.Margin = new Thickness(8, 0, 0, 0);
            Body.Children.Add(Ui.Row("찾기", Search, auto, none));
            scroll.Content = Page; Body.Children.Add(scroll);
            Body.Children.Add(Ui.Line(new TextBlock { Text = $"이모지나 글자 ({Icons.MaxText}자까지)", Width = 170, VerticalAlignment = VerticalAlignment.Center }, Letters));
            use = AddButton(UseText, isDefault: true); AddButton("취소", isCancel: true);
            var now = Icons.Of(c); if (now != null && now.Def == null) Letters.Text = now.Text;
            use.IsEnabled = Typed.Length > 0;
            Search.TextChanged += (s, e) => Fill();
            Letters.TextChanged += (s, e) => use.IsEnabled = Typed.Length > 0;
            Loaded += (s, e) => Search.Focus();
            Fill();
        }

        // Cell.Icon에 넣을 값. 취소하면 null
        public string Pick() { return Run() == UseText ? "text:" + Typed : picked; }

        string Typed { get { return Icons.Clip(Letters.Text.Trim()); } }
        void Done(string s) { picked = s; Close(); }

        void Fill()
        {
            string q = Search.Text.Trim();
            Page.Children.Clear();
            if (q.Length > 0)
            {
                var found = Icons.Search(q);
                Add(found.Count == 0 ? "맞는 아이콘이 없습니다. 아래에 글자로 적을 수 있습니다." : "찾은 아이콘", found);
            }
            else
            {
                var best = Icons.Suggest(new Cell(cell.Shortcut, cell.Label)).Take(9).ToList();
                if (best.Count > 0) Add("추천", best);
                foreach (var g in IconTable.Icons.GroupBy(d => d.Category)) Add(g.Key, g);
            }
            scroll.ScrollToTop();
        }

        void Add(string title, IEnumerable<IconDef> icons)
        {
            Page.Children.Add(new TextBlock { Text = title, FontSize = 11, Foreground = SystemColors.GrayTextBrush, Margin = new Thickness(4, 4, 0, 2) });
            var wrap = new WrapPanel();
            foreach (var d in icons)
            {
                string name = d.Name;
                var b = Ui.Flat(new IconView { Def = d, Width = 22, Height = 22 });
                b.ToolTip = d.Title; b.Padding = new Thickness(8);
                if (name == cell.Icon) b.Background = Ui.Rgb(0x3B82F6, 0.35);
                b.Click += (s, e) => Done(name);
                wrap.Children.Add(b);
            }
            Page.Children.Add(wrap);
        }
    }

    // 어느 키패드인지 정하는 창. 뺐다가 다시 꽂은 키패드를 찾는다.
    sealed class PortDialog : Dialog
    {
        const string UseThis = "지금 꽂힌 키패드입니다";
        readonly Func<string, string> ownerOf;
        readonly Button use;
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        readonly TextBlock state = new TextBlock { TextWrapping = TextWrapping.Wrap };
        List<string> before = KeypadHid.Ports();
        string found;

        public PortDialog(string name, Func<string, string> owner) : base((name.Length == 0 ? "이 창" : $"'{name}'") + "의 키패드를 뺐다가 다시 꽂아 주세요",
            "키패드에 고유 번호가 없어서 꽂힌 USB 포트로 구분합니다. 다시 꽂으면 자동으로 넘어갑니다. 키패드 하나만 꽂혀 있으면 아래 버튼을 눌러도 됩니다.")
        {
            ownerOf = owner; Body.Children.Add(state);
            use = AddButton(UseThis); AddButton("취소", isCancel: true);
            Show(0);
            timer.Tick += (s, e) => Poll();
        }

        // 고른 포트. 취소하면 null
        public string Pick()
        {
            timer.Start();
            string r; try { r = Run(); } finally { timer.Stop(); }
            if (found != null) return found;
            var now = KeypadHid.Ports();
            return r == UseThis && now.Count == 1 ? now[0] : null;
        }

        void Poll()
        {
            var now = KeypadHid.Ports(); var added = now.Except(before).ToList();
            if (found != null || now.Count == before.Count && added.Count == 0) return;
            before = now;
            if (added.Count == 1) { found = added[0]; Close(); } else Show(added.Count);
        }

        void Show(int added)
        {
            string t = $"지금 꽂힌 키패드: {before.Count}개", who = before.Count == 1 ? ownerOf(before[0]) : null;
            if (added > 1) t += "\n여러 개가 한꺼번에 꽂혔습니다. 하나만 뺐다가 다시 꽂아 주세요.";
            if (who != null) t += $"\n이 포트는 지금 '{who}' 창에 지정되어 있습니다. 계속하면 이 창으로 바뀝니다.";
            state.Text = t; use.IsEnabled = before.Count == 1;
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
            P("4×3, 노브 2개", new PadGrid(4, 3, KnobSide.Right, KnobSide.Right)),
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
        readonly PadView preview = new PadView { Preview = true };
        readonly PadLayout layout;
        bool filling;

        static ComboBox Combo(double w) { return new ComboBox { Width = w, Margin = new Thickness(0, 0, 8, 0) }; }

        public LayoutDialog(PadLayout l, bool white) : base("키패드 배열", "창에 보이는 배열만 바뀝니다. 키패드에 저장된 단축키는 그대로입니다.")
        {
            layout = l; preview.White = white;
            Preset.Items.Add("자주 쓰는 배열 고르기"); foreach (var p in Presets) Preset.Items.Add(p.Key);
            Preset.SelectedIndex = 0;
            for (int i = 1; i <= PadGrid.MaxSide; i++) { Columns.Items.Add(i + "칸"); Rows.Items.Add(i + "칸"); }
            for (int i = 0; i <= PadGrid.MaxKnobs; i++) Count.Items.Add(i == 0 ? "없음" : i + "개");
            foreach (var s in KnobSides) foreach (var n in SideNames) s.Items.Add(n);
            var stage = new Border { Height = 170, Child = preview };
            Body.Children.Add(stage); Body.Children.Add(Preset);
            Body.Children.Add(Ui.Row("키 가로", Columns, new TextBlock { Text = "세로", Width = 40, VerticalAlignment = VerticalAlignment.Center }, Rows));
            Body.Children.Add(Ui.Row("노브 개수", Count)); Body.Children.Add(Ui.Row("위치 1~3", KnobSides));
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
