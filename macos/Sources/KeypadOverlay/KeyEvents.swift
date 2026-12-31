import AppKit
import KeypadCore

private let symbolByKeyCode = Dictionary(uniqueKeysWithValues: keyTable.map { ($0.macKey, $0.symbol) })

// 눌린 키를 "⌃⌥S" 같은 화면 표시로 바꾼다.
func combo(_ e: NSEvent) -> String? {
  guard let k = symbolByKeyCode[e.keyCode] else { return nil }
  let f = e.modifierFlags
  return (f.contains(.control) ? "⌃" : "") + (f.contains(.option) ? "⌥" : "") + (f.contains(.shift) ? "⇧" : "") + (f.contains(.command) ? "⌘" : "") + k
}

func mediaName(_ e: NSEvent) -> String? {
  guard e.type == .systemDefined, e.subtype.rawValue == 8, (e.data1 >> 8) & 0xFF == 0x0A else { return nil }
  let k = (e.data1 >> 16) & 0xFFFF
  return mediaTable.first { $0.macKeys.contains(k) }?.symbol
}
