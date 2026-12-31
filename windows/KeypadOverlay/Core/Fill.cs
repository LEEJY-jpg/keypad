using System.Collections.Generic;
using System.Linq;

namespace Keypad.Core
{
    public enum FillResult { Filled, Same, Unknown }

    // 키를 차례로 눌러 배열을 채우는 동안의 상태. 키패드에서 값을 읽어 올 수 없어서 쓴다.
    public sealed class FillSession
    {
        public readonly PadLayout Old;
        public readonly int[] Order;
        public readonly Dictionary<int, string> Got = new Dictionary<int, string>(); // 칸마다 들어온 단축키
        public int Step { get; private set; }                                        // Order에서 지금 누를 차례. 끝나면 Order.Length

        public FillSession(PadLayout l) { Old = l.Clone(); Order = l.Visible.ToArray(); }

        public int Current { get { return Step < Order.Length ? Order[Step] : -1; } } // 끝났으면 -1
        public int Skipped { get { return Order.Count(i => !Got.ContainsKey(i)); } }

        // 다른 칸(other)에 이미 넣은 값이면 넣지 않고 알린다. 노브를 여러 칸 돌리면 같은 입력이 이어서 들어오기 때문이다.
        public FillResult Press(string name, out int other, bool force = false)
        {
            other = -1;
            var s = Shortcut.Parse(name);
            if (Current < 0 || s == null) return FillResult.Unknown;
            if (!force)
            {
                foreach (int j in Order) { string g; if (j != Current && Got.TryGetValue(j, out g) && g == s.Name) { other = j; return FillResult.Same; } }
            }
            Got[Current] = s.Name; Step++;
            return FillResult.Filled;
        }

        public void Skip() { if (Current >= 0) { Got.Remove(Current); Step++; } }
        public void Back() { if (Step > 0) Step--; }
        public void Go(int i) { for (int n = 0; n < Order.Length; n++) if (Order[n] == i) Step = n; }

        // 지금까지 채운 배열. 단축키가 전과 같으면 설명, 아이콘, 색을 그대로 두고, 다른 칸에 있던 단축키면 그 칸의 것을 가져온다.
        public PadLayout Layout
        {
            get
            {
                var l = Old.Clone();
                foreach (var g in Got)
                {
                    if (Old.Neutral(g.Key) == g.Value) continue;
                    var from = Order.Where(j => Old.Neutral(j) == g.Value).ToArray();
                    l.Cells[g.Key] = from.Length > 0 ? Old.Cells[from[0]] : new Cell(g.Value, CommonLabel(g.Value));
                }
                return l;
            }
        }

        // 키패드에 저장된 것으로 기록할 값
        public Dictionary<int, string> Sent { get { return Got.ToDictionary(g => Old.DeviceId(g.Key), g => g.Value); } }

        // 어느 앱에서나 뜻이 거의 같은 단축키의 설명. 모르면 빈칸
        public static string CommonLabel(string name)
        {
            var media = KeyTable.Media.FirstOrDefault(m => m.Name == name);
            string label;
            return media != null ? media.Title : CommonLabels.TryGetValue(name, out label) ? label : "";
        }

        public static readonly Dictionary<string, string> CommonLabels = new Dictionary<string, string>
        {
            { "ctrl+c", "복사" }, { "ctrl+v", "붙여넣기" }, { "ctrl+x", "오려두기" }, { "ctrl+a", "전체 선택" }, { "ctrl+z", "실행 취소" }, { "ctrl+y", "다시 실행" }, { "ctrl+shift+z", "다시 실행" },
            { "ctrl+s", "저장" }, { "ctrl+o", "열기" }, { "ctrl+n", "새로 만들기" }, { "ctrl+p", "인쇄" }, { "ctrl+f", "찾기" }, { "ctrl+w", "창 닫기" }, { "ctrl+t", "새 탭" },
            { "ctrl+num_plus", "확대" }, { "ctrl+equal", "확대" }, { "ctrl+shift+equal", "확대" }, { "ctrl+num_minus", "축소" }, { "ctrl+minus", "축소" }, { "ctrl+num_0", "원래 크기" }, { "ctrl+0", "원래 크기" },
            { "shift+cmd+s", "화면 캡처" },
        };
    }
}
