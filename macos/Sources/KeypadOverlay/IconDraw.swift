import AppKit
import KeypadCore

func symbolImage(_ name: String, _ size: CGFloat, _ color: NSColor? = nil) -> NSImage? {
  var c = NSImage.SymbolConfiguration(pointSize: size, weight: .medium)
  if let color { c = c.applying(.init(paletteColors: [color])) }
  return NSImage(systemSymbolName: name, accessibilityDescription: nil)?.withSymbolConfiguration(c)
}

extension Icon {
  // 가운데를 맞춰 그린다. size는 그림의 대략적인 높이
  func draw(in r: NSRect, _ size: CGFloat, _ color: NSColor) {
    switch self {
    case .symbol(let d): drawSymbol(d.symbol, in: r, size, color)
    case .text(let s): drawText(s, r, size, .semibold, color, min: 7)
    }
  }
}

func drawSymbol(_ name: String, in r: NSRect, _ size: CGFloat, _ color: NSColor) {
  guard let i = symbolImage(name, size, color) else { return }
  let f = min(1, r.width / i.size.width, r.height / i.size.height), s = NSSize(width: i.size.width * f, height: i.size.height * f)
  i.draw(in: NSRect(x: r.midX - s.width / 2, y: r.midY - s.height / 2, width: s.width, height: s.height), from: .zero, operation: .sourceOver, fraction: 1, respectFlipped: true, hints: nil)
}

// 넘치면 min까지 줄이고, 그래도 넘치면 끝을 줄임표로 자른다.
func drawText(_ s: String, _ r: NSRect, _ size: CGFloat, _ weight: NSFont.Weight, _ color: NSColor, min least: CGFloat, align: NSTextAlignment = .center) {
  guard !s.isEmpty else { return }
  let p = NSMutableParagraphStyle(); p.alignment = align; p.lineBreakMode = .byTruncatingTail
  let make = { (z: CGFloat) in NSAttributedString(string: s, attributes: [.font: NSFont.systemFont(ofSize: z, weight: weight), .foregroundColor: color, .paragraphStyle: p]) }
  var a = make(size)
  if a.size().width > r.width { a = make(max(least, size * r.width / a.size().width * 0.98)) }
  let h = a.size().height
  a.draw(with: NSRect(x: r.minX, y: r.midY - h / 2, width: r.width, height: h), options: [.usesLineFragmentOrigin, .truncatesLastVisibleLine])
}
