#if DEBUG
import AppKit
import KeypadCore

// 실제 창을 띄워 편집 흐름을 확인한다. 임시 설정과 가짜 전송만 쓰므로 키패드와 내 설정은 바뀌지 않는다.
func startSelfTest(_ d: App) {
  let tmp = FileManager.default.temporaryDirectory.appendingPathComponent("keypad-self-test-\(getpid()).json")
  configURL = tmp
  try! Data(#"{"keys":[["⌃⌥S","A"],["⌃⌥U","B"],["⌃⌥C","C"],["⇧⌘R","D"],["⌃⌘P","E"],["⌘/","F"]],"knob":["확대","원래대로","축소"]}"#.utf8).write(to: tmp)
  var sent: [[[UInt8]]] = [], boom = false, failures = 0
  sendToPad = { if boom { throw PadError("시험용 실패") }; sent.append($0) }

  func check(_ name: String, _ ok: Bool) { print(ok ? "ok  " : "FAIL", name); if !ok { failures += 1 } }
  func subs(_ v: NSView) -> [NSView] { [v] + v.subviews.flatMap(subs) }
  func views() -> [NSView] { NSApp.modalWindow.map { subs($0.contentView!) } ?? [] }
  func text() -> String { views().compactMap { ($0 as? NSTextField)?.stringValue }.joined(separator: "\n") }
  func recorder() -> RecorderField? { views().compactMap { $0 as? RecorderField }.first }
  func press(_ t: String) {
    guard let b = views().compactMap({ $0 as? NSButton }).first(where: { $0.title == t }) else { check("버튼 있음: \(t)", false); return }
    b.performClick(nil)
  }
  func tick() { views().compactMap { $0 as? NSButton }.first { $0.title.hasPrefix("키패드에도") }?.state = .on }
  func pick(_ t: String) { if let p = views().compactMap({ $0 as? NSPopUpButton }).first { p.selectItem(withTitle: t); p.sendAction(p.action, to: p.target) } }
  func key(_ c: UInt16, _ f: NSEvent.ModifierFlags) {
    let w = (NSApp.modalWindow ?? d.win!).windowNumber
    NSApp.postEvent(NSEvent.keyEvent(with: .keyDown, location: .zero, modifierFlags: f, timestamp: 0, windowNumber: w, context: nil, characters: "x", charactersIgnoringModifiers: "x", isARepeat: false, keyCode: c)!, atStart: false)
  }
  func mediaKey(_ k: Int) {
    NSApp.postEvent(NSEvent.otherEvent(with: .systemDefined, location: .zero, modifierFlags: [], timestamp: 0, windowNumber: 0, context: nil, subtype: 8, data1: (k << 16) | 0xA00, data2: -1)!, atStart: false)
  }
  func restore(_ n: Int = 0) { DispatchQueue.main.async { let i = NSMenuItem(); i.tag = n; d.restoreKnob(i) } }
  func openLayout() { DispatchQueue.main.async { d.editLayout() } }
  func choose(_ t: String) {  // 해당 항목이 있는 첫 메뉴에서 고른다
    guard let p = views().compactMap({ $0 as? NSPopUpButton }).first(where: { $0.itemTitles.contains(t) }) else { check("메뉴 있음: \(t)", false); return }
    p.selectItem(withTitle: t); p.sendAction(p.action, to: p.target)
  }
  func saveOn() -> Bool { views().compactMap { $0 as? NSButton }.first { $0.title == "저장" }?.isEnabled ?? false }
  func idField() -> NSTextField? { views().compactMap { $0 as? NSTextField }.first { $0.placeholderString == "1 2 3 4 5 6" } }
  func setIDs(_ s: String) { idField()?.stringValue = s; NotificationCenter.default.post(name: NSControl.textDidChangeNotification, object: idField()) }
  func click(_ r: CGRect) {
    let p = d.pad.convert(NSPoint(x: r.midX, y: r.midY), to: nil)
    for t in [NSEvent.EventType.leftMouseDown, .leftMouseUp] {
      NSApp.postEvent(NSEvent.mouseEvent(with: t, location: p, modifierFlags: [], timestamp: 0, windowNumber: d.win.windowNumber, context: nil, eventNumber: 0, clickCount: 1, pressure: 1)!, atStart: false)
    }
  }
  func fits() -> Bool { let f = CGFloat(d.scale) / 100, s = d.pad.geo.size; return abs(d.win.frame.width - s.width * f) < 1 && abs(d.win.frame.height - s.height * f) < 1 }
  var small = NSRect.zero
  func file() -> String { (try? String(contentsOf: tmp, encoding: .utf8)) ?? "" }

  var steps: [() -> Void] = [
    { d.setEditing(true); key(8, [.control, .option]) },
    { check("키를 누르면 편집창이 열림", text().contains("윗줄 오른쪽 키 수정")); NSApp.modalWindow?.makeFirstResponder(recorder()); key(46, [.control, .command]) },
    { check("단축키 기록", recorder()?.stringValue == "⌃⌘M"); press("저장") },
    { check("체크하지 않으면 보내지 않음", sent.isEmpty); check("공통 표기로 저장", file().contains("ctrl+cmd+m")); boom = true; key(1, [.control, .option]) },
    { NSApp.modalWindow?.makeFirstResponder(recorder()); key(7, [.command]) },
    { tick(); press("저장") },
    { check("전송 실패를 알림", text().contains("시험용 실패")); check("실패하면 표시 유지", d.pad.layout_.keys[0][0] == "⌃⌥S"); press("확인") },
    { boom = false; for _ in 0..<4 { key(69, [.command, .numericPad]) } },
    { check("노브로 편집창이 열림", text().contains("노브 왼쪽으로 돌리기 수정")); pick("볼륨 내리기"); tick(); press("저장") },
    { check("노브에 볼륨 전송", sent.last.map { $0 == packets(id: 13, shortcut: "볼륨-")! } ?? false); mediaKey(0) },
    { check("다른 입력이면 안내", text().contains("볼륨+ 입력이 들어왔습니다")); mediaKey(1) },
    { check("같은 입력이면 확인", text().contains("키패드에 저장됐습니다")); press("확인") },
    { sent = []; restore() },
    { press("취소") },
    { check("되돌리기 취소", sent.isEmpty && d.pad.layout_.knobs[0][0][0] == "볼륨-"); restore() },
    { press("되돌리기") },
    { check("노브 되돌리기", sent.count == 1 && sent[0].count == 15 && d.pad.layout_.knobs[0] == zoomKnob); press("확인") },
    { small = d.win.frame; openLayout() },
    { check("배열창이 지금 배열로 열림", text().contains("키패드 배열") && saveOn()); choose("6칸"); let p = views().compactMap { $0 as? NSPopUpButton }.filter { $0.itemTitles.contains("6칸") }; p[1].selectItem(withTitle: "6칸"); p[1].sendAction(p[1].action, to: p[1].target) },
    { check("너무 많으면 저장 막음", !saveOn() && text().contains("12개까지")); choose("3×3, 노브 2개") },
    { check("고른 배열은 저장 가능", saveOn())
      if let v = NSApp.modalWindow?.contentView, let f = ProcessInfo.processInfo.environment["SNAP"] { let r = v.bitmapImageRepForCachingDisplay(in: v.bounds)!; v.cacheDisplay(in: v.bounds, to: r); try! r.representation(using: .png, properties: [:])!.write(to: URL(fileURLWithPath: f)) }
      press("취소") },
    { check("배열 취소", d.pad.layout_.grid == Grid()); openLayout() },
    { choose("3×3, 노브 2개"); press("저장") },
    { check("배열 저장과 창 크기", d.pad.geo.keys.count == 9 && fits() && file().contains("\"rows\" : 3")); sent = []; click(d.pad.geo.keys[8]) },
    { check("새 키 편집창", text().contains("3행 3열 키 수정")); NSApp.modalWindow?.makeFirstResponder(recorder()); key(3, [.command]) },
    { tick(); press("저장") },
    { check("새 키는 9번으로 전송", sent.last == packets(id: 9, shortcut: "⌘F")!); press("나중에 확인") },
    { click(d.pad.geo.actions[1][1]) },
    { check("둘째 노브 편집창", text().contains("노브 2 누르기 수정")); pick("음소거"); tick(); press("저장") },
    { check("둘째 노브는 17번으로 전송", sent.last == packets(id: 17, shortcut: "음소거")!); press("나중에 확인") },
    { sent = []; restore(1) },
    { press("되돌리기") },
    { check("둘째 노브만 되돌림", (sent.last ?? []).filter { $0[0] == 3 && $0[2] == 0x11 }.map { $0[1] } == [16, 16, 17, 17, 18, 18]); press("확인") },
    { openLayout() },
    { choose("3×2, 노브 1개"); views().compactMap { $0 as? NSButton }.first { $0.title == "키 번호 직접 지정" }?.performClick(nil); setIDs("1 2 3 4 5 5") },
    { check("겹친 번호는 저장 막음", !saveOn() && text().contains("두 번")); setIDs("6 5 4 3 2 1") },
    { press("저장") },
    { check("줄여도 숨은 내용 유지", fits() && file().contains("cmd+f")); check("원래 자리로 돌아옴", d.win.frame == small); sent = []; click(d.pad.geo.keys[0]) },
    { tick(); press("저장") },
    { check("지정한 번호로 전송", (sent.last ?? []).dropFirst(2).first?[1] == 6); press("나중에 확인") },
    { key(53, []) },
    { check("Esc로 편집 모드 끝내기", !d.pad.editing) },
    { try? FileManager.default.removeItem(at: tmp); print(failures == 0 ? "PASS" : "FAILED: \(failures)"); exit(failures == 0 ? 0 : 1) },
  ]
  RunLoop.main.add(Timer(timeInterval: 0.5, repeats: true) { _ in steps.removeFirst()() }, forMode: .common)
}
#endif
