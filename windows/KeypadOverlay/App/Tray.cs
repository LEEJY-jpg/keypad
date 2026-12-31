using System;
using System.Collections.Generic;
using System.Drawing;
using Forms = System.Windows.Forms;

namespace Keypad.App
{
    // 알림 영역 아이콘. 배열 창이 다른 창에 가려져도 쓸 수 있다.
    sealed class Tray : IDisposable
    {
        public sealed class Entry { public string Title; public bool Checked, Enabled; public Action Act; } // Title이 null이면 구분선

        readonly Forms.NotifyIcon icon;

        public Tray(Controller app)
        {
            var menu = new Forms.ContextMenuStrip();
            menu.Opening += (s, e) => { Fill(menu, app); e.Cancel = false; };
            icon = new Forms.NotifyIcon { Icon = Icon.ExtractAssociatedIcon(typeof(Tray).Assembly.Location), Text = "키패드 배열 창", ContextMenuStrip = menu, Visible = true };
            icon.MouseClick += (s, e) => { if (e.Button == Forms.MouseButtons.Left && Dialog.Current == null) app.ShowAll(); };
        }

        // 안내창이 떠 있거나 채우는 동안에는 막는다.
        public static List<Entry> Entries(Controller app)
        {
            var list = new List<Entry>(); bool free = Dialog.Current == null, idle = free && app.Fill == null;
            Action<string, bool, bool, Action> add = (t, on, enabled, act) => list.Add(new Entry { Title = t, Checked = on, Enabled = enabled, Act = act });
            // 바탕화면에 붙인 창은 앞으로 가져올 수 없다.
            if (app.Prefs.Mode != 0) { add("배열 창 보이기", false, free, app.ShowAll); list.Add(new Entry()); }
            foreach (var p in app.Pads)
            {
                string who = app.Pads.Count > 1 ? p.Info.Name + " · " : ""; int n = p.Unsent.Count;
                add(who + "편집 모드", p.View.Editing, idle, () => { if (p.View.Editing) p.EndEditing(); else p.SetEditing(true); });
                if (n > 0) add(who + $"키패드에 보내기 ({n})", false, idle, p.SendAll);
            }
            list.Add(new Entry()); add("설정…", false, idle, () => app.OpenSettings(app.EditingPad ?? app.Pads[0]));
            list.Add(new Entry()); add("종료", false, free, app.Quit);
            return list;
        }

        static void Fill(Forms.ContextMenuStrip menu, Controller app)
        {
            menu.Items.Clear();
            foreach (var x in Entries(app))
            {
                if (x.Title == null) { menu.Items.Add(new Forms.ToolStripSeparator()); continue; }
                // 메뉴가 닫힌 뒤에 실행해야 안내창과 겹치지 않는다. &는 단축 글자로 쓰이므로 겹쳐 적는다.
                var act = x.Act; var item = new Forms.ToolStripMenuItem(x.Title.Replace("&", "&&")) { Checked = x.Checked, Enabled = x.Enabled };
                item.Click += (s, e) => Controller.Later(act);
                menu.Items.Add(item);
            }
        }

        public void Dispose() { icon.Visible = false; icon.Dispose(); }
    }
}
