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
  var white = false { didSet { needsDisplay = true } }  // 키캡 색
  private var look: PadLook { white ? .white : .black }
  // 키캡이 많이 비치면 글자가 뒤 화면에 묻히므로 판보다 덜 투명하게 한다.
  private var capAlpha: CGFloat { 0.7 + 0.3 * backAlpha }
  // 판 위에 바로 쓰는 흰 글자의 바탕. 판과 겹친 진하기가 키캡과 비슷해지게 하고, 불투명도 100%에서는 아무것도 그리지 않는다.
  private func drawBacking(_ r: NSRect) {
    let plate = 0.94 * backAlpha, want = 0.94 * capAlpha
    look.plate.withAlphaComponent(1 - (1 - want) / (1 - plate)).setFill(); NSBezierPath(roundedRect: r, xRadius: 8, yRadius: 8).fill()
  }
  // 편집 모드에서 보낼 것이 없을 때 보내기 버튼 자리에 적는 상태
  private var state: String? {
    guard editing, !preview, let w = owner else { return nil }
    return w.filling ? (stacked ? "채우는 중" : "키를 눌러 채우는 중") : w.unsent.isEmpty ? "✓ 모두 보냄" : nil
  }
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
  override func mouseExited(with e: NSEvent) { inside = false; if drag == nil { hover = nil } }

  // ---- 편집 모드의 버튼 줄. 좁은 배열에서는 두 줄로 놓는다.
  private var stacked: Bool { geo.size.width < 300 }
  private var footer: CGFloat { editing ? (stacked ? 62 : 32) : 0 }
  private lazy var sendButton = NSButton(title: "", target: owner, action: #selector(PadWindow.sendAll))
  private lazy var endButton = NSButton(title: "편집 끝내기", target: owner, action: #selector(PadWindow.toggleEdit))
  func updateButtons() {
    guard !preview, owner != nil else { return }
    if bar.superview == nil { addSubview(bar) }
    bar.isHidden = !inside || editing || NSApp.modalWindow != nil
    for b in [sendButton, endButton] where b.superview == nil {
      b.bezelStyle = .rounded; b.controlSize = .small; b.font = .systemFont(ofSize: 11); b.appearance = NSAppearance(named: .darkAqua); addSubview(b)
    }
    let n = editing ? owner!.unsent.count : 0
    let fill = owner!.filling
    sendButton.title = stacked ? "보내기 \(n)" : "키패드에 보내기 (\(n))"; sendButton.isEnabled = n > 0
    sendButton.bezelColor = n > 0 ? PadLook.send : nil
    endButton.isEnabled = !fill; endButton.title = stacked ? "끝내기" : "편집 끝내기"
    sendButton.isHidden = state != nil || !editing; endButton.isHidden = !editing; needsLayout = true
  }
  // ---- 마우스를 올리면 오른쪽 위에 나오는 편집, 설정 버튼
  var inside = false { didSet { if inside != oldValue { updateButtons() } } }
  private(set) lazy var bar = HoverBar([("pencil", "편집 모드", #selector(PadWindow.toggleEdit)), ("gearshape", "설정", #selector(PadWindow.openSettings))], target: owner)
  override func mouseEntered(with e: NSEvent) { inside = true }

  override func layout() {
    super.layout()
    bar.setFrameOrigin(NSPoint(x: bounds.width - bar.frame.width - 5, y: 5))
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
    look.plate.withAlphaComponent(0.94 * backAlpha).setFill()
    NSBezierPath(roundedRect: NSRect(origin: .zero, size: base), xRadius: 14, yRadius: 14).fill()
    look.edge.withAlphaComponent(backAlpha).setStroke()
    let edge = NSBezierPath(roundedRect: NSRect(origin: .zero, size: base).insetBy(dx: 0.5, dy: 0.5), xRadius: 13.5, yRadius: 13.5); edge.lineWidth = 1; edge.stroke()
    if header > 0 {
      drawBacking(NSRect(x: 8, y: 4, width: base.width - 16, height: header))
      drawText(title, NSRect(x: 10, y: 4, width: base.width - 20, height: header), 10.5, .medium, NSColor(white: 0.85, alpha: 1), min: 9)
      let down = NSAffineTransform(); down.translateX(by: 0, yBy: header); down.concat()
    }
    let colors = layout_.keyColors
    for ((r, c), color) in zip(zip(g.keys, layout_.keys), colors) { drawKey(r, c, color) }
    for (n, p) in g.panels.enumerated() { drawKnob(p, g.actions[n], layout_.knobs[n]) }
    if editing { drawBacking(NSRect(x: 4, y: g.size.height - 5, width: base.width - 8, height: footer)) }
    // 보낼 것이 없으면 누를 수 없는 버튼 대신 상태를 적는다.
    if let state {
      let f = base.width / bounds.width, b = sendButton.frame
      drawText(state, NSRect(x: b.minX * f, y: b.minY * f - header, width: b.width * f, height: b.height * f), 11 * f, .medium, PadLook.onPlate, min: 8)
    }
    // 키패드에 아직 보내지 않은 칸
    for i in owner?.unsent ?? [] {
      let r = cellRect(i), dot = NSRect(x: r.maxX - 15, y: r.minY + 6, width: 7, height: 7)
      (i < Grid.maxKeys && colors[i] == nil ? look.dot : PadLook.plateDot).setFill(); NSBezierPath(ovalIn: dot).fill()
    }
    if let f = owner?.app.fill, f.owner === owner {
      for i in f.session.got.keys where i != f.session.current { 
        let r = cellRect(i), dot = NSRect(x: r.maxX - 17, y: r.minY + 4, width: 11, height: 11)
        NSColor.systemGreen.setFill(); NSBezierPath(ovalIn: dot).fill(); drawSymbol("checkmark", in: dot, 6.5, .black)
      }
      if let i = f.session.current { (white && i < Grid.maxKeys ? NSColor.systemBlue : .white).withAlphaComponent(0.22).setFill(); NSBezierPath(roundedRect: cellRect(i), xRadius: 7, yRadius: 7).fill() }
    }
    guard editing else { return }
    // 키의 테두리는 흰 키캡에서도 보이게 키캡 바깥의 판 위에 그린다.
    func ring(_ i: Int, _ c: NSColor, _ w: CGFloat) {
      let key = i < Grid.maxKeys, d = key ? -w / 2 - 0.5 : w / 2
      c.setStroke(); let o = NSBezierPath(roundedRect: cellRect(i).insetBy(dx: d, dy: d), xRadius: key ? 9 : 7, yRadius: key ? 9 : 7); o.lineWidth = w; o.stroke()
    }
    if let i = selected { ring(i, .white, 2) }
    if let i = hover, i != selected, i != drag?.from || drag?.on == false { ring(i, NSColor(white: 1, alpha: drag?.on == true ? 1 : 0.5), drag?.on == true ? 2.5 : 1.5) }
    if let d = drag, d.on {
      let f = base.width / bounds.width, k = g.keys[0].size, c = NSPoint(x: d.now.x * f, y: d.now.y * f - header)
      ring(d.from, NSColor(white: 1, alpha: 0.35), 1.5)
      // 놓을 자리가 보이도록 조금 작게, 배경이 비치지 않게 그린다.
      let r = NSRect(x: c.x - k.width / 2, y: c.y - k.height / 2, width: k.width, height: k.height).insetBy(dx: 5, dy: 3)
      look.plate.setFill(); NSBezierPath(roundedRect: r, xRadius: 8, yRadius: 8).fill()
      drawKey(r, layout_[d.from], d.from < Grid.maxKeys ? layout_.keyColors[d.from] : nil)
    }
  }

  // 아이콘, 설명, 단축키를 있는 것만 가운데에 쌓는다.
  // 설명 아래에 적을 단축키. 설명이 없으면 이름 자리에 단축키가 나오고, 숨겼어도 편집하는 동안에는 보인다.
  // 키마다 정한 것이 있으면 설정보다 먼저 따른다.
  func shows(_ c: Cell) -> Bool { c.shows ?? showKeys }
  func subtitle(_ c: Cell) -> String { c.label.isEmpty || !(shows(c) || editing) ? "" : c.shortcut }
  // 밝은 윗면과 어두운 옆면으로 된 키캡. 반투명해도 두 색이 겹치지 않게 옆면은 테두리만 칠한다.
  private func drawKey(_ r: NSRect, _ c: Cell, _ color: CellColor?) {
    let cap = NSRect(x: r.minX + 3, y: r.minY + 2, width: r.width - 6, height: r.height - 8), top = NSBezierPath(roundedRect: cap, xRadius: 7, yRadius: 7)
    let side = NSBezierPath(roundedRect: r, xRadius: 8, yRadius: 8); side.append(top); side.windingRule = .evenOdd
    (color?.color.blended(withFraction: 0.4, of: .black) ?? look.side).withAlphaComponent(capAlpha).setFill(); side.fill()
    (color?.color ?? look.top).withAlphaComponent(capAlpha).setFill(); top.fill()
    let ink = color == nil ? look.text : .white, sub = color == nil ? look.sub : NSColor(white: 0.9, alpha: 1)
    let icon = Icon.of(c), name = c.label.isEmpty ? c.shortcut : c.label, combo = subtitle(c)
    if name.isEmpty && icon == nil {
      if editing { drawSymbol("plus", in: cap, 14, sub) }
      return
    }
    // 단축키를 숨겨 자리가 남으면 아이콘과 설명을 조금 키운다.
    let big: CGFloat = combo.isEmpty && !c.label.isEmpty && !c.shortcut.isEmpty ? 1.15 : 1
    let iconH: CGFloat = icon == nil ? 0 : 20 * big, nameH: CGFloat = (icon == nil ? 19 : 15) * big, comboH: CGFloat = combo.isEmpty ? 0 : 13
    var y = cap.midY - (iconH + nameH + comboH) / 2
    let line = { (h: CGFloat) -> NSRect in defer { y += h }; return NSRect(x: cap.minX + 2, y: y, width: cap.width - 4, height: h) }
    icon?.draw(in: line(iconH).insetBy(dx: 0, dy: 1), 15 * big, ink)
    drawText(name, line(nameH), (icon == nil ? 14 : 12) * big, .semibold, ink, min: 8.5)
    guard !combo.isEmpty else { return }
    var r = line(comboH)
    // "작게"에서도 화면에서 9pt로 보이게 하고, 길면 7pt까지 줄인다.
    let f = preview ? 1 : min(1, bounds.width / base.width), size = max(10, 9 / f)
    // 편집하는 동안에만 보이는 단축키에는 숨김 표시를 붙인다.
    if !shows(c) {
      let w = min(r.width - 14, (combo as NSString).size(withAttributes: [.font: NSFont.systemFont(ofSize: size)]).width + 2)
      r = NSRect(x: r.midX - (w - 14) / 2, y: r.minY, width: w, height: r.height)
      drawSymbol("eye.slash", in: NSRect(x: r.minX - 14, y: r.minY, width: 12, height: r.height), 8, sub)
    }
    drawText(combo, r, size, .regular, sub, min: max(8, 7 / f))
  }

  private func drawKnob(_ p: NSRect, _ at: [NSRect], _ cells: [Cell]) {
    // 예전 설정의 "↺ 확대"에서 앞의 기호는 그림과 겹치므로 뺀다.
    let names = cells.map { c in c.label.isEmpty ? c.shortcut : String(c.label.drop { "↺●↻ ".contains($0) }) }
    drawBacking(p)
    let turn = ["arrow.counterclockwise", "circle.fill", "arrow.clockwise"], soft = PadLook.onPlate
    if Geometry.style(p) == .rows {
      NSColor(white: 1, alpha: 0.06 * backAlpha).setFill(); NSBezierPath(roundedRect: p, xRadius: 8, yRadius: 8).fill()
      for (i, r) in at.enumerated() {
        drawSymbol(turn[i], in: NSRect(x: r.minX + 5, y: r.minY, width: 12, height: r.height), i == 1 ? 5 : 8.5, soft)
        drawText(names[i], NSRect(x: r.minX + 20, y: r.minY, width: r.width - 22, height: r.height), min(11, r.height * 0.7), .medium, .white, min: 8, align: .left)
      }
      return
    }
    drawDial(at[1], cells[1], names[1])
    // 돌리는 방향을 먼저, 아이콘이 있으면 그 옆에
    for i in [0, 2] {
      let r = at[i], pic = NSRect(x: r.minX, y: r.maxY - 32, width: r.width, height: 17)
      if let x = Icon.of(cells[i]) {
        drawSymbol(turn[i], in: NSRect(x: pic.midX - 17, y: pic.minY, width: 14, height: 17), 10, soft)
        x.draw(in: NSRect(x: pic.midX, y: pic.minY, width: 18, height: 17), 12, .white)
      } else { drawSymbol(turn[i], in: pic, 12, soft) }
      drawText(names[i], NSRect(x: r.minX + 1, y: r.maxY - 14, width: r.width - 2, height: 13), 10.5, .medium, .white, min: 7.5)
    }
  }

  // 위에서 본 노브. 누르기의 설명은 안에 적고, 넉넉하면 아이콘도 넣는다.
  private func drawDial(_ r: NSRect, _ c: Cell, _ name: String) {
    let d = min(r.width, r.height, 72) - 4, o = NSPoint(x: r.midX, y: r.midY)
    let circle = { (k: CGFloat) in NSBezierPath(ovalIn: NSRect(x: o.x - k, y: o.y - k, width: k * 2, height: k * 2)) }
    let face = circle(d / 2 - 4), ring = circle(d / 2); ring.append(face); ring.windingRule = .evenOdd
    look.ring.withAlphaComponent(capAlpha).setFill(); ring.fill()
    look.face.withAlphaComponent(capAlpha).setFill(); face.fill()
    look.tick.setStroke()
    for i in 0..<24 {
      let a = CGFloat(i) * .pi / 12, l = NSBezierPath(); l.lineWidth = 1.2
      l.move(to: NSPoint(x: o.x + cos(a) * (d / 2 - 3.2), y: o.y + sin(a) * (d / 2 - 3.2))); l.line(to: NSPoint(x: o.x + cos(a) * (d / 2 - 0.6), y: o.y + sin(a) * (d / 2 - 0.6))); l.stroke()
    }
    let w = d - 12, icon = d >= 60 || name.isEmpty ? Icon.of(c) : nil
    if let icon {
      icon.draw(in: NSRect(x: o.x - 12, y: o.y - (name.isEmpty ? 10 : 19), width: 24, height: 20), 15, look.text)
      drawText(name, NSRect(x: o.x - w / 2 + 2, y: o.y + 2, width: w - 4, height: 14), 10.5, .semibold, look.text, min: 7.5)
    } else { drawText(name, NSRect(x: o.x - w / 2, y: o.y - 8, width: w, height: 16), 11, .semibold, look.text, min: 7.5) }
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

// 배열 위에 겹쳐 뜨는 작은 버튼들. 앱이 뒤에 있어도 한 번에 눌리게 한다.
final class HoverBar: NSView {
  private final class Button: NSButton { override func acceptsFirstMouse(for e: NSEvent?) -> Bool { true } }
  init(_ items: [(symbol: String, title: String, action: Selector)], target: AnyObject?) {
    super.init(frame: NSRect(x: 0, y: 0, width: 28 * items.count + 4, height: 28))
    for (n, i) in items.enumerated() {
      let b = Button(image: symbolImage(i.symbol, 13, .white) ?? NSImage(), target: target, action: i.action)
      b.isBordered = false; b.imagePosition = .imageOnly; b.toolTip = i.title; b.setAccessibilityLabel(i.title)
      b.frame = NSRect(x: 2 + 28 * n, y: 1, width: 28, height: 26); addSubview(b)
    }
  }
  required init?(coder: NSCoder) { nil }
  override func draw(_ d: NSRect) {
    let p = NSBezierPath(roundedRect: bounds.insetBy(dx: 0.5, dy: 0.5), xRadius: 8, yRadius: 8)
    NSColor(white: 0.08, alpha: 0.94).setFill(); p.fill(); NSColor(white: 1, alpha: 0.3).setStroke(); p.stroke()
  }
}
