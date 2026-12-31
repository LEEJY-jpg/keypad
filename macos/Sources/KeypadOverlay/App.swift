import AppKit
import KeypadCore

let ud = UserDefaults.standard
// KEYPAD_CFG로 다른 설정 파일을 지정할 수 있다(시험용).
var configURL = ProcessInfo.processInfo.environment["KEYPAD_CFG"].map { URL(fileURLWithPath: $0) }
  ?? FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent("Library/Application Support/KeypadOverlay/keys.json")
let zoomKnob = [["⌘Num+", "↺ 확대"], ["⌘Num0", "● 원래대로"], ["⌘Num-", "↻ 축소"]]

final class KeyPanel: NSPanel { override var canBecomeKey: Bool { true } }

final class App: NSObject, NSApplicationDelegate {
  var quietCombo: String?, quietUntil = Date.distantPast
  func quiet(_ c: String?) { quietCombo = c; quietUntil = Date().addingTimeInterval(0.5) }
  var expected: String?; var verifyAlert: NSAlert?
  func fail(_ t: String, _ m: String) { let a = NSAlert(); a.alertStyle = .warning; a.messageText = t; a.informativeText = m; a.addButton(withTitle: "확인"); a.runModal() }
  func verify(_ s: String, _ place: String) {
    let a = NSAlert(); a.messageText = "\(place): 키패드에서 직접 해 보세요"
    a.informativeText = "\(s) 전송을 마쳤습니다. 실제로 같은 값이 나오는지 확인합니다."
    if mediaTable.contains(where: { $0.symbol == s }) { a.informativeText = "\(s) 전송을 마쳤습니다. 기능이 실행되면 '잘 됩니다'를 누르세요. 입력이 감지되면 자동으로 넘어갑니다."; a.addButton(withTitle: "잘 됩니다") }
    a.addButton(withTitle: "나중에 확인"); expected = s; verifyAlert = a
    let ok = a.runModal() == .OK; expected = nil; verifyAlert = nil
    if ok { let b = NSAlert(); b.messageText = "키패드에 저장됐습니다"; b.informativeText = "\(place)에서 \(s) 입력을 확인했습니다."; b.addButton(withTitle: "확인"); b.runModal() }
  }
  var win: NSPanel!; let pad = Pad()
  var scale: Int { ud.object(forKey: "scale") as? Int ?? 100 }
  var opacity: Int { ud.object(forKey: "opacity") as? Int ?? 100 }
  func applicationDidFinishLaunching(_ n: Notification) {
    pad.load()
    let v = NSScreen.main!.visibleFrame, f = CGFloat(scale) / 100
    let base = pad.geo.size, sz = NSSize(width: base.width * f, height: base.height * f)
    win = KeyPanel(contentRect: NSRect(x: v.maxX - sz.width - 20, y: v.minY + 20, width: sz.width, height: sz.height), styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
    win.hidesOnDeactivate = false; applyLevel()
    win.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary]
    win.isOpaque = false; win.backgroundColor = .clear; win.hasShadow = true
    win.isMovableByWindowBackground = true; win.contentView = pad
    win.alphaValue = CGFloat(opacity) / 100
    if let s = ud.string(forKey: "origin") {
      let r = NSRect(origin: NSPointFromString(s), size: sz)
      if NSScreen.screens.contains(where: { $0.visibleFrame.intersects(r) }) { win.setFrameOrigin(r.origin) }
    }
    NotificationCenter.default.addObserver(forName: NSWindow.didMoveNotification, object: win, queue: .main) { _ in ud.set(NSStringFromPoint(self.win.frame.origin), forKey: "origin") }
    win.orderFrontRegardless()
    NSEvent.addLocalMonitorForEvents(matching: .systemDefined) { [self] e in
      guard let c = mediaName(e) else { return e }
      if c == quietCombo, Date() < quietUntil { quiet(c); return e }
      if NSApp.modalWindow != nil {
        if let s = expected, let a = verifyAlert {
          if c == s { quiet(c); NSApp.stopModal(withCode: .OK) } else { a.informativeText = "\(c) 입력이 들어왔습니다. 기대한 값은 \(s)입니다. 다른 키나 노브 동작이 바뀌었을 수 있으니 나머지도 확인해 주세요."; a.layout() }
        }
      } else if pad.editing, let i = pad.index(named: c) { quiet(c); DispatchQueue.main.async { self.prompt(i) } }
      return e
    }
    NSEvent.addLocalMonitorForEvents(matching: .keyDown) { [self] e in
      if let q = quietCombo, Date() < quietUntil, combo(e) == q { quiet(q); return nil }
      if let w = NSApp.modalWindow {
        if let s = expected, let a = verifyAlert {
          if e.isARepeat { return nil }
          let got = combo(e)
          if got == s { quiet(s); NSApp.stopModal(withCode: .OK) }
          else if e.keyCode == 53 { NSApp.stopModal(withCode: .cancel) }
          else { a.informativeText = "\(got ?? "알 수 없는 키") 입력이 들어왔습니다. 기대한 값은 \(s)입니다. 맞게 조작했는데도 이렇게 나오면 다른 키나 노브 동작이 바뀌었을 수 있으니 나머지도 확인해 주세요."; a.layout() }
          return nil
        }
        if let t = (w.firstResponder as? NSText)?.delegate as? RecorderField {
          if t.record(e) { return nil }
          if e.keyCode == 36 || e.keyCode == 76 { w.defaultButtonCell?.performClick(nil); return nil }
          if e.keyCode == 53 { NSApp.stopModal(withCode: .alertSecondButtonReturn); return nil }
        }
        return e
      }
      guard pad.editing else { return e }
      if e.isARepeat { return nil }
      if e.keyCode == 53 { setEditing(false) } else if let i = pad.index(for: e) { quiet(combo(e)); DispatchQueue.main.async { self.prompt(i) } } else { NSSound.beep() }
      return nil
    }
    let bar = NSMenu(), item = NSMenuItem(), ed = NSMenu(title: "편집")
    for (t, s, k) in [("오려두기", "cut:", "x"), ("복사", "copy:", "c"), ("붙여넣기", "paste:", "v"), ("전체 선택", "selectAll:", "a"), ("실행 취소", "undo:", "z")] { ed.addItem(withTitle: t, action: Selector((s)), keyEquivalent: k) }
    item.submenu = ed; bar.addItem(item); NSApp.mainMenu = bar
  }
  func setEditing(_ on: Bool) {
    if on {
      pad.load(); fit()
      guard pad.valid else { NSSound.beep(); return }
      NSApp.activate(ignoringOtherApps: true); win.makeKeyAndOrderFront(nil)
    }
    pad.editing = on; win.isMovableByWindowBackground = !on
  }
  @objc func toggleEdit() { setEditing(!pad.editing) }
  var pickLabel: RecorderField?, pickNote: NSTextField?, pickOld = ""
  @objc func pickMedia(_ p: NSPopUpButton) {
    guard let v = p.selectedItem?.representedObject as? [String] else { return }
    pickLabel?.abortEditing(); pickLabel?.stringValue = v[0]
    // 설명을 아직 고치지 않았으면 새 기능 이름으로 채움
    if let n = pickNote, n.stringValue == pickOld { n.abortEditing(); n.stringValue = v[1]; pickOld = n.stringValue }
  }
  func save() throws {
    let enc = JSONEncoder(); enc.outputFormatting = [.prettyPrinted, .sortedKeys, .withoutEscapingSlashes]
    try enc.encode(pad.layout_).write(to: configURL, options: .atomic)
  }
  // 배열이나 크기에 맞춰 창 크기를 바꾼다. 오른쪽 아래를 기준으로 하고 화면 밖으로 나가지 않게 한다.
  func fit() {
    let f = CGFloat(scale) / 100, o = win.frame, w = pad.geo.size.width * f, h = pad.geo.size.height * f
    guard abs(o.width - w) > 0.5 || abs(o.height - h) > 0.5 else { return }
    var r = NSRect(x: o.maxX - w, y: o.minY, width: w, height: h)
    if let v = (win.screen ?? NSScreen.main)?.visibleFrame {
      r.origin.x = max(v.minX, min(r.minX, v.maxX - w)); r.origin.y = max(v.minY, min(r.minY, v.maxY - h))
    }
    win.setFrame(r, display: true); pad.needsDisplay = true
  }
  @objc func editLayout() {
    guard NSApp.modalWindow == nil else { return }
    pad.load(); fit(); guard pad.valid else { NSSound.beep(); return }
    NSApp.activate(ignoringOtherApps: true)
    let before = pad.layout_
    if let g = LayoutDialog(before).run() {
      pad.layout_.grid = g
      do { try save() } catch { pad.layout_ = before; NSAlert(error: error).runModal() }
      fit(); pad.needsDisplay = true
    }
    if pad.editing { win.makeKeyAndOrderFront(nil) }
  }
  @objc func restoreKnob(_ item: NSMenuItem) {
    let n = item.tag
    guard NSApp.modalWindow == nil else { return }
    pad.load(); fit(); guard pad.valid, pad.layout_.grid.knobs.indices.contains(n) else { NSSound.beep(); return }
    let name = pad.layout_.grid.knobs.count > 1 ? "노브 \(n + 1)" : "노브"
    NSApp.activate(ignoringOtherApps: true)
    let a = NSAlert(); a.messageText = "\(name): 확대/축소로 되돌릴까요?"
    a.informativeText = "키패드에 저장된 이 노브의 동작 세 개를 바꿉니다.\n왼쪽으로 돌리기: 확대\n누르기: 원래 크기\n오른쪽으로 돌리기: 축소\n다른 키는 그대로입니다."
    a.addButton(withTitle: "되돌리기"); a.addButton(withTitle: "취소").keyEquivalent = "\u{1b}"
    guard a.runModal() == .alertFirstButtonReturn else { return }
    do { try sendToPad((0..<3).flatMap { packets(id: Layout.knobIndex(n, $0) + 1, shortcut: zoomKnob[$0][0])! }) }
    catch { fail("노브를 되돌리지 못했습니다", error.localizedDescription + "\n일부만 바뀌었을 수 있으니 연결을 확인하고 다시 시도해 주세요. 창의 표시는 바꾸지 않았습니다."); return }
    for k in 0..<3 { pad.layout_[Layout.knobIndex(n, k)] = zoomKnob[k] }; pad.needsDisplay = true
    do { try save() } catch { NSAlert(error: error).runModal(); return }
    let b = NSAlert(); b.messageText = "노브에 확대/축소를 다시 저장했습니다"; b.informativeText = "노브를 돌리고 눌러서 잘 되는지 확인해 주세요."; b.addButton(withTitle: "확인"); b.runModal()
  }
  func prompt(_ i: Int) {
    guard NSApp.modalWindow == nil else { return }
    let isKey = i < Grid.maxKeys, old = pad.layout_[i], place = pad.layout_.place(i)
    let a = NSAlert(); a.messageText = place + " 수정"
    a.informativeText = "단축키 칸을 선택하고 키를 누르면 입력됩니다. 아래를 체크하지 않으면 창의 표시만 바뀝니다."
    a.addButton(withTitle: "저장"); a.addButton(withTitle: "취소").keyEquivalent = "\u{1b}"
    let box = NSView(frame: NSRect(x: 0, y: 0, width: 260, height: 124))
    let write = NSButton(checkboxWithTitle: "키패드에도 저장 (실제 단축키 변경)", target: nil, action: nil)
    write.frame = NSRect(x: 0, y: 0, width: 260, height: 20); box.addSubview(write)
    let label = RecorderField(string: old[0]), note = NSTextField(string: old[1])
    for (n, t, y) in [("설명", note, 94), ("단축키", label, 62)] as [(String, NSTextField, CGFloat)] {
      let l = NSTextField(labelWithString: n); l.frame = NSRect(x: 0, y: y + 3, width: 50, height: 18)
      t.frame = NSRect(x: 54, y: y, width: 206, height: 24); box.addSubview(l); box.addSubview(t)
    }
    let pop = NSPopUpButton(frame: NSRect(x: 51, y: 28, width: 212, height: 26), pullsDown: true)
    pop.addItem(withTitle: "볼륨·미디어·확대/축소 고르기")
    for m in mediaTable { pop.addItem(withTitle: m.title); pop.lastItem!.representedObject = [m.symbol, m.title] }
    pop.menu!.addItem(.separator())
    for (t, z) in zip(["확대", "원래 크기", "축소"], zoomKnob) { pop.addItem(withTitle: t); pop.lastItem!.representedObject = [z[0], isKey ? t : z[1]] }
    pop.target = self; pop.action = #selector(pickMedia(_:)); box.addSubview(pop)
    pickLabel = label; pickNote = note; pickOld = note.stringValue
    label.placeholderString = "여기서 단축키를 누르세요"
    a.accessoryView = box; a.window.initialFirstResponder = note
    NSApp.activate(ignoringOtherApps: true)
    if a.runModal() == .alertFirstButtonReturn {
      let before = pad.layout_, wrote = write.state == .on
      if wrote {
        guard let ps = packets(id: pad.layout_.deviceID(i), shortcut: label.stringValue) else { fail("키패드에 저장할 수 없는 단축키입니다", "단축키 칸을 선택하고 원하는 키를 직접 누르거나, 미디어 키를 메뉴에서 골라 주세요. 바뀐 것은 없습니다."); return }
        do { try sendToPad(ps) } catch { fail("키패드에 저장하지 못했습니다", error.localizedDescription + "\n창의 표시는 바꾸지 않았습니다."); return }
      }
      pad.layout_[i] = [label.stringValue, note.stringValue]
      do { try save() } catch { pad.layout_ = before; NSAlert(error: error).runModal() }
      pad.needsDisplay = true
      if wrote { verify(label.stringValue, place) }
    }
    if pad.editing { win.makeKeyAndOrderFront(nil) }
  }
  var mode: Int { ud.object(forKey: "mode") as? Int ?? 1 }
  func applyLevel() {
    switch mode {
    case 2: win.level = .floating
    case 0: win.level = NSWindow.Level(rawValue: Int(CGWindowLevelForKey(.desktopIconWindow)) + 1)
    default: win.level = .normal
    }
  }
  @objc func level(_ i: NSMenuItem) { ud.set(i.tag, forKey: "mode"); applyLevel(); win.orderFrontRegardless() }
  @objc func size(_ i: NSMenuItem) {
    ud.set(i.tag, forKey: "scale"); fit()
  }
  @objc func alpha(_ i: NSMenuItem) { ud.set(i.tag, forKey: "opacity"); win.alphaValue = CGFloat(i.tag) / 100 }
  @objc func edit() { NSWorkspace.shared.open([configURL], withApplicationAt: URL(fileURLWithPath: "/System/Applications/TextEdit.app"), configuration: NSWorkspace.OpenConfiguration()) }
  @objc func reload() { pad.load(); fit() }
  @objc func quit() { NSApp.terminate(nil) }
}
