using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Keypad.App
{
    // 모든 창에 함께 적용하는 모양. "이름=값" 한 줄씩 저장한다.
    sealed class Prefs
    {
        readonly string path;
        public int Scale = 100, Opacity = 100, Mode = 1;
        public bool ShowKeys = true;
        public readonly double? X, Y; // 1.2.0 이하에서 저장한 창 위치. 지금은 pads.json에 둔다.

        public Prefs(string path)
        {
            this.path = path;
            var v = new Dictionary<string, double>();
            try
            {
                foreach (var p in File.ReadAllLines(path).Select(l => l.Split('=')).Where(p => p.Length == 2))
                {
                    double d;
                    if (double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out d)) v[p[0]] = d;
                }
            }
            catch (IOException) { } // 처음 실행이면 파일이 없다.
            catch (UnauthorizedAccessException) { }
            double x;
            if (v.TryGetValue("scale", out x) && x >= 50 && x <= 300) Scale = (int)x;
            if (v.TryGetValue("opacity", out x) && x >= 20 && x <= 100) Opacity = Math.Max(30, (int)x);
            if (v.TryGetValue("mode", out x) && x >= 0 && x <= 2) Mode = (int)x;
            if (v.TryGetValue("keys", out x)) ShowKeys = x != 0;
            if (v.TryGetValue("x", out x)) X = x;
            if (v.TryGetValue("y", out x)) Y = x;
        }

        public void Save()
        {
            try { Files.Write(path, $"scale={Scale}\nopacity={Opacity}\nmode={Mode}\nkeys={(ShowKeys ? 1 : 0)}\n"); }
            catch (IOException) { } // 모양을 기억하지 못해도 앱은 계속 쓸 수 있다.
            catch (UnauthorizedAccessException) { }
        }
    }
}
