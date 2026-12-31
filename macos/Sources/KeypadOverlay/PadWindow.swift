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
    win.isReleasedWhenClosed = false; win.hidesOnDeactivate = false; win.allowsToolTipsWhenApplicationIsInactive = true; win.level = app.level
    win.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary]
    win.isOpaque = false; win.backgroundColor = .clear; win.hasShadow = true
    win.isMovableByWindowBackground = true; win.contentView = pad
    pad.backAlpha = CGFloat(app.opacity) / 100; pad.showKeys = app.showKeys; pad.white = info.cap == "white"
    if let s = info.origin {
      let r = NSRect(origin: NSPointFromString(s), size: sz)
      // 새 버전에서 창이 커졌거나 화면이 바뀌었어도 화면 안에 다 보이게 한다.
      if let s = NSScreen.screens.map(\.visibleFrame).filter({ $0.intersects(r) }).max(by: { $0.intersection(r).area < $1.intersection(r).area }) { win.setFrameOrigin(r.moved(into: s).origin) }
    }
    moved = NotificationCenter.default.addObserver(forName: NSWindow.didMoveNotification, object: win, queue: .main) { [weak self] _ in
      guard let self, !self.pad.editing, self.app.pads.contains(where: { $0 === self }) else { return }
      self.info.origin = NSStringFromPoint(self.win.frame.origin)
    }
  }
  func close() { if let m = moved { NotificationCenter.default.removeObserver(m) }; win.close() }

  // ---- 키패드에 저장한 값
  private var sent: [Int: String] { app.pads.firstIndex { $0 === self }.flatMap { app.infos[$0].sent } ?? [:] }
  var filling: Bool { app.fill?.owner === self }
  var unsent: [Int] { pad.valid && !filling ? pad.layout_.unsent(sent) : [] }
  // 처음 쓰는 버전에서는 지금 표시가 키패드와 같다고 보고 시작한다.
  func rememberFirst() { if pad.valid, info.sent == nil { info.sent = pad.layout_.asSent }; changed() }
  func changed() { pad.needsDisplay = true; pad.updateButtons() }
  func status(_ i: Int) -> (String, Bool) {
    let l = pad.layout_, was = sent[l.deviceID(i)].map { Shortcut(neutral: $0)?.display ?? $0 }
    guard let now = l.neutral(i) else {
      if !l[i].shortcut.isEmpty { return ("키패드에 저장할 수 없는 단축키입니다", true) }
      return (was.map { "키패드에는 \($0)이(가) 그대로 남아 있습니다" } ?? "단축키가 없습니다", false)
    }
    if now == sent[l.deviceID(i)] { return ("키패드에 저장된 값과 같습니다", false) }
    return (was.map { "아직 보내지 않음 · 키패드에는 \($0)" } ?? "아직 키패드에 보내지 않았습니다", true)
  }

  // 이 창의 키패드에 칸마다 하나씩 보내고 기록한다. 어느 키패드인지 확실하지 않으면 먼저 묻고, 취소하면 false를 돌려준다.
  private func send(_ list: [(id: Int, shortcut: String)]) throws -> Bool {
    let now = connectedPads()
    if now.isEmpty { throw PadError("키패드가 연결되어 있지 않습니다. USB 케이블을 확인해 주세요.") }
    guard let port = app.infos.knownPort(index, connected: now) ?? choosePort() else { return false }
    defer { changed() }
    for x in list {
      guard let ps = packets(id: x.id, shortcut: x.shortcut) else { throw PadError("\(x.shortcut)은(는) 키패드에 저장할 수 없습니다.") }
      // 도중에 실패하면 이 칸에 무엇이 남았는지 알 수 없다.
      info.sent?[x.id] = nil
      try sendToPad(ps, port)
      info.sent?[x.id] = Shortcut(display: x.shortcut)?.neutral
    }
    return true
  }
  @objc func sendAll() {
    guard NSApp.modalWindow == nil, !filling else { return }
    app.editor?.finish(save: true)
    let l = pad.layout_, list = unsent
    guard !list.isEmpty else { return }
    NSApp.activate(ignoringOtherApps: true)
    do { guard try send(list.map { (l.deviceID($0), l[$0].shortcut) }) else { return } }
    catch {
      let left = unsent.count, done = list.count - left
      app.fail("키패드에 저장하지 못했습니다", error.localizedDescription + (done > 0 ? "\n\(done)개는 저장했고 \(left)개가 남았습니다." : "") + "\n남은 키는 점으로 표시되어 있습니다. 연결을 확인하고 다시 보내 주세요."); return
    }
    app.verify(list.map { (prefix + l.place($0), l[$0].shortcut) })
    if pad.editing { win.makeKeyAndOrderFront(nil) }
  }
  @objc func markSame() {
    guard NSApp.modalWindow == nil else { return }
    app.editor?.finish(save: true)
    let a = NSAlert(); a.messageText = "지금 표시가 키패드와 이미 같나요?"
    a.informativeText = "키를 직접 눌러 확인했을 때만 고르세요. 점 \(unsent.count)개를 지우고, 키패드에는 아무것도 보내지 않습니다."
    a.addButton(withTitle: "이미 같습니다"); a.addButton(withTitle: "취소").keyEquivalent = "\u{1b}"
    NSApp.activate(ignoringOtherApps: true)
    if a.runModal() == .alertFirstButtonReturn { info.sent = (info.sent ?? [:]).merging(pad.layout_.asSent) { $1 }; changed() }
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
  func setWhite(_ on: Bool) { info.cap = on ? "white" : nil; pad.white = on }
  @objc func resetPort() {
    guard NSApp.modalWindow == nil, choosePort() != nil else { return }
    let a = NSAlert(); a.messageText = "이 창의 키패드를 지정했습니다"; a.informativeText = "앞으로 이 USB 포트에 꽂힌 키패드에 저장합니다. 다른 포트로 옮기면 저장할 때 다시 묻습니다."; a.addButton(withTitle: "확인"); a.runModal()
  }
  @objc func openSettings() { app.editor?.finish(save: true); app.settings.show(self) }
  @objc func removeSelf() { app.remove(self) }
  @objc func edit() { NSWorkspace.shared.open([file], withApplicationAt: URL(fileURLWithPath: "/System/Applications/TextEdit.app"), configuration: NSWorkspace.OpenConfiguration()) }
  @objc func reload() { app.editor?.finish(save: true); if filling { app.fill?.finish(save: false) }; pad.load(file); fit(); rememberFirst() }

  // 편집 모드에서는 아래에 버튼 줄이 생긴다. 위쪽을 기준으로 늘리고, 화면에 맞추느라 올린 만큼은 끝날 때 되돌린다.
  private var lift: CGFloat = 0
  func setEditing(_ on: Bool) {
    guard on != pad.editing else { return }
    if on {
      app.editingPad?.setEditing(false)
      reload()
      guard pad.valid else { NSSound.beep(); return }
      NSApp.activate(ignoringOtherApps: true)
      pad.editing = true; win.isMovableByWindowBackground = false
      let want = win.frame.maxY - pad.base.height * CGFloat(app.scale) / 100
      fit(top: true); lift = win.frame.minY - want
      win.level = max(app.level, .floating); win.makeKeyAndOrderFront(nil)
    } else {
      app.editor?.finish(save: true)
      if filling { app.fill?.finish(save: false) }
      guard pad.editing else { return }
      pad.editing = false; win.isMovableByWindowBackground = true
      fit(top: true, down: lift); lift = 0
      win.level = app.level; win.orderFrontRegardless()
    }
  }
  @objc func toggleEdit() { if pad.editing { endEditing() } else { setEditing(true) } }
  // 사용자가 편집을 끝낼 때. 보내지 않은 키가 있으면 먼저 알린다. 다 보내지 못하면 편집 모드에 그대로 둔다.
  func endEditing() {
    guard pad.editing, NSApp.modalWindow == nil else { return }
    app.editor?.finish(save: true)
    let n = unsent.count
    if n > 0 {
      let a = NSAlert(); a.messageText = prefix + "\(n)개를 아직 보내지 않았습니다"
      a.informativeText = "지금 키패드를 누르면 배열 창의 표시와 다르게 동작합니다. 나중에 보내도 바꾼 내용은 남아 있습니다."
      a.addButton(withTitle: "보내기"); a.addButton(withTitle: "나중에").keyEquivalent = "\u{1b}"
      NSApp.activate(ignoringOtherApps: true)
      if a.runModal() == .alertFirstButtonReturn { sendAll(); guard unsent.isEmpty else { return } }
    }
    setEditing(false)
  }
  func save() throws { try app.write(pad.layout_, to: file) }
  // 배열이나 크기에 맞춰 창 크기를 바꾼다. 오른쪽 아래를 기준으로 하고 화면 밖으로 나가지 않게 한다.
  func fit(top: Bool = false, down: CGFloat = 0) {
    let f = CGFloat(app.scale) / 100, o = win.frame, w = pad.base.width * f, h = pad.base.height * f
    guard abs(o.width - w) > 0.5 || abs(o.height - h) > 0.5 else { return }
    var r = NSRect(x: o.maxX - w, y: top ? o.maxY - h - down : o.minY, width: w, height: h)
    if let v = (win.screen ?? NSScreen.main)?.visibleFrame { r = r.moved(into: v) }
    win.setFrame(r, display: true); pad.needsDisplay = true
  }
  @objc func editLayout() {
    guard NSApp.modalWindow == nil else { return }
    reload(); guard pad.valid else { NSSound.beep(); return }
    NSApp.activate(ignoringOtherApps: true)
    let before = pad.layout_
    if let g = LayoutDialog(before, white: pad.white).run() {
      pad.layout_.grid = g
      do { try save() } catch { pad.layout_ = before; NSAlert(error: error).runModal() }
      fit(); changed()
    }
    if pad.editing { win.makeKeyAndOrderFront(nil) }
  }
  func restoreKnob(_ n: Int) {
    guard NSApp.modalWindow == nil else { return }
    reload(); guard pad.valid, pad.layout_.grid.knobs.indices.contains(n) else { NSSound.beep(); return }
    let name = prefix + (pad.layout_.grid.knobs.count > 1 ? "노브 \(n + 1)" : "노브")
    NSApp.activate(ignoringOtherApps: true)
    let a = NSAlert(); a.messageText = "\(name): 확대/축소로 되돌릴까요?"
    a.informativeText = "키패드에 저장된 이 노브의 동작 세 개를 바꿉니다.\n왼쪽으로 돌리기: 확대\n누르기: 원래 크기\n오른쪽으로 돌리기: 축소\n다른 키는 그대로입니다."
    a.addButton(withTitle: "되돌리기"); a.addButton(withTitle: "취소").keyEquivalent = "\u{1b}"
    guard a.runModal() == .alertFirstButtonReturn else { return }
    do { guard try send((0..<3).map { (Layout.knobIndex(n, $0) + 1, zoomKnob[$0].shortcut) }) else { return } }
    catch { app.fail("노브를 되돌리지 못했습니다", error.localizedDescription + "\n일부만 바뀌었을 수 있으니 연결을 확인하고 다시 시도해 주세요. 창의 표시는 바꾸지 않았습니다."); return }
    for k in 0..<3 { pad.layout_[Layout.knobIndex(n, k)] = zoomKnob[k] }; changed()
    do { try save() } catch { NSAlert(error: error).runModal(); return }
    let b = NSAlert(); b.messageText = "노브에 확대/축소를 다시 저장했습니다"; b.informativeText = "노브를 돌리고 눌러서 잘 되는지 확인해 주세요."; b.addButton(withTitle: "확인"); b.runModal()
  }
  // 칸 하나의 편집창을 연다.
  func prompt(_ i: Int) {
    guard NSApp.modalWindow == nil else { return }
    app.editor?.finish(save: true)
    setEditing(true)
    guard pad.editing, pad.layout_.visible.contains(i) else { return }
    let e = Editor(self, i, place: prefix + pad.layout_.place(i)); app.editor = e; e.show()
  }
  // ---- 키를 차례로 눌러 채우기
  @objc func startFill() {
    guard NSApp.modalWindow == nil else { return }
    app.editor?.finish(save: true); app.fill?.finish(save: false)
    let was = pad.editing
    setEditing(true); guard pad.editing else { return }
    app.settings.window.close()
    let f = Fill(self, name: prefix, wasEditing: was); app.fill = f; changed(); f.show()
  }
  func filled(_ s: FillSession?, old: Layout, keepEditing: Bool) {
    pad.layout_ = s?.layout ?? old
    if let s {
      do { try save(); info.sent = (info.sent ?? [:]).merging(s.sent) { $1 }; info.asked = true } catch { pad.layout_ = old; NSAlert(error: error).runModal() }
    }
    changed()
    if keepEditing { win.makeKeyAndOrderFront(nil) } else { setEditing(false) }
  }
  @objc func promptItem(_ m: NSMenuItem) { prompt(m.tag) }
  func apply(_ i: Int, _ new: Cell, from old: Cell) {
    pad.layout_[i] = new
    if new != old { do { try save() } catch { pad.layout_[i] = old; NSAlert(error: error).runModal() } }
    changed()
  }
  func swap(_ a: Int, _ b: Int) {
    pad.layout_.swap(a, b)
    do { try save() } catch { pad.layout_.swap(a, b); NSAlert(error: error).runModal() }
    changed()
  }
}
