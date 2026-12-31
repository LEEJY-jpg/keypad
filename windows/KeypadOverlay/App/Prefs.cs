using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Keypad.App
{
    // 창 크기, 불투명도, 위치. "이름=값" 한 줄씩 저장한다.
    sealed class Prefs
    {
        readonly string path;
        public int Scale = 100, Opacity = 100, Mode = 1;
        public double? X, Y;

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
            if (v.TryGetValue("opacity", out x) && x >= 20 && x <= 100) Opacity = (int)x;
            if (v.TryGetValue("mode", out x) && x >= 0 && x <= 2) Mode = (int)x;
            if (v.TryGetValue("x", out x)) X = x;
            if (v.TryGetValue("y", out x)) Y = x;
        }

        public void Save()
        {
            var c = CultureInfo.InvariantCulture;
            string text = $"scale={Scale}\nopacity={Opacity}\nmode={Mode}\n" + (X.HasValue && Y.HasValue ? "x=" + X.Value.ToString(c) + "\ny=" + Y.Value.ToString(c) + "\n" : "");
            try { Files.Write(path, text); }
            catch (IOException) { } // 창 위치를 기억하지 못해도 앱은 계속 쓸 수 있다.
            catch (UnauthorizedAccessException) { }
        }
    }
}
