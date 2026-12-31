import AppKit
import KeypadCore

// 키패드 배열 그림과 우클릭 메뉴
final class Pad: NSView {
  var editing = false { didSet { hover = nil; drag = nil; updateButtons(); needsDisplay = true } }
  var selected: Int? { didSet { needsDisplay = true } }  // 편집창이 열린 칸
  var valid = true
  var preview = false  // 배열 설정창의 미리보기
  weak var owner: PadWindow?
  // 불투명도는 배경에만 적용해서 글자는 또렷하게 둔다.
  var backAlpha: CGFloat = 1 { didSet { needsDisplay = true } }
  var showKeys = true { didSet { needsDisplay = true } }
  var title = "" { didSet { needsDisplay = true } }  // 비어 있지 않으면 위에 이름 줄을 둔다.
  private var header: CGFloat { title.isEmpty ? 0 : 15 }
  var geo: Geometry { Geometry(layout_.grid) }
  var base: NSSize { NSSize(width: geo.size.width, height: geo.size.height + header + footer) }
  // 칸 번호는 Layout 참고
  func index(at p: NSPoint) -> Int? {
    let g = geo, f = g.size.width / bounds.width, q = NSPoint(x: p.x * f, y: p.y * f - header)
    return layout_.visible.first { i in
      (i < Grid.maxKeys ? g.keys[i] : g.actions[(i - Grid.maxKeys) / 3][(i - Grid.maxKeys) % 3]).contains(q)
    }
  }
  func index(named c: String) -> Int? {
    guard let n = Shortcut(display: c)?.neutral else { return nil }
    return layout_.visible.first { layout_.neutral($0) == n }
  }
  // 배율 1에서의 칸 위치(이름 줄 아래 기준)와 화면에서의 위치
  private func cellRect(_ i: Int) -> NSRect { let g = geo; return i < Grid.maxKeys ? g.keys[i] : g.actions[(i - Grid.maxKeys) / 3][(i - Grid.maxKeys) % 3] }
  func rect(_ i: Int) -> NSRect {
    let r = cellRect(i), f = bounds.width / base.width
    return NSRect(x: r.minX * f, y: (r.minY + header) * f, width: r.width * f, height: r.height * f)
  }

  // ---- 편집 모드의 마우스: 누르면 편집창, 끌면 자리 바꾸기
  private var hover: Int? { didSet { if hover != oldValue { needsDisplay = true } } }
  private var drag: (from: Int, start: NSPoint, now: NSPoint, on: Bool)? { didSet { needsDisplay = true } }
  private func point(_ e: NSEvent) -> NSPoint { convert(e.locationInWindow, from: nil) }
  override func mouseDown(with e: NSEvent) {
    guard editing else { return super.mouseDown(with: e) }
    let p = point(e)
    if let f = owner?.app.fill, f.owner === owner { if let i = index(at: p) { f.go(i) }; return }
    owner?.app.editor?.finish(save: true)
    drag = index(at: p).map { ($0, p, p, false) }
  }
  override func mouseDragged(with e: NSEvent) {
    guard var d = drag else { return super.mouseDragged(with: e) }
    d.now = point(e); if hypot(d.now.x - d.start.x, d.now.y - d.start.y) > 5 { d.on = true }
    drag = d; hover = index(at: d.now)
  }
  override func mouseUp(with e: NSEvent) {
    guard let d = drag else { return super.mouseUp(with: e) }
    drag = nil
    if !d.on { owner?.prompt(d.from) } else if let to = index(at: point(e)), to != d.from { owner?.swap(d.from, to) }
  }
  override func updateTrackingAreas() {
    super.updateTrackingAreas(); trackingAreas.forEach(removeTrackingArea)
    if !preview { addTrackingArea(NSTrackingArea(rect: .zero, options: [.mouseMoved, .mouseEnteredAndExited, .activeAlways, .inVisibleRect], owner: self)) }
  }
  override func mouseMoved(with e: NSEvent) { hover = editing ? index(at: point(e)) : nil }
  override func mouseExited(with e: NSEvent) { if drag == nil { hover = nil } }

  // ---- 편집 모드의 버튼 줄. 좁은 배열에서는 두 줄로 놓는다.
  private var stacked: Bool { geo.size.width < 300 }
  private var footer: CGFloat { editing ? (stacked ? 62 : 32) : 0 }
  private lazy var sendButton = NSButton(title: "", target: owner, action: #selector(PadWindow.sendAll))
  private lazy var endButton = NSButton(title: "편집 끝내기", target: owner, action: #selector(PadWindow.toggleEdit))
  func updateButtons() {
    guard !preview, owner != nil else { return }
    for b in [sendButton, endButton] where b.superview == nil {
      b.bezelStyle = .rounded; b.controlSize = .small; b.font = .systemFont(ofSize: 11); b.appearance = NSAppearance(named: .darkAqua); addSubview(b)
    }
    let n = editing ? owner!.unsent.count : 0
    let fill = owner!.filling
    sendButton.title = fill ? (stacked ? "채우는 중" : "키를 눌러 채우는 중") : n == 0 ? "모두 보냄" : stacked ? "보내기 \(n)" : "키패드에 보내기 (\(n))"; sendButton.isEnabled = n > 0
    sendButton.bezelColor = n > 0 ? .systemOrange : nil
    endButton.isEnabled = !fill; endButton.title = stacked ? "끝내기" : "편집 끝내기"
    sendButton.isHidden = !editing; endButton.isHidden = !editing; needsLayout = true
  }
  override func layout() {
    super.layout()
    guard editing, !preview else { return }
    let f = bounds.width / base.width, m = 8 * f - (stacked ? 5 : 0), h: CGFloat = 22, y = (geo.size.height + header) * f - 4 * f, w = bounds.width - m * 2
    if stacked { sendButton.frame = NSRect(x: m, y: y + 2, width: w, height: h); endButton.frame = NSRect(x: m, y: y + 2 + 28 * f, width: w, height: h) }
    else { let e: CGFloat = 92; sendButton.frame = NSRect(x: m, y: y + 2, width: w - e - 6, height: h); endButton.frame = NSRect(x: m + w - e, y: y + 2, width: e, height: h) }
  }
  var layout_ = Layout(keys: [], knobs: [])
  override var isFlipped: Bool { true }
  override var mouseDownCanMoveWindow: Bool { !editing && !preview }
  override func acceptsFirstMouse(for e: NSEvent?) -> Bool { true }
  func load(_ url: URL) {
    do { layout_ = try JSONDecoder().decode(Layout.self, from: Data(contentsOf: url)); valid = true }
    catch { valid = false; layout_ = Layout(keys: [["오류", url.lastPathComponent]], knobs: [[["", "형식 확인"]]]) }
    needsDisplay = true
  }
  override func draw(_ d: NSRect) {
    let g = geo, base = self.base
    let t = NSAffineTransform(); t.scale(by: bounds.width / base.width); t.concat()
    NSColor(white: 0.12, alpha: 0.94 * backAlpha).setFill()
    NSBezierPath(roundedRect: NSRect(origin: .zero, size: base), xRadius: 14, yRadius: 14).fill()
    if editing {
      NSColor.systemOrange.setStroke()
      let o = NSBezierPath(roundedRect: NSRect(origin: .zero, size: base).insetBy(dx: 2, dy: 2), xRadius: 12, yRadius: 12); o.lineWidth = 3; o.stroke()
    }
    if header > 0 {
      drawText(title, NSRect(x: 10, y: 4, width: base.width - 20, height: header), 10.5, .medium, NSColor(white: 0.85, alpha: 1), min: 9)
      let down = NSAffineTransform(); down.translateX(by: 0, yBy: header); down.concat()
    }
    for ((r, c), color) in zip(zip(g.keys, layout_.keys), layout_.keyColors) { drawKey(r, c, color) }
    for (n, p) in g.panels.enumerated() { drawKnob(p, g.actions[n], layout_.knobs[n]) }
    // 키패드에 아직 보내지 않은 칸
    for i in owner?.unsent ?? [] {
      let r = cellRect(i), dot = NSRect(x: r.maxX - 11, y: r.minY + 4, width: 7, height: 7)
      NSColor.systemOrange.setFill(); NSBezierPath(ovalIn: dot).fill()
    }
    if let f = owner?.app.fill, f.owner === owner {
      for i in f.session.got.keys where i != f.session.current { 
        let r = cellRect(i), dot = NSRect(x: r.maxX - 14, y: r.minY + 3, width: 11, height: 11)
        NSColor.systemGreen.setFill(); NSBezierPath(ovalIn: dot).fill(); drawSymbol("checkmark", in: dot, 6.5, .black)
      }
      if let i = f.session.current { NSColor(white: 1, alpha: 0.22).setFill(); NSBezierPath(roundedRect: cellRect(i), xRadius: 7, yRadius: 7).fill() }
    }
    guard editing else { return }
    func ring(_ i: Int, _ c: NSColor, _ w: CGFloat) { c.setStroke(); let o = NSBezierPath(roundedRect: cellRect(i).insetBy(dx: w / 2, dy: w / 2), xRadius: 7, yRadius: 7); o.lineWidth = w; o.stroke() }
    if let i = selected { ring(i, .white, 2) }
    if let i = hover, i != selected, i != drag?.from || drag?.on == false { ring(i, NSColor(white: 1, alpha: drag?.on == true ? 1 : 0.5), drag?.on == true ? 2.5 : 1.5) }
    if let d = drag, d.on {
      let f = base.width / bounds.width, k = g.keys[0].size, c = NSPoint(x: d.now.x * f, y: d.now.y * f - header)
      ring(d.from, NSColor(white: 1, alpha: 0.35), 1.5)
      // 놓을 자리가 보이도록 조금 작게, 배경이 비치지 않게 그린다.
      let r = NSRect(x: c.x - k.width / 2, y: c.y - k.height / 2, width: k.width, height: k.height).insetBy(dx: 5, dy: 3)
      NSColor(white: 0.12, alpha: 1).setFill(); NSBezierPath(roundedRect: r, xRadius: 8, yRadius: 8).fill()
      drawKey(r, layout_[d.from], d.from < Grid.maxKeys ? layout_.keyColors[d.from] : nil)
    }
  }

  private let sub = NSColor(white: 0.8, alpha: 1)

  // 아이콘, 설명, 단축키를 있는 것만 가운데에 쌓는다.
  // 설명 아래에 적을 단축키. 설명이 없으면 이름 자리에 단축키가 나오고, 숨겼어도 편집하는 동안에는 보인다.
  // 키마다 정한 것이 있으면 설정보다 먼저 따른다.
  func shows(_ c: Cell) -> Bool { c.shows ?? showKeys }
  func subtitle(_ c: Cell) -> String { c.label.isEmpty || !(shows(c) || editing) ? "" : c.shortcut }
  private func drawKey(_ r: NSRect, _ c: Cell, _ color: CellColor?) {
    (color?.color ?? NSColor(white: 0.23, alpha: 1)).withAlphaComponent(backAlpha).setFill()
    NSBezierPath(roundedRect: r, xRadius: 8, yRadius: 8).fill()
    let icon = Icon.of(c), name = c.label.isEmpty ? c.shortcut : c.label, combo = subtitle(c)
    if name.isEmpty && icon == nil {
      if editing { drawSymbol("plus", in: r, 14, NSColor(white: 0.6, alpha: 1)) }
      return
    }
    // 단축키를 숨겨 자리가 남으면 아이콘과 설명을 조금 키운다.
    let big: CGFloat = combo.isEmpty && !c.label.isEmpty && !c.shortcut.isEmpty ? 1.15 : 1
    let iconH: CGFloat = icon == nil ? 0 : 21 * big, nameH: CGFloat = (icon == nil ? 19 : 16) * big, comboH: CGFloat = combo.isEmpty ? 0 : 13
    var y = r.midY - (iconH + nameH + comboH) / 2
    let line = { (h: CGFloat) -> NSRect in defer { y += h }; return NSRect(x: r.minX + 3, y: y, width: r.width - 6, height: h) }
    icon?.draw(in: line(iconH).insetBy(dx: 0, dy: 1), 15 * big, .white)
    drawText(name, line(nameH), (icon == nil ? 14 : 12) * big, .semibold, .white, min: 8.5)
    // 편집하는 동안에만 보이는 단축키는 흐리게
    drawText(combo, line(comboH), 10, .regular, shows(c) ? sub : sub.withAlphaComponent(0.4), min: 8)
  }

  private func drawKnob(_ p: NSRect, _ at: [NSRect], _ cells: [Cell]) {
    NSColor(white: 0.18, alpha: backAlpha).setFill(); NSBezierPath(roundedRect: p, xRadius: 8, yRadius: 8).fill()
    // 예전 설정의 "↺ 확대"에서 앞의 기호는 그림과 겹치므로 뺀다.
    let names = cells.map { c in c.label.isEmpty ? c.shortcut : String(c.label.drop { "↺●↻ ".contains($0) }) }
    let turn = ["arrow.counterclockwise", "circle.fill", "arrow.clockwise"], style = Geometry.style(p)
    func picture(_ i: Int, _ r: NSRect, _ size: CGFloat) {
      if let x = Icon.of(cells[i]) { x.draw(in: r, size, .white) } else if i != 1 { drawSymbol(turn[i], in: r, size, sub) }
    }
    func dial(_ r: NSRect) {
      let o = NSBezierPath(ovalIn: r); NSColor(white: 0.27, alpha: backAlpha).setFill(); o.fill()
      NSColor(white: 0.6, alpha: 1).setStroke(); o.lineWidth = 1.5; o.stroke()
    }
    if style == .rows {
      for (i, r) in at.enumerated() {
        drawSymbol(turn[i], in: NSRect(x: r.minX + 5, y: r.minY, width: 12, height: r.height), i == 1 ? 5 : 8.5, sub)
        drawText(names[i], NSRect(x: r.minX + 20, y: r.minY, width: r.width - 22, height: r.height), min(11, r.height * 0.7), .medium, .white, min: 8, align: .left)
      }
      return
    }
    for (i, r) in at.enumerated() {
      let big = style == .dial && i == 1, h: CGFloat = big ? 14 : 13, top = NSRect(x: r.minX, y: r.minY + 2, width: r.width, height: r.height - h - 4)
      if i == 1 { let d = min(top.height, top.width) - 2, c = NSRect(x: top.midX - d / 2, y: top.midY - d / 2, width: d, height: d); dial(c); picture(i, c.insetBy(dx: d * 0.2, dy: d * 0.2), big ? 19 : 12) }
      else { picture(i, top, 13) }
      drawText(names[i], NSRect(x: r.minX + 1, y: r.maxY - h - 1, width: r.width - 2, height: h), big ? 10.5 : 10, .medium, .white, min: 7.5)
    }
  }
  override func menu(for e: NSEvent) -> NSMenu? {
    guard !preview, let w = owner, !w.filling else { return nil }
    let m = NSMenu(), d = w.app, unsent = w.unsent.count, at = valid ? index(at: convert(e.locationInWindow, from: nil)) : nil
    func add(_ t: String, _ s: Selector, _ tag: Int = 0, _ on: Bool = false) { let i = m.addItem(withTitle: t, action: s, keyEquivalent: ""); i.target = w.responds(to: s) ? w : d; i.tag = tag; i.state = on ? .on : .off }
    if let i = at { add("\(layout_.place(i)) 고치기…", #selector(PadWindow.promptItem(_:)), i) }
    add("편집 모드", #selector(PadWindow.toggleEdit), 0, editing)
    if unsent > 0 { add("키패드에 보내기 (\(unsent))", #selector(PadWindow.sendAll)); add("키패드와 이미 같음…", #selector(PadWindow.markSame)) }
    m.addItem(.separator()); add("설정…", #selector(PadWindow.openSettings))
    m.addItem(.separator()); add("종료", #selector(App.quit))
    return m
  }
}
