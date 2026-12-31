import AppKit
import KeypadCore

// 자체 시험에서 임시 저장소로 바꿔 끼운다.
var ud = UserDefaults.standard
var autoOffer = true
var discard: (URL) throws -> Void = { try FileManager.default.trashItem(at: $0, resultingItemURL: nil) }
// 첫 창의 설정 파일. 다른 창의 파일도 같은 폴더에 둔다. KEYPAD_CFG로 다른 설정 파일을 지정할 수 있다(시험용).
var configURL = ProcessInfo.processInfo.environment["KEYPAD_CFG"].map { URL(fileURLWithPath: $0) }
  ?? FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent("Library/Application Support/KeypadOverlay/keys.json")
let zoomKnob: [Cell] = [["⌘Num+", "확대"], ["⌘Num0", "원래 크기"], ["⌘Num-", "축소"]]

final class KeyPanel: NSPanel { override var canBecomeKey: Bool { true } }

final class App: NSObject, NSApplicationDelegate, NSMenuDelegate {
  var quietCombo: String?, quietUntil = Date.distantPast
  func quiet(_ c: String?) { quietCombo = c; quietUntil = Date().addingTimeInterval(0.5) }
  var editor: Editor?, fill: Fill?
  func fail(_ t: String, _ m: String) { let a = NSAlert(); a.alertStyle = .warning; a.messageText = t; a.informativeText = m; a.addButton(withTitle: "확인"); a.runModal() }

  // ---- 보낸 뒤 직접 눌러 확인
  private var checks: [(place: String, shortcut: String, ok: Bool)] = [], verifyAlert: NSAlert?
  private func checkText(_ extra: String = "") -> String {
    (checks.map { ($0.ok ? "✓ " : "○ ") + $0.place + ": " + $0.shortcut } + ["", extra.isEmpty ? "누른 값이 맞으면 ✓로 바뀝니다." : extra]).joined(separator: "\n")
  }
  func verify(_ list: [(String, String)]) {
    checks = list.map { ($0.0, $0.1, false) }
    let a = NSAlert(); a.messageText = list.count == 1 ? "키패드에서 직접 해 보세요" : "바뀐 \(list.count)개를 키패드에서 하나씩 해 보세요"
    a.informativeText = checkText()
    if list.contains(where: { x in mediaTable.contains { $0.symbol == x.1 } }) { a.informativeText = checkText("미디어 키는 입력이 감지되지 않을 수 있습니다. 기능이 모두 실행되면 '잘 됩니다'를 누르세요."); a.addButton(withTitle: "잘 됩니다") }
    a.addButton(withTitle: "나중에 확인"); verifyAlert = a
    let ok = a.runModal() == .OK; verifyAlert = nil; checks = []
    if ok { let b = NSAlert(); b.messageText = "키패드에 저장됐습니다"; b.informativeText = "\(list.count)개 모두 맞는 입력을 확인했습니다."; b.addButton(withTitle: "확인"); b.runModal() }
  }
  // ---- 키패드에서 들어온 키
  // 키 하나에서 여러 키가 이어서 나올 수 있어, 이을 수 있는 키는 잠깐 모았다가 한 번에 넘긴다.
  private var burst: [Shortcut] = [], burstTimer: Timer?
  private func collect(_ c: String?) {
    guard let s = c.flatMap({ Shortcut(display: $0) }), s.canChain else { flush(); deliver(c); return }
    burst.append(s); burstTimer?.invalidate()
    if burst.count == Shortcut.maxStrokes { flush(); return }
    let t = Timer(timeInterval: 0.25, repeats: false) { [weak self] _ in self?.flush() }
    burstTimer = t; RunLoop.main.add(t, forMode: .common)
  }
  private func flush() {
    burstTimer?.invalidate(); burstTimer = nil
    let l = burst; burst = []
    if let s = Shortcut(strokes: l) { deliver(s.display) }
  }
  private func deliver(_ c: String?) {
    if NSApp.modalWindow != nil { saw(c); return }
    if let f = fill { f.got(c); return }
    guard editor == nil, let p = editingPad else { return }
    if let c, let i = p.pad.index(named: c) { quiet(c); DispatchQueue.main.async { p.prompt(i) } } else { NSSound.beep() }
  }
  private func saw(_ c: String?) {
    guard let a = verifyAlert else { return }
    if let i = checks.firstIndex(where: { !$0.ok && $0.shortcut == c }) {
      checks[i].ok = true; quiet(c)
      if checks.allSatisfy(\.ok) { NSApp.stopModal(withCode: .OK) } else { a.informativeText = checkText() }
    } else if !checks.contains(where: { $0.shortcut == c }) {
      a.informativeText = checkText("\(c ?? "알 수 없는 키") 입력이 들어왔습니다. 맞게 눌렀는데도 이렇게 나오면 다른 자리에 저장됐을 수 있으니 나머지 키도 확인해 주세요.")
    }
    a.layout()
  }
  // infos와 pads는 순서가 같다.
  var infos: [PadInfo] = [] { didSet { if let d = try? JSONEncoder().encode(infos) { ud.set(d, forKey: "pads") } } }
  var pads: [PadWindow] = []
  var editingPad: PadWindow? { pads.first { $0.pad.editing } }
  var scale: Int { ud.object(forKey: "scale") as? Int ?? 100 }
  var opacity: Int { ud.object(forKey: "opacity") as? Int ?? 100 }
  var showKeys: Bool { ud.object(forKey: "showKeys") as? Bool ?? true }
  func applicationDidFinishLaunching(_ n: Notification) {
    let saved = ud.data(forKey: "pads").flatMap { try? JSONDecoder().decode([PadInfo].self, from: $0) } ?? []
    infos = saved.isEmpty ? [PadInfo(file: configURL.lastPathComponent, origin: ud.string(forKey: "origin"))] : saved
    for i in infos { startBlank(i); open(i) }
    refreshTitles()
    if autoOffer { DispatchQueue.main.async { self.watch() } }
    NSEvent.addLocalMonitorForEvents(matching: .systemDefined) { [self] e in
      guard let c = mediaName(e) else { return e }
      if c == quietCombo, Date() < quietUntil { quiet(c); return e }
      if NSApp.modalWindow != nil { saw(c) }
      else if let f = fill { f.got(c) }
      else if editor == nil, let p = editingPad, let i = p.pad.index(named: c) { quiet(c); DispatchQueue.main.async { p.prompt(i) } }
      return e
    }
    NSEvent.addLocalMonitorForEvents(matching: .keyDown) { [self] e in
      if let q = quietCombo, Date() < quietUntil, combo(e) == q { quiet(q); return nil }
      if NSApp.modalWindow != nil {
        // Esc를 누르고 있어도 방금 뜬 안내창이 바로 닫히지 않게 한다.
        guard verifyAlert != nil else { return e.isARepeat && e.keyCode == 53 ? nil : e }
        if e.isARepeat { return nil }
        let c = combo(e)
        if e.keyCode == 53, !checks.contains(where: { $0.shortcut == c }) { NSApp.stopModal(withCode: .cancel) } else { collect(c) }
        return nil
      }
      if let d = editor, e.window !== settings.window { return d.handle(e) ? nil : e }
      if e.window === settings.window { return settings.handle(e) ? nil : e }
      if fill != nil {
        if e.isARepeat { return nil }
        // ⌘Esc 같은 조합은 취소가 아니라 저장할 수 없는 키로 안내한다. 모으던 키는 묻기 전에 먼저 넣는다.
        if e.keyCode == 53, e.modifierFlags.isDisjoint(with: [.control, .option, .shift, .command]) { flush(); DispatchQueue.main.async { self.fill?.escape() } } else { collect(combo(e)) }
        return nil
      }
      guard let p = editingPad else { return e }
      if e.isARepeat { return nil }
      if e.keyCode == 53 { DispatchQueue.main.async { p.endEditing() } } else { collect(combo(e)) }
      return nil
    }
    let s = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength), menu = NSMenu()
    s.button?.image = NSImage(systemSymbolName: "square.grid.3x2", accessibilityDescription: "키패드 배열 창"); s.button?.toolTip = "키패드 배열 창"
    menu.delegate = self; menu.autoenablesItems = false; s.menu = menu; statusItem = s
    let bar = NSMenu(), item = NSMenuItem(), ed = NSMenu(title: "편집")
    for (t, s, k) in [("오려두기", "cut:", "x"), ("복사", "copy:", "c"), ("붙여넣기", "paste:", "v"), ("전체 선택", "selectAll:", "a"), ("실행 취소", "undo:", "z")] { ed.addItem(withTitle: t, action: Selector((s)), keyEquivalent: k) }
    item.submenu = ed; bar.addItem(item); NSApp.mainMenu = bar
  }
  var mode: Int { ud.object(forKey: "mode") as? Int ?? 1 }
  var level: NSWindow.Level {
    switch mode {
    case 2: return .floating
    case 0: return NSWindow.Level(rawValue: Int(CGWindowLevelForKey(.desktopIconWindow)) + 1)
    default: return .normal
    }
  }
  // 크기, 불투명도, 단축키 표시, 창 위치 방식은 모든 창에 함께 적용한다.
  func setMode(_ v: Int) { ud.set(v, forKey: "mode"); for p in pads { p.win.level = p.pad.editing ? max(level, .floating) : level; p.win.orderFrontRegardless() } }
  func setScale(_ v: Int) { ud.set(v, forKey: "scale"); pads.forEach { $0.fit() } }
  func setOpacity(_ v: Int) { ud.set(v, forKey: "opacity"); pads.forEach { $0.pad.backAlpha = CGFloat(v) / 100; $0.win.invalidateShadow() } }
  func setShowKeys(_ v: Bool) { ud.set(v, forKey: "showKeys"); pads.forEach { $0.pad.showKeys = v } }
  lazy var settings = Settings(self)
  @objc func quit() { editor?.finish(save: true); NSApp.terminate(nil) }

  // ---- 메뉴 막대. 배열 창이 다른 창에 가려져도 쓸 수 있다. 안내창이 떠 있거나 채우는 동안에는 막는다.
  private var statusItem: NSStatusItem?
  func menuNeedsUpdate(_ m: NSMenu) {
    m.removeAllItems()
    let free = NSApp.modalWindow == nil
    func add(_ t: String, _ s: Selector, _ to: AnyObject, on: Bool = false, enabled: Bool) { let i = m.addItem(withTitle: t, action: s, keyEquivalent: ""); i.target = to; i.state = on ? .on : .off; i.isEnabled = enabled }
    // 바탕화면에 붙인 창은 앞으로 가져올 수 없다.
    if mode != 0 { add("배열 창 보이기", #selector(showAll), self, enabled: free); m.addItem(.separator()) }
    for p in pads {
      let who = pads.count > 1 ? p.info.name + " · " : "", n = p.unsent.count
      add(who + "편집 모드", #selector(PadWindow.toggleEdit), p, on: p.pad.editing, enabled: free && fill == nil)
      if n > 0 { add(who + "키패드에 보내기 (\(n))", #selector(PadWindow.sendAll), p, enabled: free && fill == nil) }
    }
    m.addItem(.separator()); add("설정…", #selector(PadWindow.openSettings), editingPad ?? pads[0], enabled: free && fill == nil)
    m.addItem(.separator()); add("종료", #selector(quit), self, enabled: free)
  }
  @objc private func showAll() { pads.forEach { $0.win.orderFrontRegardless() } }

  // ---- 설정 파일이 없으면 빈 배열로 시작하고, 빈 배열에 키패드가 연결되면 한 번만 눌러서 채울지 묻는다.
  private var watcher: Timer?
  func startBlank(_ i: PadInfo) {
    let f = configURL.deletingLastPathComponent().appendingPathComponent(i.file)
    guard !FileManager.default.fileExists(atPath: f.path) else { return }
    try? FileManager.default.createDirectory(at: f.deletingLastPathComponent(), withIntermediateDirectories: true)
    try? write(Layout(keys: [], knobs: []), to: f)
  }
  private var waiting: [PadWindow] { pads.filter { $0.pad.valid && $0.info.asked != true && $0.pad.layout_.isBlank } }
  func watch() {
    offerFill()
    if waiting.isEmpty { watcher?.invalidate(); watcher = nil }
    else if watcher == nil { watcher = Timer.scheduledTimer(withTimeInterval: 2, repeats: true) { [weak self] _ in self?.watch() } }
  }
  func offerFill() {
    guard NSApp.modalWindow == nil, editor == nil, fill == nil, editingPad == nil, let w = waiting.first, connectedPads().count >= pads.count else { return }
    w.info.asked = true
    let a = NSAlert(), who = pads.count > 1 ? "'\(w.info.name)' 창이" : "배열 창이"
    a.messageText = "\(who) 비어 있습니다. 키를 눌러 채울까요?"
    a.informativeText = "키패드에 저장된 단축키는 읽어 올 수 없습니다. 대신 키를 차례로 한 번씩 누르면 들어온 단축키로 채웁니다. 키패드에 저장된 내용은 바뀌지 않습니다.\n\n나중에 설정 창에서도 할 수 있습니다."
    a.addButton(withTitle: "눌러서 채우기"); a.addButton(withTitle: "나중에").keyEquivalent = "\u{1b}"
    NSApp.activate(ignoringOtherApps: true)
    if a.runModal() == .alertFirstButtonReturn { w.startFill() }
  }

  // ---- 창 추가와 제거
  private func open(_ i: PadInfo) { let w = PadWindow(self, i, above: pads.last); pads.append(w); w.rememberFirst(); w.win.orderFrontRegardless() }
  // 이름은 창이 둘 이상일 때만 보여 준다.
  func refreshTitles() { for (p, i) in zip(pads, infos) { p.pad.title = infos.count > 1 ? i.name : ""; p.fit() }; settings.refresh() }

  func askName(_ title: String, _ info: String, _ old: String, _ button: String, except: Int? = nil) -> String? {
    let a = NSAlert(); a.messageText = title; a.informativeText = info
    a.addButton(withTitle: button); a.addButton(withTitle: "취소").keyEquivalent = "\u{1b}"
    let f = NSTextField(string: old); f.frame = NSRect(x: 0, y: 0, width: 260, height: 24)
    a.accessoryView = f; a.window.initialFirstResponder = f
    NSApp.activate(ignoringOtherApps: true)
    guard a.runModal() == .alertFirstButtonReturn else { return nil }
    let n = f.stringValue.trimmingCharacters(in: .whitespacesAndNewlines)
    if n.isEmpty { fail("이름을 적어 주세요", "바뀐 것은 없습니다."); return nil }
    if infos.indices.contains(where: { $0 != except && infos[$0].name == n }) { fail("이미 있는 이름입니다", "다른 이름을 적어 주세요. 바뀐 것은 없습니다."); return nil }
    return n
  }

  @objc func addPad() {
    guard NSApp.modalWindow == nil else { return }
    var list = infos
    for i in list.indices where list[i].name.isEmpty { list[i].name = list.freeName() }
    guard let name = askName("키패드 창 추가", "키패드마다 창을 하나씩 둡니다. 새 창은 빈칸으로 시작하고, 키를 눌러 채우거나 직접 적을 수 있습니다. 키패드에 저장된 단축키는 그대로입니다.", list.freeName(), "추가") else { return }
    if list.contains(where: { $0.name == name }) { fail("이미 있는 이름입니다", "다른 이름을 적어 주세요. 바뀐 것은 없습니다."); return }
    let folder = configURL.deletingLastPathComponent()
    let file = (2...).lazy.map { "keys-\($0).json" }.first { f in !list.contains { $0.file == f } && !FileManager.default.fileExists(atPath: folder.appendingPathComponent(f).path) }!
    do { try write(Layout(grid: pads.last?.pad.layout_.grid ?? Grid(), keys: [], knobs: []), to: folder.appendingPathComponent(file)) }
    catch { NSAlert(error: error).runModal(); return }
    let new = PadInfo(file: file, name: name, sent: [:])
    infos = list + [new]; open(new); refreshTitles()
    if autoOffer { DispatchQueue.main.async { self.watch() } }
  }

  func remove(_ w: PadWindow) {
    guard NSApp.modalWindow == nil, pads.count > 1 else { return }
    w.setEditing(false)
    let i = w.index, a = NSAlert(); a.messageText = "'\(infos[i].name)' 창을 없앨까요?"
    a.informativeText = "이 창의 배열과 설명을 담은 파일은 휴지통으로 옮깁니다. 키패드에 저장된 단축키는 그대로입니다."
    a.addButton(withTitle: "없애기"); a.addButton(withTitle: "취소").keyEquivalent = "\u{1b}"
    NSApp.activate(ignoringOtherApps: true)
    guard a.runModal() == .alertFirstButtonReturn else { return }
    do { if FileManager.default.fileExists(atPath: w.file.path) { try discard(w.file) } } catch { NSAlert(error: error).runModal(); return }
    w.close(); pads.remove(at: i); infos.remove(at: i); refreshTitles()
  }

  func write(_ l: Layout, to url: URL) throws {
    let enc = JSONEncoder(); enc.outputFormatting = [.prettyPrinted, .sortedKeys, .withoutEscapingSlashes]
    try enc.encode(l).write(to: url, options: .atomic)
  }
}

func max(_ a: NSWindow.Level, _ b: NSWindow.Level) -> NSWindow.Level { a.rawValue >= b.rawValue ? a : b }
