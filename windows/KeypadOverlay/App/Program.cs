using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Keypad.Core;

namespace Keypad.App
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--png") { SavePng(Path.GetFullPath(args[1])); return 0; }
            if (args.Length == 2 && args[0] == "--diagnose") { File.WriteAllText(args[1], KeypadHid.Diagnose()); return 0; }
            if (args.Length == 2 && args[0] == "--self-test") return SelfTest.Run(Path.GetFullPath(args[1]));

            // 이미 떠 있으면 그 창들을 앞으로 가져온다.
            bool first;
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\KeypadOverlay.Show", out first))
            {
                if (!first) { show.Set(); return 0; }
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KeypadOverlay");
                Directory.CreateDirectory(folder);
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                var c = new Controller(folder);
                var wait = ThreadPool.RegisterWaitForSingleObject(show, (s, t) => app.Dispatcher.BeginInvoke(new Action(c.ShowAll)), null, -1, false);
                c.Start();
                int code;
                using (new Tray(c)) code = app.Run();
                wait.Unregister(null);
                return code;
            }
        }

        // 그림을 만들 때 쓰는 예시 배열
        static string DefaultConfig()
        {
            using (var r = new StreamReader(typeof(Program).Assembly.GetManifestResourceStream("keys.default.json"))) return r.ReadToEnd();
        }

        static void SavePng(string path)
        {
            var v = new PadView { Pad = PadLayout.Parse(DefaultConfig()) };
            var size = new Size(v.Geo.Width, v.Geo.Height);
            v.Measure(size); v.Arrange(new Rect(size));
            Snapshot(v, path);
        }

        public static void Snapshot(FrameworkElement v, string path)
        {
            v.UpdateLayout();
            v.Dispatcher.Invoke(new Action(() => { }), DispatcherPriority.Loaded);
            var b = new RenderTargetBitmap((int)Math.Ceiling(v.ActualWidth * 2), (int)Math.Ceiling(v.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32);
            b.Render(v);
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b));
            using (var f = File.Create(path)) e.Save(f);
        }
    }
}
