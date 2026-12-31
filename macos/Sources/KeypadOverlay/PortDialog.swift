import AppKit
import KeypadCore

// 어느 키패드인지 정하는 창. 뺐다가 다시 꽂은 키패드를 찾는다. 취소하면 nil을 돌려준다.
final class PortDialog {
  private let alert = NSAlert(), intro: String
  private var before = connectedPads(), found: UInt32?

  init(name: String, owner: @escaping (UInt32) -> String?) {
    self.owner = owner
    let who = name.isEmpty ? "이 창" : "'\(name)'"
    alert.messageText = "\(who)의 키패드를 뺐다가 다시 꽂아 주세요"
    intro = "키패드에 고유 번호가 없어서 꽂힌 USB 포트로 구분합니다. 다시 꽂으면 자동으로 넘어갑니다. 키패드 하나만 꽂혀 있으면 아래 버튼을 눌러도 됩니다."
    alert.addButton(withTitle: "지금 꽂힌 키패드입니다"); alert.addButton(withTitle: "취소").keyEquivalent = "\u{1b}"
    show(before)
  }
  private let owner: (UInt32) -> String?

  func run() -> UInt32? {
    let t = Timer(timeInterval: 0.3, repeats: true) { [self] _ in poll() }
    RunLoop.main.add(t, forMode: .common); defer { t.invalidate() }
    NSApp.activate(ignoringOtherApps: true)
    switch alert.runModal() {
    case .OK: return found
    case .alertFirstButtonReturn: let now = connectedPads(); return now.count == 1 ? now[0].port : nil
    default: return nil
    }
  }

  private func poll() {
    let now = connectedPads(), new = now.added(since: before)
    guard now != before else { return }
    before = now
    if new.count == 1, found == nil { found = new[0].port; NSApp.stopModal(withCode: .OK) } else { show(now, tooMany: new.count > 1) }
  }

  private func show(_ now: [USBPad], tooMany: Bool = false) {
    var t = intro + "\n\n지금 꽂힌 키패드: \(now.count)개"
    if tooMany { t += "\n여러 개가 한꺼번에 꽂혔습니다. 하나만 뺐다가 다시 꽂아 주세요." }
    if now.count == 1, let o = owner(now[0].port) { t += "\n이 포트는 지금 '\(o)' 창에 지정되어 있습니다. 계속하면 이 창으로 바뀝니다." }
    alert.informativeText = t; alert.buttons[0].isEnabled = now.count == 1; alert.layout()
  }
}
