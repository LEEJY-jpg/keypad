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
  func restore() { DispatchQueue.main.async { d.restoreKnob() } }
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
    { check("노브에 볼륨 전송", sent.last.map { $0 == packets(key: 6, shortcut: "볼륨-")! } ?? false); mediaKey(0) },
    { check("다른 입력이면 안내", text().contains("볼륨+ 입력이 들어왔습니다")); mediaKey(1) },
    { check("같은 입력이면 확인", text().contains("키패드에 저장됐습니다")); press("확인") },
    { sent = []; restore() },
    { press("취소") },
    { check("되돌리기 취소", sent.isEmpty && d.pad.layout_.knob[0][0] == "볼륨-"); restore() },
    { press("되돌리기") },
    { check("노브 되돌리기", sent.count == 1 && sent[0].count == 15 && d.pad.layout_.knob == zoomKnob); press("확인") },
    { key(53, []) },
    { check("Esc로 편집 모드 끝내기", !d.pad.editing) },
    { try? FileManager.default.removeItem(at: tmp); print(failures == 0 ? "PASS" : "FAILED: \(failures)"); exit(failures == 0 ? 0 : 1) },
  ]
  RunLoop.main.add(Timer(timeInterval: 0.6, repeats: true) { _ in steps.removeFirst()() }, forMode: .common)
}
#endif
