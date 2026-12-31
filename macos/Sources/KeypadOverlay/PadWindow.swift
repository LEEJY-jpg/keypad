import AppKit
import KeypadCore

// 키패드 하나를 맡은 창
final class PadWindow: NSObject {
  unowned let app: App
  let win: NSPanel, pad = Pad(), file: URL
  private var moved: NSObjectProtocol?
  var index: Int { app.pads.firstIndex { $0 === self }! }
  var info: PadInfo { get { app.infos[index] } set { app.infos[index] = newValue } }
  // 창이 여럿이면 안내에 이름을 붙인다.
  private var prefix: String { app.pads.count > 1 ? info.name + " · " : "" }

  init(_ app: App, _ info: PadInfo, above: PadWindow?) {
    self.app = app; file = configURL.deletingLastPathComponent().appendingPathComponent(info.file)
    pad.load(file)
    let v = NSScreen.main!.visibleFrame, f = CGFloat(app.scale) / 100, sz = NSSize(width: pad.base.width * f, height: pad.base.height * f)
    var at = NSPoint(x: v.maxX - sz.width - 20, y: v.minY + 20)
    if let o = above?.win { let s = o.screen?.visibleFrame ?? v; at = NSPoint(x: max(s.minX, o.frame.maxX - sz.width), y: min(o.frame.maxY + 25, s.maxY - sz.height - 20)) }
    win = KeyPanel(contentRect: NSRect(origin: at, size: sz), styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
    super.init()
    pad.owner = self
    win.isReleasedWhenClosed = false; win.hidesOnDeactivate = false; win.level = app.level
    win.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary]
    win.isOpaque = false; win.backgroundColor = .clear; win.hasShadow = true
    win.isMovableByWindowBackground = true; win.contentView = pad
    win.alphaValue = CGFloat(app.opacity) / 100
    if let s = info.origin {
      let r = NSRect(origin: NSPointFromString(s), size: sz)
      if NSScreen.screens.contains(where: { $0.visibleFrame.intersects(r) }) { win.setFrameOrigin(r.origin) }
    }
    moved = NotificationCenter.default.addObserver(forName: NSWindow.didMoveNotification, object: win, queue: .main) { [weak self] _ in
      guard let self, self.app.pads.contains(where: { $0 === self }) else { return }
      self.info.origin = NSStringFromPoint(self.win.frame.origin)
    }
  }
  func close() { if let m = moved { NotificationCenter.default.removeObserver(m) }; win.close() }

  // 이 창의 키패드에 보낸다. 어느 키패드인지 확실하지 않으면 먼저 묻고, 취소하면 false를 돌려준다.
  private func send(_ ps: [[UInt8]]) throws -> Bool {
    let now = connectedPads()
    if now.isEmpty { throw PadError("키패드가 연결되어 있지 않습니다. USB 케이블을 확인해 주세요.") }
    guard let port = app.infos.knownPort(index, connected: now) ?? choosePort() else { return false }
    try sendToPad(ps, port)
    return true
  }
  private func choosePort() -> UInt32? {
    let me = index, infos = app.infos
    guard let p = PortDialog(name: infos.count > 1 ? info.name : "", owner: { p in infos.indices.first { $0 != me && infos[$0].port == p }.map { infos[$0].name } }).run() else { return nil }
    app.infos.assign(p, to: me)
    return p
  }

  @objc func rename() {
    guard NSApp.modalWindow == nil, let n = app.askName("키패드 이름", "창 위쪽과 안내에 표시됩니다.", info.name, "저장", except: index) else { return }
    info.name = n; app.refreshTitles()
  }
  @objc func resetPort() {
    guard NSApp.modalWindow == nil, choosePort() != nil else { return }
    let a = NSAlert(); a.messageText = "이 창의 키패드를 지정했습니다"; a.informativeText = "앞으로 이 USB 포트에 꽂힌 키패드에 저장합니다. 다른 포트로 옮기면 저장할 때 다시 묻습니다."; a.addButton(withTitle: "확인"); a.runModal()
  }
  @objc func removeSelf() { app.remove(self) }
  @objc func edit() { NSWorkspace.shared.open([file], withApplicationAt: URL(fileURLWithPath: "/System/Applications/TextEdit.app"), configuration: NSWorkspace.OpenConfiguration()) }
  @objc func reload() { pad.load(file); fit() }

  func setEditing(_ on: Bool) {
    if on {
      app.editingPad?.setEditing(false)
      reload()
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
  func save() throws { try app.write(pad.layout_, to: file) }
  // 배열이나 크기에 맞춰 창 크기를 바꾼다. 오른쪽 아래를 기준으로 하고 화면 밖으로 나가지 않게 한다.
  func fit() {
    let f = CGFloat(app.scale) / 100, o = win.frame, w = pad.base.width * f, h = pad.base.height * f
    guard abs(o.width - w) > 0.5 || abs(o.height - h) > 0.5 else { return }
    var r = NSRect(x: o.maxX - w, y: o.minY, width: w, height: h)
    if let v = (win.screen ?? NSScreen.main)?.visibleFrame {
      r.origin.x = max(v.minX, min(r.minX, v.maxX - w)); r.origin.y = max(v.minY, min(r.minY, v.maxY - h))
    }
    win.setFrame(r, display: true); pad.needsDisplay = true
  }
  @objc func editLayout() {
    guard NSApp.modalWindow == nil else { return }
    reload(); guard pad.valid else { NSSound.beep(); return }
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
    reload(); guard pad.valid, pad.layout_.grid.knobs.indices.contains(n) else { NSSound.beep(); return }
    let name = prefix + (pad.layout_.grid.knobs.count > 1 ? "노브 \(n + 1)" : "노브")
    NSApp.activate(ignoringOtherApps: true)
    let a = NSAlert(); a.messageText = "\(name): 확대/축소로 되돌릴까요?"
    a.informativeText = "키패드에 저장된 이 노브의 동작 세 개를 바꿉니다.\n왼쪽으로 돌리기: 확대\n누르기: 원래 크기\n오른쪽으로 돌리기: 축소\n다른 키는 그대로입니다."
    a.addButton(withTitle: "되돌리기"); a.addButton(withTitle: "취소").keyEquivalent = "\u{1b}"
    guard a.runModal() == .alertFirstButtonReturn else { return }
    do { guard try send((0..<3).flatMap { packets(id: Layout.knobIndex(n, $0) + 1, shortcut: zoomKnob[$0][0])! }) else { return } }
    catch { app.fail("노브를 되돌리지 못했습니다", error.localizedDescription + "\n일부만 바뀌었을 수 있으니 연결을 확인하고 다시 시도해 주세요. 창의 표시는 바꾸지 않았습니다."); return }
    for k in 0..<3 { pad.layout_[Layout.knobIndex(n, k)] = zoomKnob[k] }; pad.needsDisplay = true
    do { try save() } catch { NSAlert(error: error).runModal(); return }
    let b = NSAlert(); b.messageText = "노브에 확대/축소를 다시 저장했습니다"; b.informativeText = "노브를 돌리고 눌러서 잘 되는지 확인해 주세요."; b.addButton(withTitle: "확인"); b.runModal()
  }
  func prompt(_ i: Int) {
    guard NSApp.modalWindow == nil else { return }
    let isKey = i < Grid.maxKeys, old = pad.layout_[i], place = prefix + pad.layout_.place(i)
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
        guard let ps = packets(id: pad.layout_.deviceID(i), shortcut: label.stringValue) else { app.fail("키패드에 저장할 수 없는 단축키입니다", "단축키 칸을 선택하고 원하는 키를 직접 누르거나, 미디어 키를 메뉴에서 골라 주세요. 바뀐 것은 없습니다."); return }
        do { guard try send(ps) else { return } } catch { app.fail("키패드에 저장하지 못했습니다", error.localizedDescription + "\n창의 표시는 바꾸지 않았습니다."); return }
      }
      pad.layout_[i] = [label.stringValue, note.stringValue]
      do { try save() } catch { pad.layout_ = before; NSAlert(error: error).runModal() }
      pad.needsDisplay = true
      if wrote { app.verify(label.stringValue, place) }
    }
    if pad.editing { win.makeKeyAndOrderFront(nil) }
  }
}
