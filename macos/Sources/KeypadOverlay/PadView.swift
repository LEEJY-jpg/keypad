import AppKit
import KeypadCore

// 키패드 배열 그림과 우클릭 메뉴
final class Pad: NSView {
  var editing = false { didSet { needsDisplay = true } }
  var valid = true
  var preview = false  // 배열 설정창의 미리보기
  weak var owner: PadWindow?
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
    return layout_.visible.first { plain(layout_[$0][0]) == plain(c) }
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
  func text(_ s: String, _ r: NSRect, _ size: CGFloat, _ w: NSFont.Weight, _ c: NSColor) {
    let p = NSMutableParagraphStyle(); p.alignment = .center; p.lineBreakMode = .byTruncatingTail
    let a = NSAttributedString(string: s, attributes: [.font: NSFont.systemFont(ofSize: size, weight: w), .foregroundColor: c, .paragraphStyle: p])
    let h = a.size().height
    a.draw(with: NSRect(x: r.minX, y: r.midY - h/2, width: r.width, height: h), options: [.usesLineFragmentOrigin, .truncatesLastVisibleLine])
  }
  override func draw(_ d: NSRect) {
    let g = geo, base = self.base
    let t = NSAffineTransform(); t.scale(by: bounds.width / base.width); t.concat()
    NSColor(white: 0.13, alpha: 0.94).setFill()
    NSBezierPath(roundedRect: NSRect(origin: .zero, size: base), xRadius: 12, yRadius: 12).fill()
    if editing {
      NSColor.systemOrange.setStroke()
      let o = NSBezierPath(roundedRect: NSRect(origin: .zero, size: base).insetBy(dx: 2, dy: 2), xRadius: 10, yRadius: 10); o.lineWidth = 3; o.stroke()
    }
    if header > 0 {
      text(title, NSRect(x: 10, y: 4, width: base.width - 20, height: header), 10.5, .medium, NSColor(white: 0.85, alpha: 1))
      let down = NSAffineTransform(); down.translateX(by: 0, yBy: header); down.concat()
    }
    let ink = NSColor(white: 0.12, alpha: 1), sub = NSColor(white: 0.36, alpha: 1)
    for (r, k) in zip(g.keys, layout_.keys) {
      NSColor(white: 0.96, alpha: 1).setFill(); NSBezierPath(roundedRect: r, xRadius: 6, yRadius: 6).fill()
      let note = k[1]
      text(k[0], note.isEmpty ? r : NSRect(x: r.minX, y: r.minY + 4, width: r.width, height: 20), 15, .semibold, ink)
      if !note.isEmpty { text(note, NSRect(x: r.minX + 2, y: r.minY + 24, width: r.width - 4, height: 14), 9.5, .regular, sub) }
    }
    for (n, k) in g.panels.enumerated() {
      NSColor(white: 0.27, alpha: 1).setFill(); NSBezierPath(roundedRect: k, xRadius: 6, yRadius: 6).fill()
      for (r, s) in zip(g.actions[n], layout_.knobs[n]) {
        text(s[1].isEmpty ? s[0] : s[1], r, min(11.5, r.height * 0.72, r.width / 5.6), .medium, .white)
      }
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
