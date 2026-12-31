import AppKit
import KeypadCore

// 칸 하나를 고치는 말풍선. 고치는 내용은 배열 창에 바로 보이고, 닫을 때 파일에 저장한다.
final class Editor: NSObject, NSTextFieldDelegate {
  let index: Int
  private unowned let owner: PadWindow
  private let popover = NSPopover(), old: Cell
  private let note: NSTextField, recorder: RecorderField, media = NSPopUpButton(frame: .zero, pullsDown: true)
  private let iconButton = NSButton(title: "", target: nil, action: nil), status = NSTextField(labelWithString: "")
  private let chain = NSButton(checkboxWithTitle: "여러 키 이어서 입력 (\(Shortcut.maxStrokes)개까지)", target: nil, action: nil)
  private let showBox = NSButton(checkboxWithTitle: "이 키에 단축키 표시", target: nil, action: nil)
  private var swatches: [NSButton] = [], shows: Bool?
  // 키에서 덜 쓰는 항목은 접어 둔다. 펼치면 앱을 끌 때까지 다음 편집창도 펼쳐서 연다.
  private static var opened = false
  private var more = Editor.opened
  private let moreButton = NSButton(title: "", target: nil, action: nil), box = NSView()
  private var upper: [(view: NSView, y: CGFloat)] = [], folded: [NSView] = [], height: CGFloat = 240
  private var untouched: String, icon: String, color: String
  private static let colors = ["", "none"] + CellColor.allCases.map(\.rawValue)

  var window: NSWindow? { popover.contentViewController?.view.window }
  private var pad: Pad { owner.pad }
  private var cell: Cell { Cell(recorder.stringValue, note.stringValue, icon: icon, color: color, shows: shows) }

  init(_ w: PadWindow, _ i: Int, place: String) {
    owner = w; index = i; old = w.pad.layout_[i]
    note = NSTextField(string: old.label); recorder = RecorderField(string: old.shortcut); untouched = old.label; icon = old.icon; color = old.color; shows = old.shows
    super.init()
    let isKey = i < Grid.maxKeys, up: CGFloat = isKey ? 3 : 0
    func put(_ v: NSView, _ x: CGFloat, _ y: CGFloat, _ w: CGFloat, _ h: CGFloat) { v.frame = NSRect(x: x, y: y, width: w, height: h); box.addSubview(v) }
    func row(_ t: String, _ v: NSView, _ y: CGFloat, button: Bool = false) {
      if !t.isEmpty { put(NSTextField(labelWithString: t), 14, y + 3, 54, 18) }
      if button { put(v, 67, y - 1, 214, 26) } else { put(v, 70, y, 208, 24) }
    }
    let title = NSTextField(labelWithString: place); title.font = .boldSystemFont(ofSize: 13); put(title, 14, 210 + up, 264, 18)
    row("설명", note, 178 + up); row("아이콘", iconButton, 146 + up, button: true)
    row("단축키", recorder, 114 + up); row("", media, isKey ? 85 : 57, button: true)
    if isKey {
      moreButton.isBordered = false; moreButton.imagePosition = .imageLeading; moreButton.imageHugsTitle = true; moreButton.alignment = .left
      moreButton.contentTintColor = .secondaryLabelColor; moreButton.target = self; moreButton.action = #selector(toggleMore); put(moreButton, 70, 61, 208, 20)
      upper = box.subviews.map { ($0, $0.frame.minY) }; height += up
    }
    let kept = box.subviews.count
    put(chain, 70, isKey ? 82 : 89, 210, 20)
    if isKey {
      row("묶음 색", NSView(), 105); put(showBox, 70, 60, 210, 20)
      showBox.state = pad.shows(old) ? .on : .off; showBox.target = self; showBox.action = #selector(toggleShow); showBox.toolTip = "이 키에만 적용합니다. 설명이 없는 키에는 단축키가 계속 보입니다."
      for (n, c) in Self.colors.enumerated() {
        let b = NSButton(image: NSImage(), target: self, action: #selector(pickColor(_:)))
        b.isBordered = false; b.tag = n; b.toolTip = c.isEmpty ? "자동: 같은 단어로 시작하는 키끼리 같은 색" : CellColor(rawValue: c)?.title ?? "없음"; b.setAccessibilityLabel(b.toolTip)
        put(b, 68 + CGFloat(n) * 26.5, 104, 26, 26); swatches.append(b)
      }
      folded = Array(box.subviews[kept...])
      // 이미 쓰고 있는 항목은 숨기지 않는다.
      if !old.color.isEmpty || old.shows != nil || (Shortcut(display: old.shortcut)?.strokes.count ?? 0) > 1 { more = true }
    }
    status.font = .systemFont(ofSize: 11); status.lineBreakMode = .byTruncatingTail; put(status, 14, 40, 264, 15)
    let cancel = NSButton(title: "취소", target: self, action: #selector(cancelEdit)), ok = NSButton(title: "완료", target: self, action: #selector(done))
    ok.keyEquivalent = "\r"; put(cancel, 128, 7, 76, 28); put(ok, 204, 7, 78, 28)

    media.addItem(withTitle: "볼륨·미디어·확대/축소 고르기")
    for m in mediaTable { media.addItem(withTitle: m.title); media.lastItem!.representedObject = Cell(m.symbol, m.title) }
    media.menu!.addItem(.separator())
    for z in zoomKnob { media.addItem(withTitle: z.label); media.lastItem!.representedObject = z }
    media.target = self; media.action = #selector(pickMedia)
    recorder.chain = (Shortcut(display: old.shortcut)?.strokes.count ?? 0) > 1; chain.state = recorder.chain ? .on : .off
    chain.target = self; chain.action = #selector(toggleChain); chain.toolTip = "숫자나 글자를 차례로 누르면 뒤에 붙습니다. 지우기 키는 마지막 하나를 지웁니다."
    recorder.placeholderString = "여기서 단축키를 누르세요"; recorder.changed = { [weak self] in self?.refresh() }; recorder.delegate = self; note.delegate = self
    iconButton.bezelStyle = .rounded; iconButton.imagePosition = .imageLeading; iconButton.imageHugsTitle = true; iconButton.target = self; iconButton.action = #selector(pickIcon)

    let c = NSViewController(); c.view = box
    arrange(); popover.contentViewController = c; popover.behavior = .applicationDefined; popover.animates = false
  }

  // 펼친 만큼 위쪽 항목을 올리고 말풍선을 키운다.
  private func arrange() {
    let open: CGFloat = more && !folded.isEmpty ? 74 : 0
    for u in upper { u.view.setFrameOrigin(NSPoint(x: u.view.frame.minX, y: u.y + open)) }
    folded.forEach { $0.isHidden = open == 0 }
    moreButton.title = more ? "접기" : "더 보기: 색, 이어서 입력, 표시"
    moreButton.image = symbolImage(more ? "chevron.down" : "chevron.right", 9)
    box.setFrameSize(NSSize(width: 292, height: height + open)); popover.contentSize = box.frame.size
  }
  @objc private func toggleMore() { more.toggle(); Self.opened = more; arrange() }

  func show() {
    // 배열을 가리지 않게 창 전체의 위나 아래에 띄우고, 화살표만 고치는 칸을 가리킨다.
    let r = pad.rect(index)
    pad.selected = index; refresh()
    popover.show(relativeTo: NSRect(x: r.minX, y: 0, width: r.width, height: pad.bounds.height), of: pad, preferredEdge: .minY)
    window?.makeKey(); window?.makeFirstResponder(note)
  }

  func finish(save: Bool) {
    guard owner.app.editor === self else { return }
    if save { note.validateEditing() }
    let new = save ? cell : old
    owner.app.editor = nil; popover.close(); pad.selected = nil
    owner.apply(index, new, from: old)
    if owner.pad.editing { owner.win.makeKey() }
  }
  @objc private func done() { finish(save: true) }
  @objc private func cancelEdit() { finish(save: false) }

  // 이 창에서 눌린 키. 처리했으면 true
  func handle(_ e: NSEvent) -> Bool {
    let first = window?.firstResponder
    if let t = (first as? NSText)?.delegate as? RecorderField {
      if t.record(e) { return true }
      if e.keyCode == 36 || e.keyCode == 76 { finish(save: true); return true }
      if e.keyCode == 53 { finish(save: false); return true }
      return false
    }
    // 설명 칸의 Enter와 Esc는 한글 조합이 끝난 뒤 아래 delegate로 온다.
    if e.keyCode == 53, !(first is NSText) { finish(save: false); return true }
    return false
  }
  func control(_ c: NSControl, textView: NSTextView, doCommandBy s: Selector) -> Bool {
    switch s {
    case #selector(NSResponder.insertNewline(_:)): finish(save: true); return true
    case #selector(NSResponder.cancelOperation(_:)): finish(save: false); return true
    default: return false
    }
  }
  func controlTextDidChange(_ n: Notification) { refresh() }

  private func refresh() {
    let c = cell
    pad.layout_[index] = c; owner.changed()
    let auto = icon.isEmpty ? "자동: " : ""
    iconButton.image = nil
    switch Icon.of(c) {
    case .symbol(let d): iconButton.title = auto + d.title; iconButton.image = symbolImage(d.symbol, 13)
    case .text(let s): iconButton.title = "글자: " + s
    case nil: iconButton.title = auto + "없음"
    }
    for b in swatches { b.image = swatch(Self.colors[b.tag]) }
    var (t, warn) = owner.status(index)
    if (Shortcut(display: recorder.stringValue)?.strokes.count ?? 0) > Shortcut.sureStrokes { (t, warn) = ("이어서 \(Shortcut.sureStrokes)개까지만 나오는 키패드도 있습니다", true) }
    status.stringValue = t; status.textColor = warn ? .systemOrange : .secondaryLabelColor; status.toolTip = t
  }

  private func swatch(_ name: String) -> NSImage {
    var l = pad.layout_; l[index].color = name
    let fill = (l.keyColors.indices.contains(index) ? l.keyColors[index]?.color : nil) ?? NSColor(white: 0.4, alpha: 1), on = name == color
    return NSImage(size: NSSize(width: 24, height: 24), flipped: false) { r in
      fill.setFill(); NSBezierPath(ovalIn: r.insetBy(dx: 4, dy: 4)).fill()
      if name.isEmpty { drawSymbol("wand.and.stars", in: r.insetBy(dx: 6, dy: 6), 9, .white) }
      if name == "none" { drawSymbol("xmark", in: r.insetBy(dx: 7, dy: 7), 8, .white) }
      if on { NSColor.labelColor.setStroke(); let o = NSBezierPath(ovalIn: r.insetBy(dx: 1.5, dy: 1.5)); o.lineWidth = 2; o.stroke() }
      return true
    }
  }

  @objc private func pickColor(_ b: NSButton) { color = Self.colors[b.tag]; refresh() }
  private func setChain(_ on: Bool) { recorder.chain = on; chain.state = on ? .on : .off }
  @objc private func toggleChain() { setChain(chain.state == .on); window?.makeFirstResponder(recorder) }
  // 설정과 같게 고르면 따로 정하지 않은 것으로 둔다.
  @objc private func toggleShow() { let on = showBox.state == .on; shows = on == pad.showKeys ? nil : on; refresh() }
  @objc private func pickMedia() {
    guard let v = media.selectedItem?.representedObject as? Cell else { return }
    setChain(false); recorder.abortEditing(); recorder.stringValue = v.shortcut
    // 설명을 아직 고치지 않았으면 새 기능 이름으로 채움
    if note.stringValue == untouched { note.abortEditing(); note.stringValue = v.label; untouched = v.label }
    refresh()
  }
  @objc private func pickIcon() {
    note.validateEditing()
    if let i = IconDialog(cell).run() { icon = i; refresh() }
    window?.makeKey()
  }
}

extension CellColor { var color: NSColor { NSColor(srgbRed: CGFloat(rgb >> 16) / 255, green: CGFloat(rgb >> 8 & 255) / 255, blue: CGFloat(rgb & 255) / 255, alpha: 1) } }
