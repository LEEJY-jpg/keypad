using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.Script.Serialization;

namespace Keypad.Core
{
    // 창 하나가 맡은 키패드. 배열과 단축키는 File에, 나머지는 이 PC에서만 뜻이 있어 pads.json에 둔다.
    public sealed class PadInfo
    {
        public string File = "keys.json", Name = "";
        public string Port;                  // USB 포트. 이 키패드에는 고유 번호가 없어 포트로 구분한다. 모르면 null
        public double? X, Y;                 // 창 위치
        public Dictionary<int, string> Sent; // 키 번호마다 키패드에 마지막으로 저장한 단축키. 읽어 올 수 없어 앱이 기억한다. 아직 정하지 않았으면 null
        public bool Asked;                   // 빈 배열을 눌러서 채울지 물어봤는지
        public string Cap;                   // 키캡 색. "white"면 흰색, 없으면 검정

        // 형식이 잘못됐으면 빈 목록
        public static List<PadInfo> ParseList(string json)
        {
            try
            {
                return ((object[])new JavaScriptSerializer().DeserializeObject(json)).Cast<Dictionary<string, object>>().Select(d =>
                {
                    Func<string, object> get = k => { object v; return d.TryGetValue(k, out v) ? v : null; };
                    Func<string, double?> number = k => get(k) == null ? (double?)null : Convert.ToDouble(get(k), CultureInfo.InvariantCulture);
                    var sent = get("sent") as Dictionary<string, object>;
                    return new PadInfo
                    {
                        File = (string)d["file"], Name = get("name") as string ?? "", Port = get("port") as string, Cap = get("cap") as string, X = number("x"), Y = number("y"), Asked = Equals(get("asked"), true),
                        Sent = sent == null ? null : sent.ToDictionary(p => int.Parse(p.Key, CultureInfo.InvariantCulture), p => (string)p.Value),
                    };
                }).ToList();
            }
            catch (Exception) { return new List<PadInfo>(); }
        }

        public static string ToJson(IEnumerable<PadInfo> list)
        {
            return new JavaScriptSerializer().Serialize(list.Select(p => new Dictionary<string, object>
            {
                { "file", p.File }, { "name", p.Name }, { "port", p.Port }, { "cap", p.Cap }, { "x", p.X }, { "y", p.Y }, { "asked", p.Asked },
                { "sent", p.Sent == null ? null : p.Sent.ToDictionary(s => s.Key.ToString(CultureInfo.InvariantCulture), s => s.Value) },
            }).ToArray());
        }

        // i번째 창이 저장할 포트. 확실하지 않으면 null이고, 그때는 사용자에게 물어야 한다.
        public static string KnownPort(IList<PadInfo> list, int i, IList<string> connected)
        {
            if (list[i].Port != null) return connected.Contains(list[i].Port) ? list[i].Port : null;
            return list.Count == 1 && connected.Count == 1 ? connected[0] : null;
        }

        // 포트 하나는 창 하나에만 속한다.
        public static void Assign(IList<PadInfo> list, int i, string port)
        {
            foreach (var p in list) if (p.Port == port) p.Port = null;
            list[i].Port = port;
        }

        public static string FreeName(IList<PadInfo> list)
        {
            int n = 1;
            while (list.Any(p => p.Name == "키패드 " + n)) n++;
            return "키패드 " + n;
        }
    }
}
