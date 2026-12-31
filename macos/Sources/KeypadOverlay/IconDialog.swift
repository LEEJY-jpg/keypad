import AppKit
import KeypadCore

private final class Page: NSView { override var isFlipped: Bool { true } }

// 아이콘을 고르는 창. 누르면 바로 정해진다. Cell.icon에 넣을 값을 돌려주고, 취소하면 nil을 돌려준다.
final class IconDialog: NSObject, NSSearchFieldDelegate {
  private static let picked = NSApplication.ModalResponse(rawValue: 2000)
  private let alert = NSAlert(), cell: Cell, search = NSSearchField(), letters = NSTextField(), scroll = NSScrollView()
  private var result = ""

  init(_ c: Cell) {
    cell = c; super.init()
    alert.messageText = "아이콘 고르기"
    alert.informativeText = "'자동으로'를 고르면 설명에 맞춰 따라 바뀝니다."
    alert.addButton(withTitle: "글자로 쓰기"); alert.addButton(withTitle: "취소").keyEquivalent = "\u{1b}"
    let box = NSView(frame: NSRect(x: 0, y: 0, width: 372, height: 344))
    func put(_ v: NSView, _ x: CGFloat, _ y: CGFloat, _ w: CGFloat, _ h: CGFloat) { v.frame = NSRect(x: x, y: y, width: w, height: h); box.addSubview(v) }
    search.placeholderString = "찾기: 저장, copy"; search.delegate = self; put(search, 0, 316, 200, 26)
    let auto = NSButton(title: "자동으로", target: self, action: #selector(useAuto)), none = NSButton(title: "없음", target: self, action: #selector(useNone))
    put(auto, 204, 314, 92, 28); put(none, 296, 314, 76, 28)
    scroll.hasVerticalScroller = true; scroll.drawsBackground = false; scroll.borderType = .lineBorder; put(scroll, 0, 40, 372, 268)
    put(NSTextField(labelWithString: "이모지나 글자 (\(Icon.maxText)자까지)"), 0, 7, 170, 18)
    letters.placeholderString = "🚀, PR"; letters.delegate = self; put(letters, 174, 4, 90, 24)
    if case .text(let s)? = Icon.of(c) { letters.stringValue = s }
    alert.accessoryView = box; alert.window.initialFirstResponder = search
    fill(); update()
  }

  func run() -> String? {
    switch alert.runModal() {
    case Self.picked: return result
    case .alertFirstButtonReturn: return typed.isEmpty ? nil : "text:" + typed
    default: return nil
    }
  }

  private var typed: String { letters.stringValue.trimmingCharacters(in: .whitespacesAndNewlines) }
  private func update() { alert.buttons[0].isEnabled = !typed.isEmpty }

  func controlTextDidChange(_ n: Notification) {
    if n.object as? NSTextField === search { fill(); return }
    if letters.stringValue.count > Icon.maxText, (letters.currentEditor() as? NSTextView)?.hasMarkedText() != true { letters.stringValue = String(letters.stringValue.prefix(Icon.maxText)) }
    update()
  }

  private func done(_ s: String) { result = s; NSApp.stopModal(withCode: Self.picked) }
  @objc private func useAuto() { done("") }
  @objc private func useNone() { done("none") }
  @objc private func choose(_ b: NSButton) { done(iconTable[b.tag].name) }

  private func fill() {
    let q = search.stringValue.trimmingCharacters(in: .whitespaces)
    var groups: [(String, [IconDef])] = []
    if q.isEmpty {
      var auto = cell; auto.icon = ""
      groups.append(("추천", Array(Icon.suggest(auto).prefix(9))))
      for d in iconTable { if groups.last?.0 != d.category { groups.append((d.category, [])) }; groups[groups.count - 1].1.append(d) }
    } else { groups.append(("찾은 아이콘", Icon.search(q))) }
    let page = Page(), size: CGFloat = 38, columns = 9
    var y: CGFloat = 6
    for (t, icons) in groups where !(icons.isEmpty && q.isEmpty) {
      let l = NSTextField(labelWithString: icons.isEmpty ? "맞는 아이콘이 없습니다. 아래에 글자로 적을 수 있습니다." : t)
      l.font = .systemFont(ofSize: 11); l.textColor = .secondaryLabelColor; l.frame = NSRect(x: 8, y: y, width: 340, height: 16); page.addSubview(l); y += 18
      for (n, d) in icons.enumerated() {
        let b = NSButton(image: symbolImage(d.symbol, 16) ?? NSImage(), target: self, action: #selector(choose(_:)))
        b.frame = NSRect(x: 6 + CGFloat(n % columns) * size, y: y + CGFloat(n / columns) * size, width: size - 2, height: size - 2)
        b.isBordered = false; b.tag = iconTable.firstIndex(of: d)!; b.toolTip = d.title; b.setAccessibilityLabel(d.title)
        if d.name == cell.icon { b.wantsLayer = true; b.layer?.cornerRadius = 6; b.layer?.backgroundColor = NSColor.controlAccentColor.withAlphaComponent(0.35).cgColor }
        page.addSubview(b)
      }
      y += CGFloat((icons.count + columns - 1) / columns) * size + 6
    }
    page.frame = NSRect(x: 0, y: 0, width: 352, height: max(y, 262)); scroll.documentView = page
    page.scroll(.zero)
  }
}
