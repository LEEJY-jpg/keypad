#if DEBUG
import AppKit
import KeypadCore

// 실제 창을 띄워 편집 흐름을 확인한다. 임시 설정과 가짜 전송만 쓰므로 키패드와 내 설정은 바뀌지 않는다.
func startSelfTest(_ d: App) {
  setvbuf(stdout, nil, _IOLBF, 0)
  let folder = FileManager.default.temporaryDirectory.appendingPathComponent("keypad-self-test-\(getpid())"), suite = "keypad-self-test"
  try! FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
  let tmp = folder.appendingPathComponent("keys.json")
  ud = UserDefaults(suiteName: suite)!
  ud.removePersistentDomain(forName: suite)
  configURL = tmp
  try! Data(#"{"keys":[["⌃⌥S","A"],["⌃⌥U","B"],["⌃⌥C","C"],["⇧⌘R","D"],["⌃⌘P","E"],["⌘/","F"]],"knob":["확대","원래대로","축소"]}"#.utf8).write(to: tmp)
  var sent: [[[UInt8]]] = [], boom = false, failAfter: Int?, failures = 0
  let A: UInt32 = 0x100, B: UInt32 = 0x200
  var ports: [UInt32] = [], plugged = [USBPad(entry: 1, port: A)]
  sendToPad = { if boom { throw PadError("시험용 실패") }; if let n = failAfter { if n == 0 { throw PadError("시험용 실패") }; failAfter = n - 1 }; sent.append($0); ports.append($1) }
  connectedPads = { plugged }; autoOffer = false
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
  // 편집창을 닫고 바뀐 키를 모두 보낸다.
  func send(_ w: PadWindow) { press("완료"); later { w.sendAll() } }

  func check(_ name: String, _ ok: Bool) {
    print(ok ? "ok  " : "FAIL", name)
    if !ok { failures += 1; print("      창", d.pads.map { NSStringFromRect($0.win.frame) }, "화면", NSScreen.screens.map { NSStringFromRect($0.visibleFrame) }) }
  }
  func subs(_ v: NSView) -> [NSView] { [v] + v.subviews.flatMap(subs) }
  func top() -> NSWindow? { NSApp.modalWindow ?? d.editor?.window ?? d.fill?.window }
  func views() -> [NSView] { top().map { subs($0.contentView!) } ?? [] }
  func text() -> String { views().compactMap { ($0 as? NSTextField)?.stringValue }.joined(separator: "\n") }
  func recorder() -> RecorderField? { views().compactMap { $0 as? RecorderField }.first }
  func press(_ t: String) {
    guard let b = views().compactMap({ $0 as? NSButton }).first(where: { $0.title == t }) else { check("버튼 있음: \(t)", false); return }
    b.performClick(nil)
  }
  func pick(_ t: String) { if let p = views().compactMap({ $0 as? NSPopUpButton }).first(where: { $0.itemTitles.contains(t) }) { p.selectItem(withTitle: t); p.sendAction(p.action, to: p.target) } }
  func key(_ c: UInt16, _ f: NSEvent.ModifierFlags) {
    let w = (top() ?? p0.win).windowNumber
    NSApp.postEvent(NSEvent.keyEvent(with: .keyDown, location: .zero, modifierFlags: f, timestamp: 0, windowNumber: w, context: nil, characters: "x", charactersIgnoringModifiers: "x", isARepeat: false, keyCode: c)!, atStart: false)
  }
  func mediaKey(_ k: Int) {
    NSApp.postEvent(NSEvent.otherEvent(with: .systemDefined, location: .zero, modifierFlags: [], timestamp: 0, windowNumber: 0, context: nil, subtype: 8, data1: (k << 16) | 0xA00, data2: -1)!, atStart: false)
  }
  func restore(_ n: Int = 0) { DispatchQueue.main.async { p0.restoreKnob(n) } }
  func settingsViews() -> [NSView] { subs(d.settings.window.contentView!) }
  // 그림으로 남길 예시 배열
  func sample(_ g: Grid) -> Layout {
    let keys = [Cell("⌘C", "복사"), Cell("⌘V", "붙여넣기"), Cell("⌘S", "저장"), Cell("⇧⌘R", "SVN 커밋", color: "purple"), Cell("⇧⌘4", "캡처"), Cell("⌘F", "찾기"), Cell("⌘T", "새 탭"), Cell("⌘W", "창 닫기"), Cell("⌘Z", "실행 취소"), Cell("⌘P", "인쇄"), Cell("⌘A", "전체 선택"), Cell("⌃⌥S", "")]
    return Layout(grid: g, keys: keys, knobs: [[Cell("⌘Num-", "축소"), Cell("⌘Num0", "원래 크기"), Cell("⌘Num+", "확대")], [Cell("볼륨-", "볼륨 내리기"), Cell("음소거", "음소거"), Cell("볼륨+", "볼륨 올리기")]])
  }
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
  func drag(_ a: CGRect, _ b: CGRect, drop: Bool = true) {
    let at = { (r: CGRect) in p0.pad.convert(NSPoint(x: r.midX, y: r.midY), to: nil) }
    for (t, p) in [(NSEvent.EventType.leftMouseDown, at(a)), (.leftMouseDragged, at(b))] + (drop ? [(.leftMouseUp, at(b))] : []) {
      NSApp.postEvent(NSEvent.mouseEvent(with: t, location: p, modifierFlags: [], timestamp: 0, windowNumber: p0.win.windowNumber, context: nil, eventNumber: 0, clickCount: 1, pressure: 1)!, atStart: false)
    }
  }
  func settingsText() -> String { subs(d.settings.window.contentView!).filter { !$0.isHiddenOrHasHiddenAncestor }.compactMap { ($0 as? NSTextField)?.stringValue }.joined(separator: "\n") }
  func settingsTab(_ n: Int) { let t = d.settings.tabs; t.selectedSegment = n; t.sendAction(t.action, to: t.target) }
  func trayTitles() -> [String] { let m = NSMenu(); d.menuNeedsUpdate(m); return m.items.filter { $0.isEnabled && !$0.isSeparatorItem }.map(\.title) }
  func overlap() -> Bool { let v = views().filter { $0.superview === top()?.contentView && !$0.isHidden && $0.frame.height > 0 && ($0 is NSControl) }; return v.indices.contains { i in v.indices.contains { $0 != i && v[i].alignmentRect(forFrame: v[i].frame).insetBy(dx: 1, dy: 1).intersects(v[$0].alignmentRect(forFrame: v[$0].frame).insetBy(dx: 1, dy: 1)) } } }
  func settingsPress(_ t: String) {
    guard let b = subs(d.settings.window.contentView!).compactMap({ $0 as? NSButton }).first(where: { $0.title == t && !$0.isHiddenOrHasHiddenAncestor }) else { check("설정에 버튼 있음: \(t)", false); return }
    b.performClick(nil)
  }
  func post(_ c: UInt16, _ f: NSEvent.ModifierFlags, _ w: NSWindow) {
    NSApp.postEvent(NSEvent.keyEvent(with: .keyDown, location: .zero, modifierFlags: f, timestamp: 0, windowNumber: w.windowNumber, context: nil, characters: "x", charactersIgnoringModifiers: "x", isARepeat: false, keyCode: c)!, atStart: false)
  }
  func footerButton() -> NSButton? { subs(p0.pad).compactMap { $0 as? NSButton }.first { $0.title.contains("보내") || $0.title.contains("보냄") } }
  func swatch(_ t: String) { views().compactMap { $0 as? NSButton }.first { $0.toolTip == t }?.performClick(nil) }
  func fits() -> Bool { let f = CGFloat(d.scale) / 100, s = p0.pad.base; return abs(p0.win.frame.width - s.width * f) < 1 && abs(p0.win.frame.height - s.height * f) < 1 }
  var keep = Layout(keys: [], knobs: []), saved = ""
  var small = NSRect.zero, big = NSRect.zero
  func file() -> String { (try? String(contentsOf: tmp, encoding: .utf8)) ?? "" }

  var steps: [() -> Void] = [
    { check("처음에는 점이 없음", p0.unsent.isEmpty && d.infos[0].sent?.count == 9); small = p0.win.frame; p0.setEditing(true); key(8, [.control, .option]) },
    { check("키를 누르면 편집창이 열림", text().contains("윗줄 오른쪽 키")); check("편집창이 배열을 가리지 않음", !p0.win.frame.insetBy(dx: 1, dy: 1).intersects(d.editor!.window!.frame.insetBy(dx: 14, dy: 14)))
      check("편집 모드에서 창 크기와 버튼", fits() && footerButton()?.isEnabled == false); top()?.makeFirstResponder(recorder()); key(46, [.control, .command]) },
    { check("단축키 기록과 미리보기", recorder()?.stringValue == "⌃⌘M" && p0.pad.layout_[2].shortcut == "⌃⌘M" && !file().contains("ctrl+cmd+m")); check("저장 상태 안내", text().contains("아직 보내지 않음 · 키패드에는 ⌃⌥C") && footerButton()?.isEnabled == true); snap(p0.pad, "editing"); key(53, []) },
    { check("Esc로 취소하면 원래대로", d.editor == nil && p0.pad.editing && p0.pad.layout_[2].shortcut == "⌃⌥C" && p0.unsent.isEmpty); click(p0.pad.geo.keys[2]) },
    { top()?.makeFirstResponder(recorder()); key(46, [.control, .command]) },
    { key(36, []) },
    { check("완료해도 보내지 않고 점만 표시", d.editor == nil && sent.isEmpty && p0.unsent == [2] && footerButton()?.title == "키패드에 보내기 (1)"); check("공통 표기로 저장", file().contains("ctrl+cmd+m"))
      drag(p0.pad.geo.keys[0], p0.pad.geo.keys[1], drop: false) },
    { snap(p0.pad, "drag"); drag(p0.pad.geo.keys[0], p0.pad.geo.keys[1]) },
    { check("끌어서 자리 바꾸기", p0.pad.layout_[0] == Cell("⌃⌥U", "B") && p0.pad.layout_[1] == Cell("⌃⌥S", "A") && p0.unsent == [0, 1, 2] && d.editor == nil && file().contains("ctrl+alt+u")); boom = true; later { p0.sendAll() } },
    { check("전송 실패를 알림", text().contains("시험용 실패") && !text().contains("저장했고")); check("실패하면 점이 남음", p0.unsent == [0, 1, 2]); press("확인") },
    { boom = false; failAfter = 1; later { p0.sendAll() } },
    { check("일부만 되면 개수 안내", text().contains("1개는 저장했고 2개가 남았습니다") && p0.unsent == [1, 2]); press("확인") },
    { failAfter = nil; sent = []; later { p0.sendAll() } },
    { check("남은 것만 보냄", sent == [packets(id: 2, shortcut: "⌃⌥S")!, packets(id: 3, shortcut: "⌃⌘M")!] && p0.unsent.isEmpty); check("누를 목록", text().contains("○ 윗줄 가운데 키: ⌃⌥S") && text().contains("○ 윗줄 오른쪽 키: ⌃⌘M")); key(0, [.command]) },
    { check("다른 입력이면 안내", text().contains("⌘A 입력이 들어왔습니다")); key(46, [.control, .command]) },
    { check("하나씩 확인됨", text().contains("✓ 윗줄 오른쪽 키") && text().contains("○ 윗줄 가운데 키")); key(1, [.control, .option]) },
    { check("모두 누르면 끝남", text().contains("키패드에 저장됐습니다")); press("확인") },
    { drag(p0.pad.geo.keys[0], p0.pad.geo.keys[1]) },
    { check("두 칸 모두 점", p0.unsent == [0, 1]); drag(p0.pad.geo.keys[0], p0.pad.geo.keys[1]) },
    { check("되돌려 놓으면 점이 사라짐", p0.unsent.isEmpty); drag(p0.pad.geo.keys[0], CGRect(x: 0, y: 0, width: 2, height: 2)) },
    { check("칸 밖에 놓으면 그대로", p0.unsent.isEmpty && d.editor == nil && p0.pad.layout_[0] == Cell("⌃⌥U", "B")); sent = []; for _ in 0..<4 { key(69, [.command, .numericPad]) } },
    { check("노브로 편집창이 열림", text().contains("노브 왼쪽으로 돌리기")); pick("볼륨 내리기"); send(p0) },
    { check("노브에 볼륨 전송", sent == [packets(id: 13, shortcut: "볼륨-")!]); mediaKey(0) },
    { check("다른 미디어 입력이면 안내", text().contains("볼륨+ 입력이 들어왔습니다")); mediaKey(1) },
    { check("같은 입력이면 확인", text().contains("키패드에 저장됐습니다")); press("확인") },
  ]
  // ---- 노브 되돌리기와 배열
  steps += [
    { sent = []; restore() },
    { press("취소") },
    { check("되돌리기 취소", sent.isEmpty && p0.pad.layout_.knobs[0][0].shortcut == "볼륨-"); restore() },
    { press("되돌리기") },
    { check("노브 되돌리기", sent.count == 3 && p0.unsent.isEmpty && p0.pad.layout_.knobs[0] == zoomKnob); press("확인") },
    { big = p0.win.frame; openLayout() },
    { check("배열창이 지금 배열로 열림", text().contains("키패드 배열") && saveOn()); choose("6칸"); let p = views().compactMap { $0 as? NSPopUpButton }.filter { $0.itemTitles.contains("6칸") }; p[1].selectItem(withTitle: "6칸"); p[1].sendAction(p[1].action, to: p[1].target) },
    { check("너무 많으면 저장 막음", !saveOn() && text().contains("12개까지")); choose("3×3, 노브 2개") },
    { check("고른 배열은 저장 가능", saveOn())
      snap(NSApp.modalWindow?.contentView, "layout")
      press("취소") },
    { check("배열 취소", p0.pad.layout_.grid == Grid()); openLayout() },
    { choose("3×3, 노브 2개"); press("저장") },
    { check("배열 저장과 창 크기", p0.pad.geo.keys.count == 9 && fits() && file().contains("\"rows\" : 3")); sent = []; click(p0.pad.geo.keys[8]) },
    { check("새 키 편집창", text().contains("3행 3열 키")); top()?.makeFirstResponder(recorder()); key(3, [.command]) },
    { send(p0) },
    { check("새 키는 9번으로 전송", sent.last == packets(id: 9, shortcut: "⌘F")!); press("나중에 확인") },
    { click(p0.pad.geo.actions[1][1]) },
    { check("둘째 노브 편집창", text().contains("노브 2 누르기")); pick("음소거"); send(p0) },
    { check("둘째 노브는 17번으로 전송", sent.last == packets(id: 17, shortcut: "음소거")!); press("나중에 확인") },
    { sent = []; restore(1) },
    { press("되돌리기") },
    { check("둘째 노브만 되돌림", sent == (0..<3).map { packets(id: 16 + $0, shortcut: zoomKnob[$0].shortcut)! }); press("확인") },
    { openLayout() },
    { choose("3×2, 노브 1개"); views().compactMap { $0 as? NSButton }.first { $0.title == "키 번호 직접 지정" }?.performClick(nil); setIDs("1 2 3 4 5 5") },
    { check("겹친 번호는 저장 막음", !saveOn() && text().contains("두 번")); setIDs("6 5 4 3 2 1") },
    { press("저장") },
    { check("줄여도 숨은 내용 유지", fits() && file().contains("cmd+f")); check("원래 자리로 돌아옴", p0.win.frame == big); sent = []; check("번호가 바뀌면 점 표시", p0.unsent.count == 6); later { p0.sendAll() } },
    { check("지정한 번호로 전송", sent.first == packets(id: 6, shortcut: p0.pad.layout_[0].shortcut)!); press("나중에 확인") },
    { key(53, []) },
    { check("Esc로 편집 모드 끝내기", !p0.pad.editing && p0.win.frame == small && fits() && p0.win.level == d.level) },
  ]
  // ---- 아이콘과 색
  steps += [
    { later { p0.prompt(3) } },
    { let note = views().compactMap { $0 as? NSTextField }.first { $0.isEditable }!
      note.stringValue = "SVN 커밋"; NotificationCenter.default.post(name: NSControl.textDidChangeNotification, object: note)
      check("설명에 맞춰 아이콘 추천", iconButton()?.title == "자동: 커밋"); snap(top()?.contentView, "editor")
      let box = { views().first { ($0 as? NSButton)?.title == "이 키에 단축키 표시" } }, low = top()!.contentView!.frame.height
      check("덜 쓰는 항목은 접혀 있음", box()?.isHidden == true && !overlap()); press("더 보기: 색, 이어서 입력, 표시")
      check("펼치면 보임", box()?.isHidden == false && !overlap() && top()!.contentView!.frame.height > low); snap(top()?.contentView, "editor-more")
      check("펼쳐도 배열을 가리지 않음", !p0.win.frame.insetBy(dx: 1, dy: 1).intersects(top()!.frame.insetBy(dx: 14, dy: 14)))
      press("접기"); check("다시 접힘", box()?.isHidden == true); let b = iconButton(); later { b?.performClick(nil) } },
    { check("아이콘 고르기 창", text().contains("아이콘 고르기") && !buttonOn("글자로 쓰기")); snap(NSApp.modalWindow?.contentView, "icons")
      let f = views().compactMap { $0 as? NSSearchField }.first!; f.stringValue = "없는말"; NotificationCenter.default.post(name: NSControl.textDidChangeNotification, object: f); check("찾은 것이 없으면 안내", text().contains("맞는 아이콘이 없습니다"))
      f.stringValue = "copy"; NotificationCenter.default.post(name: NSControl.textDidChangeNotification, object: f)
      let hits = views().compactMap { $0 as? NSButton }.filter { $0.toolTip != nil }; check("영어로도 찾음", hits.map(\.toolTip) == ["복사"]); hits.first?.performClick(nil) },
    { check("고른 아이콘 표시", iconButton()?.title == "복사"); press("더 보기: 색, 이어서 입력, 표시"); swatch("보라"); snap(top()?.contentView, "editor2"); press("완료") },
    { check("아이콘과 색 저장", p0.pad.layout_[3] == Cell("⇧⌘R", "SVN 커밋", icon: "copy", color: "purple") && file().contains("\"icon\" : \"copy\"") && file().contains("\"color\" : \"purple\"")); later { p0.prompt(3) } },
    { let b = iconButton(); later { b?.performClick(nil) } },
    { let f = views().compactMap { $0 as? NSTextField }.first { $0.placeholderString == "🚀, PR" }!; f.stringValue = "ABCD"; NotificationCenter.default.post(name: NSControl.textDidChangeNotification, object: f)
      check("글자는 3자까지", f.stringValue == "ABC" && buttonOn("글자로 쓰기")); press("글자로 쓰기") },
    { check("글자 아이콘", iconButton()?.title == "글자: ABC"); let b = iconButton(); later { b?.performClick(nil) } },
    { press("자동으로") },
    { check("자동으로 되돌리기", iconButton()?.title == "자동: 커밋"); press("취소") },
    { check("취소하면 그대로", p0.pad.layout_[3].icon == "copy") },
    // 키마다 단축키 표시
    { p0.setEditing(false); keep = p0.pad.layout_; later { p0.prompt(3) } },
    { let b = views().compactMap { $0 as? NSButton }.first { $0.title == "이 키에 단축키 표시" }!, l = { p0.pad.layout_ }
      check("키별 표시는 설정을 따라 시작", b.state == .on && l()[3].shows == nil); b.performClick(nil)
      check("이 키만 숨김으로 바뀜", !p0.pad.shows(l()[3]) && p0.pad.shows(l()[4])); snap(top()?.contentView, "showbox")
      b.performClick(nil); check("다시 켜면 설정을 따름", l()[3].shows == nil); b.performClick(nil); press("완료") },
    { check("키별 숨김 저장", p0.pad.layout_[3].shows == false && file().contains("showShortcut") && p0.unsent.isEmpty); snap(p0.pad, "hide-one-edit"); check("편집하는 동안에는 숨긴 키도 보임", p0.pad.editing && !p0.pad.subtitle(p0.pad.layout_[3]).isEmpty)
      p0.setEditing(false); check("편집이 끝나면 그 키만 숨김", p0.pad.subtitle(p0.pad.layout_[3]).isEmpty && !p0.pad.subtitle(p0.pad.layout_[4]).isEmpty); snap(p0.pad, "hide-one")
      d.setShowKeys(false); later { p0.prompt(4) } },
    { let b = views().compactMap { $0 as? NSButton }.first { $0.title == "이 키에 단축키 표시" }!; check("설정에서 끄면 꺼진 채로 시작", b.state == .off); b.performClick(nil); press("완료") },
    { p0.setEditing(false); let l = p0.pad.layout_; check("이 키만 표시", l[4].shows == true && !p0.pad.subtitle(l[4]).isEmpty && p0.pad.subtitle(l[3]).isEmpty && p0.pad.subtitle(l[0]).isEmpty); snap(p0.pad, "show-one")
      d.setShowKeys(true); p0.pad.layout_ = keep; try? p0.save(); p0.changed(); check("표시 시험 전으로 되돌림", !file().contains("showShortcut")) },
    { later { p0.prompt(Layout.knobIndex(0, 1)) } },
    { check("노브에는 키별 표시가 없음", !views().contains { ($0 as? NSButton)?.title == "이 키에 단축키 표시" }); press("취소") },
    // 여러 키 이어서 입력
    { p0.setEditing(true); keep = p0.pad.layout_; later { p0.prompt(4) } },
    { let b = views().compactMap { $0 as? NSButton }.first { $0.title.hasPrefix("여러 키 이어서") }!; check("이어서 입력은 꺼진 채로 시작", b.state == .off)
      let v = views().filter { $0.superview === top()?.contentView && !$0.isHidden && $0.frame.height > 0 && ($0 is NSControl) }; check("편집창 칸이 겹치지 않음", v.indices.allSatisfy { i in v.indices.allSatisfy { $0 == i || !v[i].alignmentRect(forFrame: v[i].frame).insetBy(dx: 1, dy: 1).intersects(v[$0].alignmentRect(forFrame: v[$0].frame).insetBy(dx: 1, dy: 1)) } })
      b.performClick(nil); for c: UInt16 in [18, 19, 20, 21, 23, 22, 26, 28, 25, 29, 18] { key(c, []) } },
    { check("숫자 10개까지 이어서 기록", recorder()?.stringValue == "1234567890" && p0.pad.layout_[4].shortcut == "1234567890"); check("6개부터 안내", text().contains("이어서 5개까지만 나오는 키패드도 있습니다")); snap(top()?.contentView, "chain"); key(51, []); key(8, [.control]) },
    { check("지우기는 마지막 하나만", recorder()?.stringValue == "123456789"); key(29, []) },
    { sent = []; send(p0) },
    { check("이어서 입력을 한 번에 전송", sent == [packets(id: p0.pad.layout_.deviceID(4), shortcut: "1234567890")!] && file().contains("1 2 3 4 5 6 7 8 9 0") && text().contains("○ 아랫줄 가운데 키: 1234567890")); for c: UInt16 in [18, 19, 20, 21, 23] { key(c, []) } },
    { check("일부만 들어오면 안내", text().contains("12345 입력이 들어왔습니다")); for c: UInt16 in [18, 19, 20, 21, 23, 22, 26, 28, 25, 29] { key(c, []) } },
    { check("열 개가 다 들어오면 확인", text().contains("키패드에 저장됐습니다")); snap(p0.pad, "chain-pad"); press("확인") },
    { for c: UInt16 in [18, 19, 20, 21, 23, 22, 26, 28, 25, 29] { key(c, []) } },
    { check("편집 모드에서 눌러 열기", text().contains("아랫줄 가운데 키") && views().compactMap { $0 as? NSButton }.first { $0.title.hasPrefix("여러 키 이어서") }?.state == .on); press("취소") },
    { p0.pad.layout_ = keep; try? p0.save(); d.infos[0].sent = keep.asSent; p0.changed(); check("시험 전으로 되돌림", p0.unsent.isEmpty) },
    // 보내지 않고 편집 끝내기
    { p0.swap(0, 1); key(53, []) },
    { check("보내지 않고 끝내면 알림", text().contains("2개를 아직 보내지 않았습니다") && p0.pad.editing); press("나중에") },
    { check("나중에를 고르면 점만 남기고 끝냄", !p0.pad.editing && p0.unsent == [0, 1]); p0.setEditing(true); boom = true; later { p0.toggleEdit() } },
    { press("보내기") },
    { check("보내지 못하면 알림", text().contains("시험용 실패")); press("확인") },
    { check("보내지 못하면 편집 모드에 남음", p0.pad.editing && p0.unsent == [0, 1]); boom = false; sent = []; later { p0.toggleEdit() } },
    { press("보내기") },
    { check("알림에서 바로 보냄", sent.count == 2 && text().contains("○ 윗줄 왼쪽 키")); press("나중에 확인") },
    { check("다 보내면 편집을 끝냄", !p0.pad.editing && p0.unsent.isEmpty && NSApp.modalWindow == nil); p0.swap(0, 1); d.infos[0].sent = keep.asSent; p0.changed(); p0.setEditing(true); key(53, []) },
    { check("보낼 것이 없으면 바로 끝냄", !p0.pad.editing && NSApp.modalWindow == nil && p0.pad.layout_ == keep) },
  ]
  // ---- 키패드 여러 개
  steps += [
    { p0.setEditing(false); check("한 개일 때는 포트를 묻지 않음", Set(ports) == [A] && d.infos[0].port == nil && p0.pad.title.isEmpty); later { d.addPad() } },
    { press("취소") },
    // 설정 창
    { let e = NSEvent.mouseEvent(with: .rightMouseDown, location: p0.pad.convert(NSPoint(x: 30, y: 30), to: nil), modifierFlags: [], timestamp: 0, windowNumber: p0.win.windowNumber, context: nil, eventNumber: 0, clickCount: 1, pressure: 1)!
      let t = p0.pad.menu(for: e)!.items.map(\.title).filter { !$0.isEmpty }; check("짧은 우클릭 메뉴", t == ["윗줄 왼쪽 키 고치기…", "편집 모드", "설정…", "종료"]); print("     ", t)
      check("메뉴 막대 메뉴", trayTitles() == ["배열 창 보이기", "편집 모드", "설정…", "종료"])
      p0.pad.inside = true; check("마우스를 올리면 버튼이 나옴", !p0.pad.bar.isHidden && p0.pad.bounds.contains(p0.pad.bar.frame)); p0.pad.layoutSubtreeIfNeeded(); snap(p0.pad, "hover")
      let b = p0.pad.bar.subviews.compactMap { $0 as? NSButton }; b[0].performClick(nil); check("편집 버튼", p0.pad.editing && p0.pad.bar.isHidden); p0.setEditing(false); check("편집이 끝나면 다시 나옴", !p0.pad.bar.isHidden)
      p0.pad.inside = false; check("마우스가 나가면 숨김", p0.pad.bar.isHidden); b[1].performClick(nil) },
    { let v = subs(d.settings.window.contentView!); snap(d.settings.window.contentView, "settings1")
      check("모양부터 열림", settingsText().contains("불투명도") && !settingsText().contains("USB")); settingsTab(1); snap(d.settings.window.contentView, "settings-pad")
      check("설정 창이 열림", d.settings.window.isVisible && !settingsText().contains("불투명도") && settingsText().contains("키 3×2, 노브 1개") && settingsText().contains("연결됨"))
      settingsTab(0); let s = v.compactMap { $0 as? NSSegmentedControl }.first { $0.segmentCount == 3 }!; s.selectedSegment = 2; s.sendAction(s.action, to: s.target); check("크기 바꾸기", d.scale == 140 && fits()); s.selectedSegment = 1; s.sendAction(s.action, to: s.target)
      let o = v.compactMap { $0 as? NSSlider }.first!; o.integerValue = 72; o.sendAction(o.action, to: o.target); check("불투명도는 5% 단위로 바로 적용", d.opacity == 70 && abs(p0.pad.backAlpha - 0.7) < 0.001 && settingsText().contains("70%")); d.setOpacity(100)
      let m = v.compactMap { $0 as? NSPopUpButton }.first { $0.itemTitles.contains("항상 위") }!; m.selectItem(withTitle: "항상 위"); m.sendAction(m.action, to: m.target); check("창 위치 바꾸기", d.mode == 2 && p0.win.level == .floating)
      let k = v.compactMap { $0 as? NSButton }.first { $0.title == "키에 단축키 표시" }!, size = p0.win.frame.size, key = Cell("⌃C", "복사"), bare = Cell("⌃C", "")
      check("단축키 표시가 기본", k.state == .on && d.showKeys && p0.pad.subtitle(key) == "⌃C"); k.performClick(nil)
      check("단축키 숨기기", !d.showKeys && ud.object(forKey: "showKeys") as? Bool == false && p0.pad.subtitle(key).isEmpty && p0.pad.subtitle(bare).isEmpty && p0.win.frame.size == size); snap(p0.pad, "nokeys")
      p0.setEditing(true); check("편집하는 동안에는 단축키가 보임", p0.pad.subtitle(key) == "⌃C"); p0.setEditing(false); check("편집이 끝나면 다시 숨김", p0.pad.subtitle(key).isEmpty)
      k.performClick(nil); check("단축키 다시 표시", d.showKeys && p0.pad.subtitle(key) == "⌃C")
      settingsTab(1); later { settingsPress("바꾸기…") } },
    { check("설정에서 배열 바꾸기", text().contains("키패드 배열")); press("취소") },
    { p0.setEditing(true); d.settings.window.makeKey(); post(3, .command, d.settings.window) },
    { check("설정 창의 키는 편집에 쓰지 않음", d.editor == nil && p0.pad.editing); post(53, [], d.settings.window) },
    { check("Esc로 설정 창 닫기", !d.settings.window.isVisible && p0.pad.editing); p0.setEditing(false); p0.openSettings(); later { settingsPress("키패드 창 추가…") } },
    { check("추가 창", text().contains("키패드 창 추가") && text().contains("키패드 2")); press("추가") },
    { check("추가한 키패드가 설정에 나옴", settingsText().contains("키패드 2") && settingsText().contains("아직 지정하지 않음")); snap(d.settings.window.contentView, "settings2"); d.settings.window.close() },
    { check("창 두 개와 이름", d.pads.count == 2 && p0.pad.title == "키패드 1" && p1.pad.title == "키패드 2" && fits())
      check("창이 겹치지 않음", !p0.win.frame.intersects(p1.win.frame)); check("설정 파일도 따로", FileManager.default.fileExists(atPath: folder.appendingPathComponent("keys-2.json").path))
      check("메뉴 막대에 키패드마다", trayTitles().contains("키패드 2 · 편집 모드")); snap(p0.pad, "pad1"); ports = []; plugged = [USBPad(entry: 1, port: A), USBPad(entry: 2, port: B)]; edit0(p1) },
    { check("안내에 이름 표시", text().contains("키패드 2 · ")); top()?.makeFirstResponder(recorder()); key(3, [.command]) },
    { check("새 창은 점으로 시작", text().contains("아직 키패드에 보내지 않았습니다")); send(p1) },
    { check("모르면 다시 꽂으라고 물음", title().contains("'키패드 2'의 키패드를 뺐다가") && ports.isEmpty); snap(NSApp.modalWindow?.contentView, "port")
      check("두 개면 바로 고를 수 없음", views().compactMap { $0 as? NSButton }.first { $0.title.hasPrefix("지금 꽂힌") }?.isEnabled == false); plugged = [USBPad(entry: 1, port: A)] },
    { check("빼면 개수 표시", text().contains("1개")); plugged.append(USBPad(entry: 3, port: B)) },
    { check("다시 꽂은 키패드로 전송", ports == [B] && d.infos[1].port == B && d.infos[0].port == nil); press("나중에 확인") },
    { check("다른 창은 그대로", p1.pad.layout_[0].shortcut == "⌘F" && !file().isEmpty && p0.pad.layout_[0].shortcut != "⌘F"); edit0(p1) },
    { pick("음소거"); send(p1) },
    { check("다음부터는 묻지 않음", ports == [B, B]); press("나중에 확인") },
    { edit0(p0) },
    { pick("재생/정지"); send(p0) },
    { check("첫 창도 처음에는 물음", title().contains("'키패드 1'")); press("취소") },
    { check("취소하면 보내지 않음", ports == [B, B] && NSApp.modalWindow == nil && p0.unsent == [0]); plugged = [USBPad(entry: 3, port: B)]; later { p0.sendAll() } },
    { check("다른 창의 포트면 알림", text().contains("'키패드 2' 창에 지정")); press("지금 꽂힌 키패드입니다") },
    { check("포트를 옮겨 전송", ports == [B, B, B] && d.infos[0].port == B && d.infos[1].port == nil); press("나중에 확인") },
    { plugged = []; edit0(p0) },
    { pick("음소거"); send(p0) },
    { check("없으면 알림", text().contains("연결되어 있지 않습니다") && ports.count == 3); press("확인") },
    { later { p0.markSame() } },
    { check("같음으로 표시하기 전에 물음", text().contains("이미 같나요")); press("이미 같습니다") },
    { check("보내지 않고 점만 지움", p0.unsent.isEmpty && ports.count == 3) },
    { p0.setEditing(true); p1.setEditing(true); check("편집 모드는 한 창만", !p0.pad.editing && p1.pad.editing); mediaKey(7) },
    { check("편집 중인 창의 키를 엶", text().contains("키패드 2 · ")); press("취소") },
    { key(53, []) },
    { later { p1.rename() } },
    { views().compactMap { $0 as? NSTextField }.first { $0.isEditable }?.stringValue = "키패드 1"; press("저장") },
    { check("같은 이름 막음", text().contains("이미 있는 이름") && d.infos[1].name == "키패드 2"); press("확인") },
    { let saved = try? JSONDecoder().decode([PadInfo].self, from: ud.data(forKey: "pads")!); check("창 목록 저장", saved == d.infos && saved?.count == 2); later { p1.removeSelf() } },
    { check("없애기 전에 물음", text().contains("없앨까요")); press("없애기") },
    { check("하나 남으면 이름 줄 없음", d.pads.count == 1 && d.infos.count == 1 && p0.pad.title.isEmpty && fits() && !file().isEmpty && !FileManager.default.fileExists(atPath: folder.appendingPathComponent("keys-2.json").path)) },
    // 눌러서 채우기
    { plugged = [USBPad(entry: 1, port: A)]; d.infos[0].asked = nil; later { d.offerFill() } },
    { check("내용이 있으면 묻지 않음", NSApp.modalWindow == nil); keep = p0.pad.layout_; p0.pad.layout_ = Layout(keys: [], knobs: []); try? p0.save(); d.infos[0].sent = [:]; plugged = []; later { d.offerFill() } },
    { check("키패드가 없으면 묻지 않음", NSApp.modalWindow == nil && d.infos[0].asked == nil); plugged = [USBPad(entry: 1, port: A)]; later { d.offerFill() } },
    { check("빈 배열에 연결되면 물음", text().contains("키를 눌러 채울까요")); press("나중에") },
    { later { d.offerFill() } },
    { check("한 번만 물음", NSApp.modalWindow == nil); sent = []; p0.openSettings(); later { settingsPress("키를 눌러 채우기…") } },
    { check("채우기 시작", d.fill != nil && !d.settings.window.isVisible && p0.pad.editing && text().contains("윗줄 왼쪽 키를 누르세요") && trayTitles() == ["배열 창 보이기", "종료"] && p0.pad.subviews.filter { $0 is NSButton && !$0.isHidden }.count == 1 && p0.pad.selected == 0); key(8, [.command]) },
    { check("들어온 값으로 채우고 다음 칸으로", p0.pad.layout_[0] == Cell("⌘C", "복사") && text().contains("2 / 9") && !file().contains("cmd+c")); key(8, [.command]); key(8, [.command]) },
    { check("이어서 들어온 같은 입력은 무시", d.fill?.session.step == 1 && text().contains("2 / 9")); later { d.fill?.got("⌘C") } },
    { check("이미 넣은 값이면 확인", text().contains("이미 넣었습니다") && views().contains { ($0 as? NSButton)?.title == "이 칸도 같음" && !$0.isHidden }); snap(top()?.contentView, "fill-same")
      let b = views().compactMap { $0 as? NSButton }.filter { !$0.isHidden }.map { $0.alignmentRect(forFrame: $0.frame) }; check("채우기 버튼이 겹치지 않음", b.count == 4 && b.indices.allSatisfy { i in b.indices.allSatisfy { $0 == i || !b[i].intersects(b[$0]) } }); press("이 칸도 같음") },
    { check("같은 값 넣기", p0.pad.layout_[1] == Cell("⌘C", "복사") && d.fill?.session.step == 2); press("이전") },
    { key(1, [.control, .option]) },
    { check("이전 칸을 다시 채움", p0.pad.layout_[1] == Cell("⌃⌥S") && d.fill?.session.step == 2); key(10, []) },
    { check("모르는 키 안내", text().contains("저장할 수 없는 키") && d.fill?.session.step == 2); snap(p0.pad, "fill"); snap(top()?.contentView, "fill-pop"); press("건너뛰기") },
    { click(p0.pad.rect(5)) },
    { check("칸을 눌러 옮기기", text().contains("아랫줄 오른쪽 키")); mediaKey(7) },
    { check("미디어 키도 채움", p0.pad.layout_[5] == Cell("음소거", "음소거") && text().contains("노브 왼쪽으로 돌리기") && text().contains("한 칸만")); for _ in 0..<3 { key(69, [.command, .numericPad]) } },
    { check("노브를 여러 칸 돌려도 하나만", d.fill?.session.step == 7 && p0.pad.layout_[12] == Cell("⌘Num+", "확대")); key(82, [.command, .numericPad]) },
    { key(78, [.command, .numericPad]) },
    { check("끝나면 요약", text().contains("6칸을 채웠습니다") && text().contains("건너뛴 3칸")); snap(top()?.contentView, "fill-end"); press("저장") },
    { check("채운 값 저장", d.fill == nil && p0.pad.editing && file().contains("ctrl+alt+s") && file().contains("mute") && p0.pad.layout_[2].shortcut.isEmpty)
      check("점이 없고 키패드에 보내지 않음", p0.unsent.isEmpty && sent.isEmpty && d.infos[0].sent == [1: "cmd+c", 2: "ctrl+alt+s", 6: "mute", 13: "cmd+num_plus", 14: "cmd+num_0", 15: "cmd+num_minus"]); p0.setEditing(false); saved = file(); p0.startFill() },
    { for c: UInt16 in [18, 19, 20] { key(c, []) } },
    { check("이어서 들어온 숫자는 한 칸에", p0.pad.layout_[0] == Cell("123") && d.fill?.session.step == 1); press("이전") },
    { key(9, [.command]) },
    { check("다시 채우기 미리보기", p0.pad.layout_[0] == Cell("⌘V", "붙여넣기")); key(53, [.command]) },
    { check("조합 Esc는 저장할 수 없는 키로 안내", d.fill != nil && NSApp.modalWindow == nil && text().contains("저장할 수 없는 키")); key(19, []); key(53, []) },
    { check("Esc가 들어오면 버릴지 물음", text().contains("채운 2칸을 버릴까요") && p0.pad.layout_[1] == Cell("2")); press("계속 채우기") },
    { check("계속 채우면 그대로", d.fill?.session.step == 2 && p0.pad.layout_[0] == Cell("⌘V", "붙여넣기")); key(53, []) },
    { press("버리기") },
    { check("Esc로 취소하면 원래대로", d.fill == nil && !p0.pad.editing && p0.pad.layout_[0] == Cell("⌘C", "복사") && file() == saved && fits()); p0.startFill(); key(53, []) },
    { check("채운 것이 없으면 Esc로 바로 취소", d.fill == nil && NSApp.modalWindow == nil && file() == saved); p0.startFill(); p0.setEditing(false) },
    { check("편집을 끝내면 함께 취소", d.fill == nil && !p0.pad.editing && file() == saved); p0.pad.layout_ = keep; try? p0.save()
      let was = file(); d.startBlank(d.infos[0]); d.startBlank(PadInfo(file: "keys-9.json")); let l = try? JSONDecoder().decode(Layout.self, from: Data(contentsOf: folder.appendingPathComponent("keys-9.json")))
      check("설정 파일이 없을 때만 빈 배열로 만듦", l?.isBlank == true && file() == was) },
    // 키캡 색과 노브 그림
    { p0.openSettings(); let s = settingsViews().compactMap { $0 as? NSSegmentedControl }.last!; check("키캡은 검정으로 시작", s.selectedSegment == 0 && !p0.pad.white)
      s.selectedSegment = 1; s.sendAction(s.action, to: s.target); let saved = try? JSONDecoder().decode([PadInfo].self, from: ud.data(forKey: "pads")!)
      check("흰 키캡 저장", p0.pad.white && saved?.first?.cap == "white"); snap(d.settings.window.contentView, "settings-cap"); d.settings.window.close()
      p0.pad.layout_ = sample(Grid()); try? p0.save(); d.infos[0].sent = p0.pad.layout_.asSent; p0.changed(); p0.setEditing(true); p0.setEditing(false); snap(p0.pad, "white-3x2")
      d.setOpacity(30); snap(p0.pad, "white-3x2-30"); d.setOpacity(100); p0.setEditing(true); d.infos[0].sent?[3] = nil; p0.pad.selected = 1; p0.changed(); p0.pad.layoutSubtreeIfNeeded(); snap(p0.pad, "white-3x2-edit"); p0.pad.selected = nil; p0.setEditing(false)
      p0.setWhite(false); check("다시 검정으로", !p0.pad.white && d.infos[0].cap == nil); d.infos[0].sent = p0.pad.layout_.asSent; p0.changed(); snap(p0.pad, "black-3x2"); d.setOpacity(30); snap(p0.pad, "black-3x2-30"); p0.setEditing(true); p0.pad.layoutSubtreeIfNeeded(); snap(p0.pad, "all-sent-30"); d.setOpacity(100); p0.pad.layoutSubtreeIfNeeded(); snap(p0.pad, "all-sent")
      let shown = { p0.pad.subviews.filter { $0 is NSButton && !$0.isHidden }.count }; check("다 보냈으면 보내기 버튼 대신 상태 표시", shown() == 1); d.infos[0].sent?[3] = nil; p0.changed(); check("보낼 것이 있으면 버튼 표시", shown() == 2); d.infos[0].sent = p0.pad.layout_.asSent; p0.changed(); p0.setEditing(false); later { p0.editLayout() } },
    { choose("4×3, 노브 2개"); snap(NSApp.modalWindow?.contentView, "layout-4x3"); press("저장") },
    { let l = p0.pad.layout_; check("4×3에 노브 2개", l.grid == Grid(columns: 4, rows: 3, knobs: [.right, .right]) && fits() && p0.pad.geo.panels.allSatisfy { Geometry.style($0) == .dial })
      p0.pad.layout_ = sample(l.grid); try? p0.save(); d.infos[0].sent = p0.pad.layout_.asSent; p0.changed(); snap(p0.pad, "black-4x3"); p0.setWhite(true); snap(p0.pad, "white-4x3"); p0.setWhite(false)
      p0.setEditing(true); d.infos[0].sent?[6] = nil; p0.changed(); p0.pad.layoutSubtreeIfNeeded(); snap(p0.pad, "black-4x3-edit"); p0.setEditing(false)
      p0.pad.layout_ = sample(Grid(columns: 3, rows: 2, knobs: [.top])); try? p0.save(); p0.setEditing(true); p0.setEditing(false); snap(p0.pad, "black-top")
      p0.pad.layout_ = keep; try? p0.save(); d.infos[0].sent = keep.asSent; p0.changed() },
    { ud.set(80, forKey: "scale"); p0.pad.layout_.grid = Grid(columns: 1, rows: 2, knobs: []); try? p0.save(); p0.setEditing(true); p0.pad.layoutSubtreeIfNeeded()
      let b = p0.pad.subviews.compactMap { $0 as? NSButton }.map(\.frame), keys = [0, 1].map(p0.pad.rect), inside = p0.pad.bounds
      check("버튼 글자가 잘리지 않음", subs(p0.pad).compactMap { $0 as? NSButton }.allSatisfy { $0.fittingSize.width <= $0.frame.width + 0.5 })
      check("좁은 배열에서도 버튼이 들어감", fits() && b.count == 2 && b.allSatisfy(inside.contains) && !b[0].intersects(b[1]) && !b.contains { x in keys.contains { $0.intersects(x) } }); snap(p0.pad, "narrow"); p0.setEditing(false); p0.pad.inside = true; check("좁은 배열에서도 마우스 버튼이 들어감", p0.pad.bounds.contains(p0.pad.bar.frame)); p0.pad.inside = false
      p0.pad.layout_ = sample(Grid()); try? p0.save(); d.infos[0].sent = p0.pad.layout_.asSent; p0.setEditing(true); p0.setEditing(false); snap(p0.pad, "small"); d.setShowKeys(false); p0.setEditing(true); p0.pad.layoutSubtreeIfNeeded(); snap(p0.pad, "small-hidden-edit"); p0.setEditing(false) },
    { try? FileManager.default.removeItem(at: folder); ud.removePersistentDomain(forName: suite); print(failures == 0 ? "PASS" : "FAILED: \(failures)"); exit(failures == 0 ? 0 : 1) },
  ]
  RunLoop.main.add(Timer(timeInterval: 0.5, repeats: true) { _ in steps.removeFirst()() }, forMode: .common)
}
#endif
