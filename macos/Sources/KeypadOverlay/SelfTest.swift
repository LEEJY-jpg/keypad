#if DEBUG
import AppKit
import KeypadCore

// 실제 창을 띄워 편집 흐름을 확인한다. 임시 설정과 가짜 전송만 쓰므로 키패드와 내 설정은 바뀌지 않는다.
func startSelfTest(_ d: App) {
  let folder = FileManager.default.temporaryDirectory.appendingPathComponent("keypad-self-test-\(getpid())"), suite = "keypad-self-test"
  try! FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
  let tmp = folder.appendingPathComponent("keys.json")
  ud = UserDefaults(suiteName: suite)!
  ud.removePersistentDomain(forName: suite)
  configURL = tmp
  try! Data(#"{"keys":[["⌃⌥S","A"],["⌃⌥U","B"],["⌃⌥C","C"],["⇧⌘R","D"],["⌃⌘P","E"],["⌘/","F"]],"knob":["확대","원래대로","축소"]}"#.utf8).write(to: tmp)
  var sent: [[[UInt8]]] = [], boom = false, failures = 0
  let A: UInt32 = 0x100, B: UInt32 = 0x200
  var ports: [UInt32] = [], plugged = [USBPad(entry: 1, port: A)]
  sendToPad = { if boom { throw PadError("시험용 실패") }; sent.append($0); ports.append($1) }
  connectedPads = { plugged }
  discard = { try FileManager.default.removeItem(at: $0) }
  var p0: PadWindow { d.pads[0] }
  var p1: PadWindow { d.pads[1] }
  // 편집창 위에 아이콘 창이 겹쳐 떠도 실행되도록 main 큐 대신 RunLoop를 쓴다.
  func later(_ f: @escaping () -> Void) { RunLoop.main.perform(inModes: [.common], block: f) }
  func snap(_ v: NSView?, _ n: String) {
    guard let v, let f = ProcessInfo.processInfo.environment["SNAP"] else { return }
    let r = v.bitmapImageRepForCachingDisplay(in: v.bounds)!; v.cacheDisplay(in: v.bounds, to: r)
    try! r.representation(using: .png, properties: [:])!.write(to: URL(fileURLWithPath: f).appendingPathComponent(n + ".png"))
  }
  func iconButton() -> NSButton? { views().compactMap { $0 as? NSButton }.first { $0.imagePosition == .imageLeading && !($0 is NSPopUpButton) && $0.bezelStyle == .rounded && $0.action == Selector(("pickIcon")) } }
  func buttonOn(_ t: String) -> Bool { views().compactMap { $0 as? NSButton }.first { $0.title == t }?.isEnabled ?? false }
  func edit0(_ w: PadWindow) { later { w.prompt(0) } }
  func title() -> String { NSApp.modalWindow == nil ? "" : text() }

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
    let w = (NSApp.modalWindow ?? p0.win).windowNumber
    NSApp.postEvent(NSEvent.keyEvent(with: .keyDown, location: .zero, modifierFlags: f, timestamp: 0, windowNumber: w, context: nil, characters: "x", charactersIgnoringModifiers: "x", isARepeat: false, keyCode: c)!, atStart: false)
  }
  func mediaKey(_ k: Int) {
    NSApp.postEvent(NSEvent.otherEvent(with: .systemDefined, location: .zero, modifierFlags: [], timestamp: 0, windowNumber: 0, context: nil, subtype: 8, data1: (k << 16) | 0xA00, data2: -1)!, atStart: false)
  }
  func restore(_ n: Int = 0) { DispatchQueue.main.async { let i = NSMenuItem(); i.tag = n; p0.restoreKnob(i) } }
  func openLayout() { DispatchQueue.main.async { p0.editLayout() } }
  func choose(_ t: String) {  // 해당 항목이 있는 첫 메뉴에서 고른다
    guard let p = views().compactMap({ $0 as? NSPopUpButton }).first(where: { $0.itemTitles.contains(t) }) else { check("메뉴 있음: \(t)", false); return }
    p.selectItem(withTitle: t); p.sendAction(p.action, to: p.target)
  }
  func saveOn() -> Bool { views().compactMap { $0 as? NSButton }.first { $0.title == "저장" }?.isEnabled ?? false }
  func idField() -> NSTextField? { views().compactMap { $0 as? NSTextField }.first { $0.placeholderString == "1 2 3 4 5 6" } }
  func setIDs(_ s: String) { idField()?.stringValue = s; NotificationCenter.default.post(name: NSControl.textDidChangeNotification, object: idField()) }
  func click(_ r: CGRect) {
    let p = p0.pad.convert(NSPoint(x: r.midX, y: r.midY), to: nil)
    for t in [NSEvent.EventType.leftMouseDown, .leftMouseUp] {
      NSApp.postEvent(NSEvent.mouseEvent(with: t, location: p, modifierFlags: [], timestamp: 0, windowNumber: p0.win.windowNumber, context: nil, eventNumber: 0, clickCount: 1, pressure: 1)!, atStart: false)
    }
  }
  func fits() -> Bool { let f = CGFloat(d.scale) / 100, s = p0.pad.base; return abs(p0.win.frame.width - s.width * f) < 1 && abs(p0.win.frame.height - s.height * f) < 1 }
  var small = NSRect.zero
  func file() -> String { (try? String(contentsOf: tmp, encoding: .utf8)) ?? "" }

  var steps: [() -> Void] = [
    { p0.setEditing(true); key(8, [.control, .option]) },
    { check("키를 누르면 편집창이 열림", text().contains("윗줄 오른쪽 키 수정")); NSApp.modalWindow?.makeFirstResponder(recorder()); key(46, [.control, .command]) },
    { check("단축키 기록", recorder()?.stringValue == "⌃⌘M"); press("저장") },
    { check("체크하지 않으면 보내지 않음", sent.isEmpty); check("공통 표기로 저장", file().contains("ctrl+cmd+m")); boom = true; key(1, [.control, .option]) },
    { NSApp.modalWindow?.makeFirstResponder(recorder()); key(7, [.command]) },
    { tick(); press("저장") },
    { check("전송 실패를 알림", text().contains("시험용 실패")); check("실패하면 표시 유지", p0.pad.layout_.keys[0].shortcut == "⌃⌥S"); press("확인") },
    { boom = false; for _ in 0..<4 { key(69, [.command, .numericPad]) } },
    { check("노브로 편집창이 열림", text().contains("노브 왼쪽으로 돌리기 수정")); pick("볼륨 내리기"); tick(); press("저장") },
    { check("노브에 볼륨 전송", sent.last.map { $0 == packets(id: 13, shortcut: "볼륨-")! } ?? false); mediaKey(0) },
    { check("다른 입력이면 안내", text().contains("볼륨+ 입력이 들어왔습니다")); mediaKey(1) },
    { check("같은 입력이면 확인", text().contains("키패드에 저장됐습니다")); press("확인") },
    { sent = []; restore() },
    { press("취소") },
    { check("되돌리기 취소", sent.isEmpty && p0.pad.layout_.knobs[0][0].shortcut == "볼륨-"); restore() },
    { press("되돌리기") },
    { check("노브 되돌리기", sent.count == 1 && sent[0].count == 15 && p0.pad.layout_.knobs[0] == zoomKnob); press("확인") },
    { small = p0.win.frame; openLayout() },
    { check("배열창이 지금 배열로 열림", text().contains("키패드 배열") && saveOn()); choose("6칸"); let p = views().compactMap { $0 as? NSPopUpButton }.filter { $0.itemTitles.contains("6칸") }; p[1].selectItem(withTitle: "6칸"); p[1].sendAction(p[1].action, to: p[1].target) },
    { check("너무 많으면 저장 막음", !saveOn() && text().contains("12개까지")); choose("3×3, 노브 2개") },
    { check("고른 배열은 저장 가능", saveOn())
      snap(NSApp.modalWindow?.contentView, "layout")
      press("취소") },
    { check("배열 취소", p0.pad.layout_.grid == Grid()); openLayout() },
    { choose("3×3, 노브 2개"); press("저장") },
    { check("배열 저장과 창 크기", p0.pad.geo.keys.count == 9 && fits() && file().contains("\"rows\" : 3")); sent = []; click(p0.pad.geo.keys[8]) },
    { check("새 키 편집창", text().contains("3행 3열 키 수정")); NSApp.modalWindow?.makeFirstResponder(recorder()); key(3, [.command]) },
    { tick(); press("저장") },
    { check("새 키는 9번으로 전송", sent.last == packets(id: 9, shortcut: "⌘F")!); press("나중에 확인") },
    { click(p0.pad.geo.actions[1][1]) },
    { check("둘째 노브 편집창", text().contains("노브 2 누르기 수정")); pick("음소거"); tick(); press("저장") },
    { check("둘째 노브는 17번으로 전송", sent.last == packets(id: 17, shortcut: "음소거")!); press("나중에 확인") },
    { sent = []; restore(1) },
    { press("되돌리기") },
    { check("둘째 노브만 되돌림", (sent.last ?? []).filter { $0[0] == 3 && $0[2] == 0x11 }.map { $0[1] } == [16, 16, 17, 17, 18, 18]); press("확인") },
    { openLayout() },
    { choose("3×2, 노브 1개"); views().compactMap { $0 as? NSButton }.first { $0.title == "키 번호 직접 지정" }?.performClick(nil); setIDs("1 2 3 4 5 5") },
    { check("겹친 번호는 저장 막음", !saveOn() && text().contains("두 번")); setIDs("6 5 4 3 2 1") },
    { press("저장") },
    { check("줄여도 숨은 내용 유지", fits() && file().contains("cmd+f")); check("원래 자리로 돌아옴", p0.win.frame == small); sent = []; click(p0.pad.geo.keys[0]) },
    { tick(); press("저장") },
    { check("지정한 번호로 전송", (sent.last ?? []).dropFirst(2).first?[1] == 6); press("나중에 확인") },
    { key(53, []) },
    { check("Esc로 편집 모드 끝내기", !p0.pad.editing) },
    // ---- 아이콘과 색
    { later { p0.prompt(3) } },
    { let note = views().compactMap { $0 as? NSTextField }.first { $0.isEditable }!
      note.stringValue = "SVN 커밋"; NotificationCenter.default.post(name: NSControl.textDidChangeNotification, object: note)
      check("설명에 맞춰 아이콘 추천", iconButton()?.title == "자동: 커밋"); snap(NSApp.modalWindow?.contentView, "edit"); let b = iconButton(); later { b?.performClick(nil) } },
    { check("아이콘 고르기 창", text().contains("아이콘 고르기") && !buttonOn("글자로 쓰기")); snap(NSApp.modalWindow?.contentView, "icons")
      let f = views().compactMap { $0 as? NSSearchField }.first!; f.stringValue = "없는말"; NotificationCenter.default.post(name: NSControl.textDidChangeNotification, object: f); check("찾은 것이 없으면 안내", text().contains("맞는 아이콘이 없습니다"))
      f.stringValue = "copy"; NotificationCenter.default.post(name: NSControl.textDidChangeNotification, object: f)
      let hits = views().compactMap { $0 as? NSButton }.filter { $0.toolTip != nil }; check("영어로도 찾음", hits.map(\.toolTip) == ["복사"]); hits.first?.performClick(nil) },
    { check("고른 아이콘 표시", iconButton()?.title == "복사"); choose("보라"); press("저장") },
    { check("아이콘과 색 저장", p0.pad.layout_[3] == Cell("⇧⌘R", "SVN 커밋", icon: "copy", color: "purple") && file().contains("\"icon\" : \"copy\"") && file().contains("\"color\" : \"purple\"")); later { p0.prompt(3) } },
    { let b = iconButton(); later { b?.performClick(nil) } },
    { let f = views().compactMap { $0 as? NSTextField }.first { $0.placeholderString == "🚀, PR" }!; f.stringValue = "ABCD"; NotificationCenter.default.post(name: NSControl.textDidChangeNotification, object: f)
      check("글자는 3자까지", f.stringValue == "ABC" && buttonOn("글자로 쓰기")); press("글자로 쓰기") },
    { check("글자 아이콘", iconButton()?.title == "글자: ABC"); let b = iconButton(); later { b?.performClick(nil) } },
    { press("자동으로") },
    { check("자동으로 되돌리기", iconButton()?.title == "자동: 커밋"); press("취소") },
    { check("취소하면 그대로", p0.pad.layout_[3].icon == "copy") },
    // ---- 키패드 여러 개
    { check("한 개일 때는 포트를 묻지 않음", Set(ports) == [A] && d.infos[0].port == nil && p0.pad.title.isEmpty); later { d.addPad() } },
    { check("추가 창", text().contains("키패드 창 추가") && text().contains("키패드 2")); press("추가") },
    { check("창 두 개와 이름", d.pads.count == 2 && p0.pad.title == "키패드 1" && p1.pad.title == "키패드 2" && fits())
      check("창이 겹치지 않음", !p0.win.frame.intersects(p1.win.frame)); check("설정 파일도 따로", FileManager.default.fileExists(atPath: folder.appendingPathComponent("keys-2.json").path))
      snap(p0.pad, "pad1"); ports = []; plugged = [USBPad(entry: 1, port: A), USBPad(entry: 2, port: B)]; edit0(p1) },
    { check("안내에 이름 표시", text().contains("키패드 2 · ")); NSApp.modalWindow?.makeFirstResponder(recorder()); key(3, [.command]) },
    { tick(); press("저장") },
    { check("모르면 다시 꽂으라고 물음", title().contains("'키패드 2'의 키패드를 뺐다가") && ports.isEmpty); snap(NSApp.modalWindow?.contentView, "port")
      check("두 개면 바로 고를 수 없음", views().compactMap { $0 as? NSButton }.first { $0.title.hasPrefix("지금 꽂힌") }?.isEnabled == false); plugged = [USBPad(entry: 1, port: A)] },
    { check("빼면 개수 표시", text().contains("1개")); plugged.append(USBPad(entry: 3, port: B)) },
    { check("다시 꽂은 키패드로 전송", ports == [B] && d.infos[1].port == B && d.infos[0].port == nil); press("나중에 확인") },
    { check("다른 창은 그대로", p1.pad.layout_[0].shortcut == "⌘F" && !file().isEmpty && p0.pad.layout_[0].shortcut != "⌘F"); edit0(p1) },
    { tick(); press("저장") },
    { check("다음부터는 묻지 않음", ports == [B, B]); press("나중에 확인") },
    { edit0(p0) },
    { tick(); press("저장") },
    { check("첫 창도 처음에는 물음", title().contains("'키패드 1'")); press("취소") },
    { check("취소하면 보내지 않음", ports == [B, B] && NSApp.modalWindow == nil); plugged = [USBPad(entry: 3, port: B)]; edit0(p0) },
    { tick(); press("저장") },
    { check("다른 창의 포트면 알림", text().contains("'키패드 2' 창에 지정")); press("지금 꽂힌 키패드입니다") },
    { check("포트를 옮겨 전송", ports == [B, B, B] && d.infos[0].port == B && d.infos[1].port == nil); press("나중에 확인") },
    { plugged = []; edit0(p0) },
    { tick(); press("저장") },
    { check("없으면 알림", text().contains("연결되어 있지 않습니다") && ports.count == 3); press("확인") },
    { p0.setEditing(true); p1.setEditing(true); check("편집 모드는 한 창만", !p0.pad.editing && p1.pad.editing); key(3, [.command]) },
    { check("편집 중인 창의 키를 엶", text().contains("키패드 2 · ")); press("취소") },
    { key(53, []) },
    { later { p1.rename() } },
    { views().compactMap { $0 as? NSTextField }.first { $0.isEditable }?.stringValue = "키패드 1"; press("저장") },
    { check("같은 이름 막음", text().contains("이미 있는 이름") && d.infos[1].name == "키패드 2"); press("확인") },
    { let saved = try? JSONDecoder().decode([PadInfo].self, from: ud.data(forKey: "pads")!); check("창 목록 저장", saved == d.infos && saved?.count == 2); later { p1.removeSelf() } },
    { check("없애기 전에 물음", text().contains("없앨까요")); press("없애기") },
    { check("하나 남으면 이름 줄 없음", d.pads.count == 1 && d.infos.count == 1 && p0.pad.title.isEmpty && fits() && !file().isEmpty && !FileManager.default.fileExists(atPath: folder.appendingPathComponent("keys-2.json").path)) },
    { try? FileManager.default.removeItem(at: folder); ud.removePersistentDomain(forName: suite); print(failures == 0 ? "PASS" : "FAILED: \(failures)"); exit(failures == 0 ? 0 : 1) },
  ]
  RunLoop.main.add(Timer(timeInterval: 0.5, repeats: true) { _ in steps.removeFirst()() }, forMode: .common)
}
#endif
