import AppKit
import KeypadCore

// 키패드의 키를 차례로 눌러 배열을 채우는 말풍선. 들어온 값은 배열 창에 바로 보이고, 저장을 눌러야 파일에 남는다.
// 키패드에 저장된 단축키가 그대로 들어오므로 버튼은 마우스로만 누르고, 저장할 수 없는 Esc만 취소로 쓴다.
final class Fill: NSObject {
  private(set) var session: FillSession
  unowned let owner: PadWindow
  private let popover = NSPopover(), wasEditing: Bool, name: String
  private let step = NSTextField(labelWithString: ""), what = NSTextField(labelWithString: ""), note = NSTextField(wrappingLabelWithString: "")
  private var back = NSButton(), skip = NSButton(), cancel = NSButton(), same = NSButton(), save = NSButton()
  private var pending: String?, message = ""
  var window: NSWindow? { popover.contentViewController?.view.window }

  init(_ w: PadWindow, name: String, wasEditing: Bool) {
    owner = w; self.name = name; self.wasEditing = wasEditing; session = FillSession(w.pad.layout_)
    super.init()
    let box = NSView(frame: NSRect(x: 0, y: 0, width: 320, height: 148))
    func put(_ v: NSView, _ x: CGFloat, _ y: CGFloat, _ w: CGFloat, _ h: CGFloat) { v.frame = NSRect(x: x, y: y, width: w, height: h); box.addSubview(v) }
    func button(_ t: String, _ s: Selector) -> NSButton { let b = NSButton(title: t, target: self, action: s); b.refusesFirstResponder = true; return b }
    step.font = .systemFont(ofSize: 11); step.textColor = .secondaryLabelColor; put(step, 14, 122, 292, 15)
    what.font = .boldSystemFont(ofSize: 14); what.lineBreakMode = .byTruncatingTail; put(what, 14, 98, 292, 20)
    note.font = .systemFont(ofSize: 11); put(note, 14, 44, 292, 48)
    back = button("이전", #selector(goBack)); skip = button("건너뛰기", #selector(goNext)); cancel = button("취소", #selector(stop))
    same = button("이 칸도 같음", #selector(useSame)); save = button("저장", #selector(done))
    save.bezelColor = .controlAccentColor
    put(cancel, 8, 8, 58, 28); put(back, 66, 8, 58, 28); put(same, 124, 8, 102, 28); put(skip, 226, 8, 88, 28); put(save, 226, 8, 88, 28)
    let c = NSViewController(); c.view = box
    popover.contentViewController = c; popover.contentSize = box.frame.size; popover.behavior = .applicationDefined; popover.animates = false
  }

  func show() {
    refresh()
    popover.show(relativeTo: owner.pad.bounds, of: owner.pad, preferredEdge: .minY)
    owner.win.makeKey()
  }

  // 들어온 키. nil이면 표에 없는 키
  func got(_ c: String?) {
    guard session.current != nil else { return }
    pending = nil
    switch session.press(c) {
    case .filled: owner.app.quiet(c); message = ""
    case .same(let j): owner.app.quiet(c); pending = c; message = "\(c!)은(는) '\(owner.pad.layout_.place(j))'에 이미 넣었습니다. 이 칸도 같으면 '이 칸도 같음'을 누르세요."
    case .unknown: message = "이 앱이 저장할 수 없는 키가 들어왔습니다. 다시 누르거나 건너뛰세요."
    }
    refresh()
  }
  func go(_ i: Int) { session.go(i); clear() }

  private func clear() { pending = nil; message = ""; refresh() }
  @objc private func goBack() { session.back(); clear() }
  @objc private func goNext() { session.skip(); clear() }
  @objc private func useSame() { if let c = pending { _ = session.press(c, force: true); clear() } }
  @objc private func stop() { finish(save: false) }
  @objc private func done() { finish(save: true) }

  private func refresh() {
    let pad = owner.pad, l = session.layout
    pad.layout_ = l; pad.selected = session.current
    let n = session.order.count, end = session.current == nil, left = session.skipped.count
    if let i = session.current {
      step.stringValue = name + "\(session.step + 1) / \(n)"; what.stringValue = l.place(i) + (i < Grid.maxKeys ? "를 누르세요" : "")
      note.stringValue = message.isEmpty ? (i < Grid.maxKeys || (i - Grid.maxKeys) % 3 == 1 ? "키패드에서 한 번 누르세요." : "노브를 한 칸만 돌리세요.") + " 비어 있거나 아무 반응이 없으면 건너뛰세요." : message
    } else {
      step.stringValue = name + "모두 끝났습니다"; what.stringValue = left == n ? "채운 칸이 없습니다" : "\(n - left)칸을 채웠습니다"
      let bare = session.got.keys.contains { l[$0].label.isEmpty }
      note.stringValue = (left > 0 ? "건너뛴 \(left)칸은 그대로 둡니다. " : "") + (bare ? "설명이 없는 칸은 저장한 뒤 클릭해서 적을 수 있습니다." : "배열 창을 보고 맞으면 저장하세요.")
    }
    note.textColor = message.isEmpty ? .labelColor : .systemOrange
    back.isEnabled = session.step > 0; same.isHidden = pending == nil; skip.isHidden = end; save.isHidden = !end; save.isEnabled = left < n
    pad.needsDisplay = true
  }

  // Esc는 키패드의 키에서도 들어올 수 있어, 채운 칸이 있으면 버리기 전에 묻는다. 버리기는 키로 눌리지 않게 마우스로만 고른다.
  func escape() {
    guard owner.app.fill === self, NSApp.modalWindow == nil else { return }
    let n = session.got.count
    if n > 0 {
      let a = NSAlert(); a.messageText = "채운 \(n)칸을 버릴까요?"
      a.informativeText = "Esc가 들어왔습니다. 키패드의 키에서 나온 것이면 계속 채우고 그 칸은 건너뛰세요."
      a.addButton(withTitle: "계속 채우기"); a.addButton(withTitle: "버리기")
      NSApp.activate(ignoringOtherApps: true)
      guard a.runModal() == .alertSecondButtonReturn else { owner.win.makeKey(); return }
    }
    finish(save: false)
  }

  func finish(save: Bool) {
    guard owner.app.fill === self else { return }
    owner.app.fill = nil; popover.close(); owner.pad.selected = nil
    owner.filled(save ? session : nil, old: session.old, keepEditing: save || wasEditing)
  }
}
