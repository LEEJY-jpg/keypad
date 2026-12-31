// 아이콘을 그린다. assets 폴더에서 실행:
//   swift make-icon.swift && iconutil -c icns KeypadOverlay.iconset -o KeypadOverlay.icns
import AppKit
func c(_ h: Int, _ a: CGFloat = 1) -> NSColor { NSColor(srgbRed: CGFloat(h >> 16 & 255)/255, green: CGFloat(h >> 8 & 255)/255, blue: CGFloat(h & 255)/255, alpha: a) }
func rr(_ r: NSRect, _ k: CGFloat) -> NSBezierPath { NSBezierPath(roundedRect: r, xRadius: k, yRadius: k) }
func shadow(_ y: CGFloat, _ b: CGFloat, _ a: CGFloat, _ px: CGFloat, _ f: () -> Void) {
  NSGraphicsContext.saveGraphicsState(); let s = NSShadow(); s.shadowOffset = NSSize(width: 0, height: -y*px/1024); s.shadowBlurRadius = b*px/1024; s.shadowColor = NSColor.black.withAlphaComponent(a); s.set(); f(); NSGraphicsContext.restoreGraphicsState()
}
func draw(_ px: Int) -> NSBitmapImageRep {
  let r = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: px, pixelsHigh: px, bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
  NSGraphicsContext.saveGraphicsState(); NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: r)
  let p = CGFloat(px), t = NSAffineTransform(); t.scale(by: p/1024); t.concat()
  let bg = rr(NSRect(x: 100, y: 100, width: 824, height: 824), 186)
  shadow(10, 22, 0.3, p) { c(0x1F6F78).setFill(); bg.fill() }
  NSGradient(starting: c(0x2E8C93), ending: c(0x17525C))!.draw(in: bg, angle: -90)
  let pad = rr(NSRect(x: 156, y: 306, width: 712, height: 412), 62)
  shadow(16, 34, 0.4, p) { c(0x23272B).setFill(); pad.fill() }
  for row in 0..<2 { for col in 0..<3 {
    let k = NSRect(x: 190 + CGFloat(col)*154, y: 340 + CGFloat(row)*178, width: 136, height: 166)
    c(0xC3C8CC).setFill(); rr(k, 28).fill()
    c(0xFAFAF8).setFill(); rr(NSRect(x: k.minX + 8, y: k.minY + 28, width: k.width - 16, height: k.height - 34), 22).fill()
  } }
  let o = NSRect(x: 660, y: 424, width: 176, height: 176)
  shadow(10, 20, 0.5, p) { c(0x9AA1A7).setFill(); NSBezierPath(ovalIn: o).fill() }
  NSGradient(starting: c(0xF1F3F4), ending: c(0x9FA6AC))!.draw(in: NSBezierPath(ovalIn: o.insetBy(dx: 12, dy: 12)), angle: -60)
  c(0x23272B).setFill(); rr(NSRect(x: 739, y: 528, width: 18, height: 50), 9).fill()
  NSGraphicsContext.restoreGraphicsState(); return r
}
try! FileManager.default.createDirectory(atPath: "KeypadOverlay.iconset", withIntermediateDirectories: true)
for s in [16, 32, 128, 256, 512] { for k in [1, 2] {
  try! draw(s*k).representation(using: .png, properties: [:])!.write(to: URL(fileURLWithPath: "KeypadOverlay.iconset/icon_\(s)x\(s)\(k == 2 ? "@2x" : "").png"))
} }
// 크기별 미리보기
let v = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: 860, pixelsHigh: 512, bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: v); c(0xE9EAEC).setFill(); NSRect(x: 0, y: 0, width: 860, height: 512).fill()
draw(512).draw(in: NSRect(x: 0, y: 0, width: 512, height: 512)); draw(128).draw(in: NSRect(x: 560, y: 300, width: 128, height: 128)); draw(64).draw(in: NSRect(x: 560, y: 180, width: 64, height: 64)); draw(32).draw(in: NSRect(x: 660, y: 196, width: 32, height: 32)); draw(16).draw(in: NSRect(x: 730, y: 204, width: 16, height: 16))
NSGraphicsContext.current!.flushGraphics()
try! v.representation(using: .png, properties: [:])!.write(to: URL(fileURLWithPath: "preview.png"))
