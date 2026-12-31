import AppKit
import KeypadCore

// 누른 단축키를 글자로 기록하는 입력 칸
final class RecorderField: NSTextField {
  var changed: (() -> Void)?
  var chain = false  // 켜면 누른 키를 바꾸지 않고 뒤에 붙인다.
  // true면 이 칸이 키 입력을 처리한 것
  func record(_ e: NSEvent) -> Bool {
    let plain = e.modifierFlags.intersection([.control, .option, .command]).isEmpty
    if plain && [36, 48, 53, 76].contains(e.keyCode) { return false }  // Enter, Tab, Esc는 편집창 조작용
    let now = Shortcut(display: stringValue)?.strokes ?? []
    if plain && e.keyCode == 51 { set(chain ? Shortcut(strokes: now.dropLast())?.display ?? "" : ""); return true }
    if chain && e.isARepeat { return true }
    guard let c = combo(e) else { NSSound.beep(); return true }
    if !chain { set(c) } else if let s = Shortcut(display: c), let l = Shortcut(strokes: now + [s]) { set(l.display) } else { NSSound.beep() }
    return true
  }
  private func set(_ s: String) { stringValue = s; currentEditor()?.string = s; currentEditor()?.selectAll(nil); changed?() }
}
