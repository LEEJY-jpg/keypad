import AppKit
import KeypadCore

let args = CommandLine.arguments
let app = NSApplication.shared
if args.count == 3, args[1] == "--png" {
  let p = Pad(); p.load(configURL); p.setFrameSize(NSSize(width: p.geo.size.width * 2, height: p.geo.size.height * 2))
  let r = p.bitmapImageRepForCachingDisplay(in: p.bounds)!; p.cacheDisplay(in: p.bounds, to: r)
  try! r.representation(using: .png, properties: [:])!.write(to: URL(fileURLWithPath: args[2])); exit(0)
}
let delegate = App()
app.delegate = delegate
#if DEBUG
if args.contains("--self-test") { startSelfTest(delegate) }
#endif
app.setActivationPolicy(.accessory)
app.run()
