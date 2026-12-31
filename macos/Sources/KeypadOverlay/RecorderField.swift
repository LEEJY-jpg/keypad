import AppKit

// 누른 단축키를 글자로 기록하는 입력 칸
final class RecorderField: NSTextField {
  var changed: (() -> Void)?
  // true면 이 칸이 키 입력을 처리한 것
  func record(_ e: NSEvent) -> Bool {
    let plain = e.modifierFlags.intersection([.control, .option, .command]).isEmpty
    if plain && [36, 48, 53, 76].contains(e.keyCode) { return false }  // Enter, Tab, Esc는 편집창 조작용
    if plain && e.keyCode == 51 { set(""); return true }
    if let c = combo(e) { set(c) } else { NSSound.beep() }
    return true
  }
  private func set(_ s: String) { stringValue = s; currentEditor()?.string = s; currentEditor()?.selectAll(nil); changed?() }
}
