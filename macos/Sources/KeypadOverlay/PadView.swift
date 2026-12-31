import AppKit
import KeypadCore

// 키패드 배열 그림과 우클릭 메뉴
final class Pad: NSView {
  var editing = false { didSet { needsDisplay = true } }
  var valid = true
  var preview = false  // 배열 설정창의 미리보기
  weak var owner: PadWindow?
  // 불투명도는 배경에만 적용해서 글자는 또렷하게 둔다.
  var backAlpha: CGFloat = 1 { didSet { needsDisplay = true } }
  var title = "" { didSet { needsDisplay = true } }  // 비어 있지 않으면 위에 이름 줄을 둔다.
  private var header: CGFloat { title.isEmpty ? 0 : 15 }
  var geo: Geometry { Geometry(layout_.grid) }
  var base: NSSize { NSSize(width: geo.size.width, height: geo.size.height + header) }
  // 칸 번호는 Layout 참고
  func index(at p: NSPoint) -> Int? {
    let g = geo, f = g.size.width / bounds.width, q = NSPoint(x: p.x * f, y: p.y * f - header)
    return layout_.visible.first { i in
      (i < Grid.maxKeys ? g.keys[i] : g.actions[(i - Grid.maxKeys) / 3][(i - Grid.maxKeys) % 3]).contains(q)
    }
  }
  func index(for e: NSEvent) -> Int? { combo(e).flatMap { index(named: $0) } }
  func index(named c: String) -> Int? {
    let plain = { (s: String) in s.replacingOccurrences(of: " ", with: "") }
    return layout_.visible.first { plain(layout_[$0].shortcut) == plain(c) }
  }
  override func mouseDown(with e: NSEvent) {
    guard editing else { return super.mouseDown(with: e) }
    if let i = index(at: convert(e.locationInWindow, from: nil)) { owner?.prompt(i) }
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
  }

  private let sub = NSColor(white: 0.8, alpha: 1)

  // 아이콘, 설명, 단축키를 있는 것만 가운데에 쌓는다.
  private func drawKey(_ r: NSRect, _ c: Cell, _ color: CellColor?) {
    (color?.color ?? NSColor(white: 0.23, alpha: 1)).withAlphaComponent(backAlpha).setFill()
    NSBezierPath(roundedRect: r, xRadius: 8, yRadius: 8).fill()
    let icon = Icon.of(c), name = c.label.isEmpty ? c.shortcut : c.label, combo = c.label.isEmpty ? "" : c.shortcut
    if name.isEmpty && icon == nil {
      if editing { drawSymbol("plus", in: r, 14, NSColor(white: 0.6, alpha: 1)) }
      return
    }
    let iconH: CGFloat = icon == nil ? 0 : 21, nameH: CGFloat = icon == nil ? 19 : 16, comboH: CGFloat = combo.isEmpty ? 0 : 13
    var y = r.midY - (iconH + nameH + comboH) / 2
    let line = { (h: CGFloat) -> NSRect in defer { y += h }; return NSRect(x: r.minX + 3, y: y, width: r.width - 6, height: h) }
    icon?.draw(in: line(iconH).insetBy(dx: 0, dy: 1), 15, .white)
    drawText(name, line(nameH), icon == nil ? 14 : 12, .semibold, .white, min: 8.5)
    drawText(combo, line(comboH), 10, .regular, sub, min: 8)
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
    guard !preview, let w = owner else { return nil }
    let m = NSMenu(), d = w.app
    func add(_ t: String, _ s: Selector, _ tag: Int = 0, _ on: Bool = false) { let i = m.addItem(withTitle: t, action: s, keyEquivalent: ""); i.target = w.responds(to: s) ? w : d; i.tag = tag; i.state = on ? .on : .off }
    for (t, v) in [("작게", 80), ("보통", 100), ("크게", 140)] { add(t, #selector(App.size(_:)), v, d.scale == v) }
    m.addItem(.separator())
    for v in [100, 80, 60] { add("불투명도 \(v)%", #selector(App.alpha(_:)), v, d.opacity == v) }
    m.addItem(.separator())
    for (t, v) in [("항상 위", 2), ("일반 창처럼 (가려짐)", 1), ("바탕화면에 붙이기 (맨 아래)", 0)] { add(t, #selector(App.level(_:)), v, d.mode == v) }
    m.addItem(.separator())
    add("편집 모드", #selector(PadWindow.toggleEdit), 0, editing); add("키패드 배열…", #selector(PadWindow.editLayout))
    let n = layout_.grid.knobs.count
    for k in 0..<n { add(n == 1 ? "노브를 확대/축소로 되돌리기…" : "노브 \(k + 1)을 확대/축소로 되돌리기…", #selector(PadWindow.restoreKnob(_:)), k) }
    add("파일로 편집", #selector(PadWindow.edit)); add("다시 불러오기", #selector(PadWindow.reload))
    m.addItem(.separator()); add("키패드 창 추가…", #selector(App.addPad))
    if d.pads.count > 1 { add("이름 바꾸기…", #selector(PadWindow.rename)); add("이 창 없애기…", #selector(PadWindow.removeSelf)) }
    if d.pads.count > 1 || w.info.port != nil { add("USB 포트 다시 지정…", #selector(PadWindow.resetPort)) }
    m.addItem(.separator()); add("종료", #selector(App.quit))
    return m
  }
}
