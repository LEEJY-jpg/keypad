import AppKit
import KeypadCore

// 칸 하나를 고치는 창
final class EditDialog: NSObject, NSTextFieldDelegate {
  private let alert = NSAlert(), old: Cell
  private let note: NSTextField, recorder: RecorderField, media = NSPopUpButton(frame: .zero, pullsDown: true)
  private let iconButton = NSButton(title: "", target: nil, action: nil), colors = NSPopUpButton()
  private let write = NSButton(checkboxWithTitle: "키패드에도 저장 (실제 단축키 변경)", target: nil, action: nil)
  private var untouched: String, icon: String
  var writesToPad: Bool { write.state == .on }

  init(place: String, _ c: Cell, isKey: Bool) {
    old = c; note = NSTextField(string: c.label); recorder = RecorderField(string: c.shortcut); untouched = c.label; icon = c.icon
    super.init()
    alert.messageText = place + " 수정"
    alert.informativeText = "단축키 칸을 선택하고 키를 누르면 입력됩니다. 아래를 체크하지 않으면 창의 표시만 바뀝니다."
    alert.addButton(withTitle: "저장"); alert.addButton(withTitle: "취소").keyEquivalent = "\u{1b}"
    let extra: CGFloat = isKey ? 32 : 0, box = NSView(frame: NSRect(x: 0, y: 0, width: 260, height: 156 + extra))
    func row(_ t: String, _ v: NSView, _ y: CGFloat, button: Bool = false) {
      let l = NSTextField(labelWithString: t); l.frame = NSRect(x: 0, y: y + 3, width: 52, height: 18); box.addSubview(l)
      v.frame = button ? NSRect(x: 51, y: y - 1, width: 212, height: 26) : NSRect(x: 54, y: y, width: 206, height: 24); box.addSubview(v)
    }
    row("설명", note, 126 + extra); row("아이콘", iconButton, 94 + extra, button: true)
    row("단축키", recorder, 62); row("", media, 30, button: true)
    write.frame = NSRect(x: 0, y: 0, width: 260, height: 20); box.addSubview(write)

    media.addItem(withTitle: "볼륨·미디어·확대/축소 고르기")
    for m in mediaTable { media.addItem(withTitle: m.title); media.lastItem!.representedObject = Cell(m.symbol, m.title) }
    media.menu!.addItem(.separator())
    for z in zoomKnob { media.addItem(withTitle: z.label); media.lastItem!.representedObject = z }
    media.target = self; media.action = #selector(pickMedia)

    if isKey {
      row("묶음 색", colors, 94, button: true)
      colors.addItem(withTitle: "자동"); colors.lastItem!.representedObject = ""
      colors.addItem(withTitle: "없음"); colors.lastItem!.representedObject = "none"
      for k in CellColor.allCases {
        colors.addItem(withTitle: k.title); colors.lastItem!.representedObject = k.rawValue
        colors.lastItem!.image = NSImage(size: NSSize(width: 14, height: 14), flipped: false) { k.color.setFill(); NSBezierPath(ovalIn: $0.insetBy(dx: 1, dy: 1)).fill(); return true }
      }
      colors.selectItem(at: max(0, colors.itemArray.firstIndex { $0.representedObject as? String == c.color } ?? 0))
      colors.toolTip = "자동이면 같은 단어로 시작하는 키끼리 같은 색을 씁니다."
    }
    recorder.placeholderString = "여기서 단축키를 누르세요"; note.delegate = self
    iconButton.bezelStyle = .rounded; iconButton.imagePosition = .imageLeading; iconButton.imageHugsTitle = true; iconButton.target = self; iconButton.action = #selector(pickIcon)
    alert.accessoryView = box; alert.window.initialFirstResponder = note
    refresh()
  }

  var cell: Cell { Cell(recorder.stringValue, note.stringValue, icon: icon, color: colors.selectedItem?.representedObject as? String ?? old.color) }

  // 취소하면 nil을 돌려준다.
  func run() -> Cell? { NSApp.activate(ignoringOtherApps: true); return alert.runModal() == .alertFirstButtonReturn ? cell : nil }

  func controlTextDidChange(_ n: Notification) { refresh() }

  private func refresh() {
    let now = Icon.of(cell), auto = icon.isEmpty ? "자동: " : ""
    iconButton.image = nil
    switch now {
    case .symbol(let d): iconButton.title = auto + d.title; iconButton.image = symbolImage(d.symbol, 13)
    case .text(let s): iconButton.title = "글자: " + s
    case nil: iconButton.title = auto + "없음"
    }
  }

  @objc private func pickMedia() {
    guard let v = media.selectedItem?.representedObject as? Cell else { return }
    recorder.abortEditing(); recorder.stringValue = v.shortcut
    // 설명을 아직 고치지 않았으면 새 기능 이름으로 채움
    if note.stringValue == untouched { note.abortEditing(); note.stringValue = v.label; untouched = v.label }
    refresh()
  }

  @objc private func pickIcon() {
    note.abortEditing(); recorder.abortEditing()
    if let i = IconDialog(cell).run() { icon = i; refresh() }
  }
}

extension CellColor { var color: NSColor { NSColor(srgbRed: CGFloat(rgb >> 16) / 255, green: CGFloat(rgb >> 8 & 255) / 255, blue: CGFloat(rgb & 255) / 255, alpha: 1) } }
