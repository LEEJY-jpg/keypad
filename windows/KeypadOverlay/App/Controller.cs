using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using Keypad.Core;
using Microsoft.Win32;

namespace Keypad.App
{
    // 키패드 창들과 편집창, 설정 창을 맡는다. 단축키 입력도 여기서 나눠 준다.
    sealed class Controller
    {
        // Windows의 확대/축소는 Ctrl 조합이다. macOS 앱은 ⌘을 쓴다.
        public static readonly Cell[] ZoomKnob = { new Cell("ctrl+num_plus", "확대"), new Cell("ctrl+num_0", "원래 크기"), new Cell("ctrl+num_minus", "축소") };
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "KeypadOverlay";

        // 자체 시험에서 바꿔 끼운다.
        public static Action<string> Discard = f => Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(f, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);

        public readonly string Folder;
        public readonly Prefs Prefs;
        public readonly List<PadInfo> Infos; // Pads와 순서가 같다.
        public readonly List<PadWindow> Pads = new List<PadWindow>();
        public EditorWindow Editor;
        public FillWindow Fill;
        public SettingsWindow Settings;
        readonly bool autoOffer;
        readonly DispatcherTimer watcher = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        string quietName; DateTime quietUntil;
        bool quitting;

        public Controller(string folder, bool autoOffer = true)
        {
            Folder = folder; this.autoOffer = autoOffer;
            Prefs = new Prefs(Path.Combine(folder, "window.txt"));
            try { Infos = PadInfo.ParseList(File.ReadAllText(InfoFile)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Infos = new List<PadInfo>(); }
            if (Infos.Count == 0) Infos.Add(new PadInfo { X = Prefs.X, Y = Prefs.Y });
            burstTimer.Tick += (s, e) => Flush();
            Keys.Capturing = Capturing; Keys.Pressed = OnKey;
            watcher.Tick += (s, e) => Watch();
        }

        string InfoFile { get { return Path.Combine(Folder, "pads.json"); } }
        public PadWindow EditingPad { get { return Pads.FirstOrDefault(p => p.View.Editing); } }

        public void Start()
        {
            foreach (var i in Infos) { StartBlank(i); Open(i); }
            RefreshTitles();
            if (autoOffer) Later(Watch);
        }

        public static void Later(Action a) { Application.Current.Dispatcher.BeginInvoke(a); }

        public void SaveInfos()
        {
            try { Files.Write(InfoFile, PadInfo.ToJson(Infos)); }
            catch (IOException) { } // 기억하지 못해도 앱은 계속 쓸 수 있다.
            catch (UnauthorizedAccessException) { }
        }

        public void Quit()
        {
            if (quitting) return;
            quitting = true;
            if (Editor != null) Editor.Finish(true);
            if (EditingPad != null) EditingPad.SetEditing(false);
            Application.Current.Shutdown();
        }

        public void ShowAll() { foreach (var p in Pads) p.Activate(); }

        // ---- 키 입력
        bool Capturing()
        {
            if (Dialog.Current != null) return Dialog.Current is VerifyDialog;
            if (Settings != null && Settings.IsActive) return false; // 설정 창에서 누른 키는 편집에 쓰지 않는다.
            if (Editor != null) return Editor.Recorder.IsFocused;
            return EditingPad != null;
        }

        // 노브를 돌리면 같은 입력이 이어서 들어오므로 잠깐 무시한다.
        public void Quiet(string name) { quietName = name; quietUntil = DateTime.UtcNow.AddSeconds(0.5); }

        // 키 하나에서 여러 키가 이어서 나올 수 있어, 이을 수 있는 키는 잠깐 모았다가 한 번에 넘긴다.
        readonly List<Shortcut> burst = new List<Shortcut>();
        readonly DispatcherTimer burstTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        void Collect(string name)
        {
            var s = Shortcut.Parse(name);
            if (s == null || !s.CanChain) { Flush(); Deliver(name); return; }
            burst.Add(s); burstTimer.Stop();
            if (burst.Count == Shortcut.MaxStrokes) Flush(); else burstTimer.Start();
        }
        void Flush()
        {
            burstTimer.Stop();
            var s = Shortcut.Join(burst); burst.Clear();
            if (s != null) Deliver(s.Name);
        }
        // name이 null이면 표에 없는 키
        void Deliver(string name)
        {
            if (Dialog.Current != null)
            {
                var verify = Dialog.Current as VerifyDialog;
                if (verify != null && verify.Press(name, false)) Quiet(name);
                return;
            }
            if (Editor != null) return;
            if (Fill != null) { Fill.Got(name); return; }
            var pad = EditingPad;
            if (pad == null) return;
            int i = pad.View.IndexOf(name);
            if (i >= 0) { Quiet(name); Later(() => pad.Prompt(i)); }
            else if (KeyTable.Media.All(m => m.Name != name)) System.Media.SystemSounds.Beep.Play();
        }

        // true면 다른 곳에 전달하지 않음. 볼륨 같은 기능은 실제로 실행되게 둔다.
        bool OnKey(KeyPress k)
        {
            if (k.Name != null && k.Name == quietName && DateTime.UtcNow < quietUntil) { Quiet(k.Name); return !k.IsMedia; }
            bool escape = k.VirtualKey == 0x1B && k.Mods == 0;
            var verify = Dialog.Current as VerifyDialog;
            if (verify != null)
            {
                if (!k.IsRepeat) { if (!escape) Collect(k.Name); else if (verify.Press(k.Name, true)) Quiet(k.Name); }
                return !k.IsMedia;
            }
            if (Editor != null) return Editor.Recorder.Record(k);
            if (k.IsRepeat) return true;
            if (Fill != null)
            {
                if (escape) Later(() => { if (Fill != null) Fill.Finish(false); }); else Collect(k.Name);
                return !k.IsMedia;
            }
            var pad = EditingPad;
            if (pad == null) return false;
            if (escape) { Later(() => pad.SetEditing(false)); return true; }
            Collect(k.Name);
            return !k.IsMedia || pad.View.IndexOf(k.Name) >= 0;
        }

        // 보낸 뒤 직접 눌러 확인한다.
        public void Verify(List<(string Place, string Shortcut)> list)
        {
            Keys.Start();
            try { if (new VerifyDialog(list).Run() == VerifyDialog.Confirmed) Dialog.Message("키패드에 저장됐습니다", $"{list.Count}개 모두 맞는 입력을 확인했습니다."); }
            finally { Keys.Stop(); }
        }

        // ---- 크기, 불투명도, 창 위치 방식은 모든 창에 함께 적용한다.
        public void SetScale(int v) { Prefs.Scale = v; Prefs.Save(); foreach (var p in Pads) p.Fit(); }
        public void SetShowKeys(bool v) { Prefs.ShowKeys = v; Prefs.Save(); foreach (var p in Pads) p.View.ShowKeys = v; }
        public void SetOpacity(int v) { Prefs.Opacity = v; Prefs.Save(); foreach (var p in Pads) p.View.BackAlpha = v / 100.0; }
        public void SetMode(int v) { Prefs.Mode = v; Prefs.Save(); foreach (var p in Pads) p.ApplyMode(); }

        public static bool AutoStart
        {
            get { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue(RunName) as string == ExePath; }
            set
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                    if (value) k.SetValue(RunName, ExePath); else k.DeleteValue(RunName, false);
            }
        }
        static string ExePath { get { return "\"" + typeof(Controller).Assembly.Location + "\""; } }

        public void OpenSettings(PadWindow p)
        {
            if (Dialog.Current != null) return;
            if (Editor != null) Editor.Finish(true);
            if (Settings == null) { Settings = new SettingsWindow(this); Settings.Show(); }
            Settings.Select(p); Settings.Activate();
        }

        // ---- 설정 파일이 없으면 빈 배열로 시작하고, 빈 배열에 키패드가 연결되면 한 번만 눌러서 채울지 묻는다.
        public void StartBlank(PadInfo i)
        {
            string f = Path.Combine(Folder, i.File);
            if (!File.Exists(f)) Files.Write(f, new PadLayout().ToJson());
        }

        IEnumerable<PadWindow> Waiting { get { return Pads.Where(p => p.Valid && !p.Info.Asked && p.View.Pad.IsBlank); } }

        void Watch()
        {
            OfferFill();
            if (!Waiting.Any()) watcher.Stop(); else if (!watcher.IsEnabled) watcher.Start();
        }

        public void OfferFill()
        {
            var w = Waiting.FirstOrDefault();
            if (w == null || Dialog.Current != null || EditingPad != null || KeypadHid.Ports().Count < Pads.Count) return;
            w.Info.Asked = true; SaveInfos();
            var d = new Dialog((Pads.Count > 1 ? $"'{w.Info.Name}' 창이" : "배열 창이") + " 비어 있습니다. 키를 눌러 채울까요?",
                "키패드에 저장된 단축키는 읽어 올 수 없습니다. 대신 키를 차례로 한 번씩 누르면 들어온 단축키로 채웁니다. 키패드에 저장된 내용은 바뀌지 않습니다.\n\n나중에 설정 창에서도 할 수 있습니다.");
            d.AddButton("눌러서 채우기", isDefault: true); d.AddButton("나중에", isCancel: true);
            if (d.Run() == "눌러서 채우기") w.StartFill();
        }

        // ---- 창 추가와 제거
        void Open(PadInfo i) { var w = new PadWindow(this, i, Pads.LastOrDefault()); Pads.Add(w); w.RememberFirst(); w.Show(); }

        // 이름은 창이 둘 이상일 때만 보여 준다.
        public void RefreshTitles()
        {
            foreach (var p in Pads) { p.View.Title = Pads.Count > 1 ? p.Info.Name : ""; p.Fit(); }
            if (Settings != null) Settings.Refresh();
        }

        // 취소했거나 쓸 수 없는 이름이면 null
        public string AskName(string title, string info, string old, string button, PadInfo except = null)
        {
            var d = new NameDialog(title, info, old, button);
            if (d.Run() != button) return null;
            string n = d.Input.Text.Trim();
            if (n.Length == 0) { Dialog.Message("이름을 적어 주세요", "바뀐 것은 없습니다."); return null; }
            if (Infos.Any(i => i != except && i.Name == n)) { Dialog.Message("이미 있는 이름입니다", "다른 이름을 적어 주세요. 바뀐 것은 없습니다."); return null; }
            return n;
        }

        public void AddPad()
        {
            if (Dialog.Current != null) return;
            // 첫 창에 아직 이름이 없으면 함께 붙인다. 취소하면 그대로 둔다.
            var unnamed = Infos.Where(i => i.Name.Length == 0).ToList();
            foreach (var i in unnamed) i.Name = PadInfo.FreeName(Infos);
            string name = AskName("키패드 창 추가", "키패드마다 창을 하나씩 둡니다. 새 창은 빈칸으로 시작하고, 키를 눌러 채우거나 직접 적을 수 있습니다. 키패드에 저장된 단축키는 그대로입니다.", PadInfo.FreeName(Infos), "추가");
            int n = 2;
            while (Infos.Any(i => i.File == $"keys-{n}.json") || File.Exists(Path.Combine(Folder, $"keys-{n}.json"))) n++;
            var added = new PadInfo { File = $"keys-{n}.json", Name = name, Sent = new Dictionary<int, string>() };
            if (name == null || !Try(() => Files.Write(Path.Combine(Folder, added.File), new PadLayout { Grid = Pads.Last().View.Pad.Grid }.ToJson()), "창을 추가하지 못했습니다"))
            {
                foreach (var i in unnamed) i.Name = "";
                return;
            }
            Infos.Add(added); Open(added); SaveInfos(); RefreshTitles();
            if (autoOffer) Later(Watch);
        }

        public void Remove(PadWindow w)
        {
            if (Dialog.Current != null || Pads.Count < 2) return;
            w.SetEditing(false);
            var d = new Dialog($"'{w.Info.Name}' 창을 없앨까요?", "이 창의 배열과 설명을 담은 파일은 휴지통으로 옮깁니다. 키패드에 저장된 단축키는 그대로입니다.");
            d.AddButton("없애기", isDefault: true); d.AddButton("취소", isCancel: true);
            if (d.Run() != "없애기") return;
            if (!Try(() => { if (File.Exists(w.ConfigFile)) Discard(w.ConfigFile); }, "파일을 휴지통으로 옮기지 못했습니다")) return;
            Pads.Remove(w); Infos.Remove(w.Info); SaveInfos(); w.Close(); RefreshTitles();
        }

        // 파일 작업을 하고, 실패하면 알린 뒤 false를 돌려준다.
        public static bool Try(Action act, string failed)
        {
            try { act(); return true; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is OperationCanceledException) { Dialog.Message(failed, e.Message); return false; }
        }
    }
}
