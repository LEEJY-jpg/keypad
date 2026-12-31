import AppKit

// 키캡 색에 따른 배열 창의 색. 판은 어느 쪽이나 어두워서 노브 아래의 흰 글자를 같은 방식으로 읽을 수 있다.
struct PadLook {
  let plate, edge, side, top, text, sub, ring, tick, face, dot: NSColor
  let faded: CGFloat  // 편집하는 동안에만 보이는 단축키의 진하기

  static let black = PadLook(plate: hex(0x26282B), edge: hex(0x55595E), side: hex(0x0E0F10), top: hex(0x414549), text: .white, sub: hex(0xD0D0D0),
                             ring: hex(0x0E0F10), tick: hex(0x777C82), face: hex(0x4A4E53), dot: hex(0xFF9F2E), faded: 0.4)
  static let white = PadLook(plate: hex(0x34373B), edge: hex(0x6B7076), side: hex(0xC4C2BC), top: hex(0xF6F5F1), text: hex(0x222222), sub: hex(0x4A4A4A),
                             ring: hex(0xA9ADB2), tick: hex(0x6F7378), face: hex(0xDADCDF), dot: hex(0xC25400), faded: 0.55)
  static let onPlate = hex(0xD5D7DA), plateDot = hex(0xFF9F2E), send = hex(0xC25400)

  private static func hex(_ v: Int) -> NSColor {
    NSColor(srgbRed: CGFloat(v >> 16 & 255) / 255, green: CGFloat(v >> 8 & 255) / 255, blue: CGFloat(v & 255) / 255, alpha: 1)
  }
}
