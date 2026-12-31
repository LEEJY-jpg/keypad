import AppKit
import KeypadCore

let base = NSSize(width: 268, height: 104)

// 키패드 배열 그림과 우클릭 메뉴
final class Pad: NSView {
  var editing = false { didSet { needsDisplay = true } }
  var valid = true
  func cell(_ i: Int) -> NSRect {
    i < 6 ? NSRect(x: 8 + CGFloat(i % 3) * 60, y: 8 + CGFloat(i / 3) * 46, width: 56, height: 42)
          : NSRect(x: 192, y: 14 + CGFloat(i - 6) * 25.5, width: 66, height: 25)
  }
  // 0-5: 키, 6-8: 노브
  func index(at p: NSPoint) -> Int? {
    let f = base.width / bounds.width, q = NSPoint(x: p.x * f, y: p.y * f)
    return (0..<(6 + min(3, layout_.knob.count))).first { ($0 >= 6 || $0 < layout_.keys.count) && cell($0).contains(q) }
  }
  func index(for e: NSEvent) -> Int? { combo(e).flatMap { index(named: $0) } }
  func index(named c: String) -> Int? {
    let hit: ([String]) -> Bool = { ($0.first ?? "").replacingOccurrences(of: " ", with: "") == c.replacingOccurrences(of: " ", with: "") }
    return layout_.keys.prefix(6).firstIndex(where: hit) ?? layout_.knob.prefix(3).firstIndex(where: hit).map { $0 + 6 }
  }
  override func mouseDown(with e: NSEvent) {
    guard editing else { return super.mouseDown(with: e) }
    if let i = index(at: convert(e.locationInWindow, from: nil)) { (NSApp.delegate as! App).prompt(i) }
  }
  var layout_ = Layout(keys: [], knob: [])
  override var isFlipped: Bool { true }
  override var mouseDownCanMoveWindow: Bool { !editing }
  override func acceptsFirstMouse(for e: NSEvent?) -> Bool { true }
  func load() {
    do { layout_ = try JSONDecoder().decode(Layout.self, from: Data(contentsOf: configURL)); valid = true }
    catch { valid = false; layout_ = Layout(keys: [["오류", "keys.json"]], knob: [["", "형식 확인"]]) }
    needsDisplay = true
  }
  func text(_ s: String, _ r: NSRect, _ size: CGFloat, _ w: NSFont.Weight, _ c: NSColor) {
    let p = NSMutableParagraphStyle(); p.alignment = .center; p.lineBreakMode = .byTruncatingTail
    let a = NSAttributedString(string: s, attributes: [.font: NSFont.systemFont(ofSize: size, weight: w), .foregroundColor: c, .paragraphStyle: p])
    let h = a.size().height
    a.draw(with: NSRect(x: r.minX, y: r.midY - h/2, width: r.width, height: h), options: [.usesLineFragmentOrigin, .truncatesLastVisibleLine])
  }
  override func draw(_ d: NSRect) {
    let t = NSAffineTransform(); t.scale(by: bounds.width / base.width); t.concat()
    NSColor(white: 0.13, alpha: 0.94).setFill()
    NSBezierPath(roundedRect: NSRect(origin: .zero, size: base), xRadius: 12, yRadius: 12).fill()
    if editing {
      NSColor.systemOrange.setStroke()
      let o = NSBezierPath(roundedRect: NSRect(origin: .zero, size: base).insetBy(dx: 2, dy: 2), xRadius: 10, yRadius: 10); o.lineWidth = 3; o.stroke()
    }
    let ink = NSColor(white: 0.12, alpha: 1), sub = NSColor(white: 0.36, alpha: 1)
    for (i, k) in layout_.keys.prefix(6).enumerated() {
      let r = NSRect(x: 8 + CGFloat(i % 3) * 60, y: 8 + CGFloat(i / 3) * 46, width: 56, height: 42)
      NSColor(white: 0.96, alpha: 1).setFill(); NSBezierPath(roundedRect: r, xRadius: 6, yRadius: 6).fill()
      let note = k.count > 1 ? k[1] : ""
      text(k.first ?? "", note.isEmpty ? r : NSRect(x: r.minX, y: r.minY + 4, width: r.width, height: 20), 15, .semibold, ink)
      if !note.isEmpty { text(note, NSRect(x: r.minX + 2, y: r.minY + 24, width: r.width - 4, height: 14), 9.5, .regular, sub) }
    }
    let k = NSRect(x: 190, y: 8, width: 70, height: 88)
    NSColor(white: 0.27, alpha: 1).setFill(); NSBezierPath(roundedRect: k, xRadius: 6, yRadius: 6).fill()
    for (i, s) in layout_.knob.prefix(3).enumerated() {
      text(s.count > 1 && !s[1].isEmpty ? s[1] : s.first ?? "", NSRect(x: k.minX + 2, y: k.minY + 6 + CGFloat(i) * 25.5, width: k.width - 4, height: 25), 11.5, .medium, .white)
    }
  }
  override func menu(for e: NSEvent) -> NSMenu? {
    let m = NSMenu(); let d = NSApp.delegate as! App
    func add(_ t: String, _ s: Selector, _ tag: Int = 0, _ on: Bool = false) { let i = m.addItem(withTitle: t, action: s, keyEquivalent: ""); i.target = d; i.tag = tag; i.state = on ? .on : .off }
    for (t, v) in [("작게", 80), ("보통", 100), ("크게", 140)] { add(t, #selector(App.size(_:)), v, d.scale == v) }
    m.addItem(.separator())
    for v in [100, 80, 60] { add("불투명도 \(v)%", #selector(App.alpha(_:)), v, d.opacity == v) }
    m.addItem(.separator())
    for (t, v) in [("항상 위", 2), ("일반 창처럼 (가려짐)", 1), ("바탕화면에 붙이기 (맨 아래)", 0)] { add(t, #selector(App.level(_:)), v, d.mode == v) }
    m.addItem(.separator())
    add("편집 모드", #selector(App.toggleEdit), 0, editing); add("노브를 확대/축소로 되돌리기…", #selector(App.restoreKnob)); add("파일로 편집", #selector(App.edit)); add("다시 불러오기", #selector(App.reload))
    m.addItem(.separator()); add("종료", #selector(App.quit))
    return m
  }
}
