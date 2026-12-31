using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace Keypad.App
{
    // 키패드(1189:8890)에 데이터를 보낸다. Windows 기본 HID 드라이버만 쓴다. 규칙은 docs/protocol.md 참고.
    static class KeypadHid
    {
        // 자체 시험에서 가짜 전송으로 바꿔 끼운다.
        public static Action<List<byte[]>, string> Send = Write;
        public static Func<List<string>> Ports = Connected;

        sealed class Device
        {
            public string Path, Error, Port;
            public int UsagePage, Usage, OutputLength;
            // 쓰기용 인터페이스는 1번이고, 제조사 전용 usage page와 64바이트짜리 출력 보고서를 가진다.
            public bool IsWriter { get { return UsagePage == 0xFF00 && OutputLength >= 65; } }
        }

        // 쓸 수 있는 키패드가 꽂힌 USB 포트들. 키패드에 고유 번호가 없어 포트로 구분한다.
        static List<string> Connected() { return Find().Where(d => d.IsWriter).Select(d => d.Port).Distinct().ToList(); }

        // Ports가 비었을 때의 이유
        public static string WhyNone()
        {
            return Find().Count == 0 ? "키패드가 연결되어 있지 않습니다. USB 케이블을 확인해 주세요."
                : "키패드는 찾았지만 쓰기용 장치가 보이지 않습니다. 설정 창의 '연결 진단'을 확인해 주세요.";
        }

        static void Write(List<byte[]> packets, string port)
        {
            var d = Find().FirstOrDefault(x => x.IsWriter && x.Port == port);
            if (d == null) throw new IOException(WhyNone());
            using (var h = Open(d.Path, GENERIC_WRITE))
            {
                if (h.IsInvalid) throw Fail("키패드를 열지 못했습니다");
                foreach (var p in packets)
                {
                    // Windows는 첫 바이트를 보고서 번호로 검사한다. 이 장치의 번호는 3뿐이라 0으로 시작하는 준비 메시지는 보낼 수 없다.
                    if (p[0] != 3) continue;
                    var buffer = new byte[d.OutputLength];
                    Array.Copy(p, buffer, p.Length);
                    WriteOne(h, buffer);
                }
            }
        }

        static void WriteOne(SafeFileHandle h, byte[] buffer)
        {
            var t = Task.Run(() =>
            {
                uint n;
                if (!WriteFile(h, buffer, (uint)buffer.Length, out n, IntPtr.Zero)) throw Fail("키패드에 보내지 못했습니다");
                if (n != buffer.Length) throw new IOException("데이터가 일부만 전송됐습니다.");
            });
            bool done;
            try { done = t.Wait(3000); }
            catch (AggregateException e) { throw new IOException(e.InnerException.Message, e.InnerException); }
            if (done) return;
            CancelIoEx(h, IntPtr.Zero);
            try { t.Wait(1000); } catch (AggregateException) { }
            throw new IOException("키패드가 응답하지 않습니다. 케이블을 뺐다가 다시 꽂아 주세요.");
        }

        static IOException Fail(string what)
        {
            int code = Marshal.GetLastWin32Error();
            return new IOException($"{what}. {new Win32Exception(code).Message} (오류 {code})");
        }

        static SafeFileHandle Open(string path, uint access)
        {
            return CreateFile(path, access, 3 /* 읽기·쓰기 공유 */, IntPtr.Zero, 3 /* OPEN_EXISTING */, 0, IntPtr.Zero);
        }

        static List<Device> Find()
        {
            Guid guid; HidD_GetHidGuid(out guid);
            var list = new List<Device>();
            foreach (var path in Paths(guid).Where(p => p.IndexOf("vid_1189&pid_8890", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                var d = new Device { Path = path };
                list.Add(d);
                using (var h = Open(path, 0)) // 정보만 읽는다.
                {
                    if (h.IsInvalid) { d.Error = Fail("열지 못함").Message; continue; }
                    IntPtr data;
                    if (!HidD_GetPreparsedData(h, out data)) { d.Error = Fail("정보를 읽지 못함").Message; continue; }
                    try
                    {
                        var caps = new ushort[32]; // HIDP_CAPS
                        if (HidP_GetCaps(data, caps) != 0x00110000) { d.Error = "장치 정보를 해석하지 못함"; continue; }
                        d.Usage = caps[0]; d.UsagePage = caps[1]; d.OutputLength = caps[3];
                        if (d.IsWriter) d.Port = PortOf(path);
                    }
                    finally { HidD_FreePreparsedData(data); }
                }
            }
            return list;
        }

        // 장치가 꽂힌 자리. "PCIROOT(0)#PCI(1400)#USBROOT(0)#USB(3)"처럼 나오고, 다시 꽂아도 같은 포트면 같다.
        static string PortOf(string path)
        {
            string id = Text((byte[] b, ref uint n) => { uint t; return CM_Get_Device_Interface_Property(path, ref InstanceId, out t, b, ref n, 0); });
            uint node;
            if (id == null || CM_Locate_DevNode(out node, id, 0) != 0) return path;
            // HID 장치와 인터페이스를 지나 USB 장치까지 올라간다.
            for (int i = 0; i < 4 && !(id.StartsWith(@"USB\VID_", StringComparison.OrdinalIgnoreCase) && id.IndexOf("&MI_", StringComparison.OrdinalIgnoreCase) < 0); i++)
            {
                uint up; var name = new StringBuilder(201);
                if (CM_Get_Parent(out up, node, 0) != 0 || CM_Get_Device_ID(up, name, 200, 0) != 0) return path;
                node = up; id = name.ToString();
            }
            uint usb = node;
            return Text((byte[] b, ref uint n) => { uint t; return CM_Get_DevNode_Property(usb, ref LocationPaths, out t, b, ref n, 0); }) ?? id;
        }

        delegate int Getter(byte[] buffer, ref uint size);

        // 문자열 속성의 첫 값. 없으면 null
        static string Text(Getter get)
        {
            uint size = 0;
            if (get(null, ref size) != 0x1A || size < 4) return null; // CR_BUFFER_SMALL
            var buffer = new byte[size];
            if (get(buffer, ref size) != 0) return null;
            string s = Encoding.Unicode.GetString(buffer).Split('\0')[0];
            return s.Length == 0 ? null : s;
        }

        static IEnumerable<string> Paths(Guid guid)
        {
            // 목록을 읽는 사이에 장치가 늘면 크기가 모자랄 수 있어 다시 시도한다.
            for (int i = 0; i < 5; i++)
            {
                uint size;
                if (CM_Get_Device_Interface_List_Size(out size, ref guid, null, 0) != 0 || size < 2) break;
                var buffer = new char[size];
                int r = CM_Get_Device_Interface_List(ref guid, null, buffer, size, 0);
                if (r == 0) return new string(buffer).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries);
                if (r != 0x1A) break; // CR_BUFFER_SMALL
            }
            return new string[0];
        }

        // 아무것도 쓰지 않고 연결 상태만 확인한다.
        public static string Diagnose()
        {
            var b = new StringBuilder();
            b.AppendLine("Keypad Overlay " + typeof(KeypadHid).Assembly.GetName().Version.ToString(3) + ", " + Environment.OSVersion.VersionString + (Environment.Is64BitProcess ? ", 64비트" : ", 32비트"));
            var found = Find();
            b.AppendLine($"키패드(1189:8890) HID 장치: {found.Count}개");
            foreach (var d in found)
            {
                int at = d.Path.IndexOf("vid_", StringComparison.OrdinalIgnoreCase), end = d.Path.IndexOf('#', Math.Max(at, 0));
                b.Append("- ").Append(at >= 0 && end > at ? d.Path.Substring(at, end - at) : "이름 없음");
                b.AppendLine(d.Error != null ? ": " + d.Error : $": usage {d.UsagePage:X4}/{d.Usage:X4}, 출력 {d.OutputLength}바이트{(d.IsWriter ? "  ← 쓰기용" : "")}");
            }
            foreach (var d in found.Where(x => x.IsWriter)) b.AppendLine("- 포트: " + d.Port);
            var w = found.FirstOrDefault(d => d.IsWriter);
            if (found.Count == 0) b.AppendLine("결과: 키패드를 찾지 못했습니다. 케이블과 제품 번호를 확인해 주세요.");
            else if (w == null) b.AppendLine("결과: 쓰기용 장치가 보이지 않아 저장할 수 없습니다. 화면 표시와 편집은 쓸 수 있습니다.");
            else using (var h = Open(w.Path, GENERIC_WRITE)) b.AppendLine(h.IsInvalid ? "결과: " + Fail("쓰기용으로 열지 못했습니다").Message : "결과: 저장할 준비가 됐습니다.");
            return b.ToString();
        }

        [StructLayout(LayoutKind.Sequential)] struct PropertyKey { public Guid Group; public uint Id; }
        static PropertyKey InstanceId = new PropertyKey { Group = new Guid("78c34fc8-104a-4aca-9ea4-524d52996e57"), Id = 256 };
        static PropertyKey LocationPaths = new PropertyKey { Group = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Id = 37 };

        const uint GENERIC_WRITE = 0x40000000;
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
        [DllImport("hid.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr data);
        [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_FreePreparsedData(IntPtr data);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data, [Out] ushort[] caps);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_Interface_List_SizeW")] static extern int CM_Get_Device_Interface_List_Size(out uint size, ref Guid guid, string id, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_Interface_ListW")] static extern int CM_Get_Device_Interface_List(ref Guid guid, string id, [Out] char[] buffer, uint size, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_Interface_PropertyW")] static extern int CM_Get_Device_Interface_Property(string path, ref PropertyKey key, out uint type, [Out] byte[] buffer, ref uint size, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Locate_DevNodeW")] static extern int CM_Locate_DevNode(out uint node, string id, uint flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_Parent(out uint parent, uint node, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_IDW")] static extern int CM_Get_Device_ID(uint node, StringBuilder buffer, uint length, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_DevNode_PropertyW")] static extern int CM_Get_DevNode_Property(uint node, ref PropertyKey key, out uint type, [Out] byte[] buffer, ref uint size, uint flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "CreateFileW")] static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security, uint mode, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteFile(SafeFileHandle h, byte[] buffer, uint size, out uint written, IntPtr overlapped);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool CancelIoEx(SafeFileHandle h, IntPtr overlapped);
    }
}
