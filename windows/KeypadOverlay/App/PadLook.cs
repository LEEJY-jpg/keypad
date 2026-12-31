namespace Keypad.App
{
    // 키캡 색에 따른 배열 창의 색. macOS 앱의 PadLook과 같다. 판은 어느 쪽이나 어두워서 노브 아래의 흰 글자를 같은 방식으로 읽을 수 있다.
    sealed class PadLook
    {
        public int Plate, Edge, Side, Top, Text, Sub, Ring, Tick, Face, Dot;
        public double Faded; // 편집하는 동안에만 보이는 단축키의 진하기

        public const int OnPlate = 0xD5D7DA, PlateDot = 0xFF9F2E, Send = 0xC25400;
        public static readonly PadLook Black = new PadLook
        {
            Plate = 0x26282B, Edge = 0x55595E, Side = 0x0E0F10, Top = 0x414549, Text = 0xFFFFFF, Sub = 0xD0D0D0,
            Ring = 0x0E0F10, Tick = 0x777C82, Face = 0x4A4E53, Dot = 0xFF9F2E, Faded = 0.4,
        };
        public static readonly PadLook White = new PadLook
        {
            Plate = 0x34373B, Edge = 0x6B7076, Side = 0xC4C2BC, Top = 0xF6F5F1, Text = 0x222222, Sub = 0x4A4A4A,
            Ring = 0xA9ADB2, Tick = 0x6F7378, Face = 0xDADCDF, Dot = 0xC25400, Faded = 0.55,
        };
    }
}
