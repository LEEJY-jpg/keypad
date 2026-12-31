import XCTest
@testable import KeypadCore

private let shared = URL(fileURLWithPath: #filePath).deletingLastPathComponent().appendingPathComponent("../../../shared").standardized
private func json(_ n: String) throws -> [String: Any] {
  try XCTUnwrap(JSONSerialization.jsonObject(with: Data(contentsOf: shared.appendingPathComponent(n))) as? [String: Any])
}
private func hex(_ s: String) -> [UInt8] {
  stride(from: 0, to: s.count, by: 2).map { UInt8(s.dropFirst($0).prefix(2), radix: 16)! }
}

final class CoreTests: XCTestCase {
  func testTableMatchesSharedKeycodes() throws {
    let j = try json("keycodes.json"), h = { (x: UInt8) in String(format: "0x%02X", x) }
    XCTAssertEqual(j["keys"] as? [String: String], Dictionary(uniqueKeysWithValues: keyTable.map { ($0.name, h($0.usb)) }))
    XCTAssertEqual(j["media"] as? [String: String], Dictionary(uniqueKeysWithValues: mediaTable.map { ($0.name, h($0.usb)) }))
    XCTAssertEqual(j["modifiers"] as? [String: Int], Dictionary(uniqueKeysWithValues: Shortcut.mods.map { ($0.name, Int($0.bit)) }))
    XCTAssertEqual(Set(keyTable.map(\.macKey)).count, keyTable.count)
  }

  func testFill() {
    let old = Layout(keys: [["⌃⌥S", "가"], ["⌘C", "내 복사"]], knobs: [])
    var f = FillSession(old)
    XCTAssertEqual(f.press("⌃⌥S"), .filled)
    XCTAssertEqual(f.press("⌃⌥S"), .same(0)); XCTAssertEqual(f.press(nil), .unknown); XCTAssertEqual(f.current, 1)
    XCTAssertEqual(f.press("⌘V"), .filled); XCTAssertEqual(f.press("⌘C"), .filled); f.skip()
    XCTAssertEqual(f.layout[0], ["⌃⌥S", "가"]); XCTAssertEqual(f.layout[1], ["⌘V", "붙여넣기"]); XCTAssertEqual(f.layout[2], ["⌘C", "내 복사"])
    XCTAssertEqual(f.sent, [1: "ctrl+alt+s", 2: "cmd+v", 3: "cmd+c"]); XCTAssertEqual(f.layout.unsent(f.sent), [])
    f.go(1); f.skip(); XCTAssertEqual(f.layout[1], old[1]); XCTAssertEqual(f.current, 2)
    // 지정한 키 번호로 기록
    var g = FillSession(Layout(grid: Grid(columns: 2, rows: 1, knobs: [], keyIds: [2, 1]), keys: [], knobs: []))
    XCTAssertTrue(g.old.isBlank); _ = g.press("A"); XCTAssertEqual(g.sent, [2: "a"])
  }
  func testCommonLabels() {
    for (k, label) in commonLabels {
      XCTAssertEqual(Shortcut(neutral: k)?.neutral, k)
      XCTAssertFalse(Icon.suggest(Cell("", label)).isEmpty, label)
    }
    XCTAssertEqual(Icon.suggest(Cell("", "실행 취소")).first?.name, "undo")
    XCTAssertEqual(commonLabel("음소거"), "음소거"); XCTAssertEqual(commonLabel("⌃⌥S"), "")
  }

  func testVectors() throws {
    let j = try json("test-vectors.json"), size = try XCTUnwrap(j["packetSize"] as? Int)
    let controls = (1...12).map { "key\($0)" } + ["knob", "knob2", "knob3"].flatMap { k in ["left", "press", "right"].map { "\(k)_\($0)" } }
    let vectors = try XCTUnwrap(j["vectors"] as? [[String: Any]])
    XCTAssertFalse(vectors.isEmpty)
    for v in vectors {
      let name = v["shortcut"] as! String, key = try XCTUnwrap(controls.firstIndex(of: v["control"] as! String))
      let want = (v["packets"] as! [String]).map { p in hex(p) + [UInt8](repeating: 0, count: size - p.count / 2) }
      XCTAssertEqual(packets(id: key + 1, shortcut: try XCTUnwrap(Shortcut(neutral: name))), want, name)
    }
    for s in j["invalid"] as! [String] { XCTAssertNil(Shortcut(neutral: s), s) }
  }

  func testEveryShortcutRoundTrips() {
    for k in keyTable {
      for bits in 0..<16 {
        let s = (Shortcut.mods.filter { UInt8(bits) & $0.bit != 0 }.map(\.name) + [k.name]).joined(separator: "+")
        XCTAssertEqual(Shortcut(neutral: s)?.neutral, s)
        XCTAssertEqual(Shortcut(neutral: s).flatMap { Shortcut(display: $0.display) }?.neutral, s)
      }
    }
    for m in mediaTable { XCTAssertEqual(Shortcut(display: m.symbol)?.neutral, m.name); XCTAssertEqual(Shortcut(neutral: m.name)?.display, m.symbol) }
  }

  func testShows() throws {
    var l = Layout(keys: [Cell("⌃C", "복사", shows: false), Cell("⌃V", "붙여넣기", shows: true), Cell("⌃X", "오려두기")], knobs: [])
    let s = String(decoding: try JSONEncoder().encode(l), as: UTF8.self)
    XCTAssertEqual(s.components(separatedBy: "showShortcut").count, 3)
    XCTAssertEqual(try JSONDecoder().decode(Layout.self, from: Data(s.utf8)), l)
    l.swap(0, 1); XCTAssertEqual([l[0].shows, l[1].shows], [true, false])
  }
  func testSequences() {
    let show = { (s: String) in Shortcut(neutral: s)?.display }
    for (n, d) in ["1 2 3 4 5": "12345", "a": "A", "f 1": "F 1", "shift+a b": "⇧A B", "num_1 num_2": "Num1 Num2", "1 1": "11"] {
      XCTAssertEqual(show(n), d); XCTAssertEqual(Shortcut(display: d)?.neutral, n, d)
    }
    // 이미 쓰던 표시는 그대로 읽는다.
    XCTAssertEqual(Shortcut(display: "F1")?.neutral, "f1"); XCTAssertEqual(Shortcut(display: "⌃⌥ S")?.neutral, "ctrl+alt+s"); XCTAssertEqual(Shortcut(display: "다음 곡")?.neutral, "next_track")
    for bad in ["12345678901", "1 ⌃C", "1 음소거", "메모", ""] { XCTAssertNil(Shortcut(display: bad), bad) }
    XCTAssertEqual(Shortcut(display: "12")?.strokes.map(\.neutral), ["1", "2"]); XCTAssertEqual(Shortcut(display: "⌃C")?.strokes, [])
    // 두 키를 이은 모든 표시가 다시 읽힌다.
    for a in keyTable { for b in keyTable { let s = "\(a.name) \(b.name)"; XCTAssertEqual(show(s).flatMap { Shortcut(display: $0) }?.neutral, s) } }
    var f = FillSession(Layout(keys: [], knobs: []))
    XCTAssertEqual(f.press("12345"), .filled); XCTAssertEqual(f.layout[0], Cell("12345")); XCTAssertEqual(f.sent, [1: "1 2 3 4 5"])
  }

  private func decode(_ s: String) throws -> Layout { try JSONDecoder().decode(Layout.self, from: Data(s.utf8)) }

  func testOldSettingsAreReadAndSavedAsVersion3() throws {
    let a = try decode(#"{"keys":[["⌃⌥S","동기화"],["메모"]],"knob":["확대","원래대로","축소"]}"#)
    XCTAssertEqual(a.grid, Grid(columns: 3, rows: 2, knobs: [.right]))
    XCTAssertEqual(a.knobs[0], [["⌘Num+", "확대"], ["⌘Num0", "원래대로"], ["⌘Num-", "축소"]])
    XCTAssertEqual(Array(a.keys.prefix(3)), [["⌃⌥S", "동기화"], ["메모", ""], ["", ""]])
    XCTAssertEqual(try decode(#"{"keys":[["⌃⌥S","동기화"]],"knob":[["볼륨-","내리기"]]}"#).knobs[0][0], ["볼륨-", "내리기"])
    let v2 = try decode(#"{"version":2,"keys":[{"shortcut":"ctrl+alt+s","label":"동기화"}],"knob":[{"shortcut":"volume_down","label":"내리기"}]}"#)
    XCTAssertEqual(v2.keys[0], ["⌃⌥S", "동기화"]); XCTAssertEqual(v2.knobs[0][0], ["볼륨-", "내리기"])
    let out = try JSONEncoder().encode(a), text = String(decoding: out, as: UTF8.self)
    XCTAssertTrue(text.contains("ctrl+alt+s") && text.contains("cmd+num_plus") && text.contains("\"version\":3"), text)
    XCTAssertEqual(try JSONDecoder().decode(Layout.self, from: out), a)
  }

  func testBadSettingsAreRejected() {
    for l in [#"{"columns":4,"rows":4,"knobs":[]}"#, #"{"columns":0,"rows":2,"knobs":[]}"#, #"{"columns":2,"rows":1,"knobs":["middle"]}"#,
              #"{"columns":2,"rows":1,"knobs":["left","left","left","left"]}"#, #"{"columns":2,"rows":1,"knobs":[],"keyIds":[1,1]}"#,
              #"{"columns":2,"rows":1,"knobs":[],"keyIds":[1]}"#, #"{"columns":2,"rows":1,"knobs":[],"keyIds":[1,13]}"#] {
      XCTAssertThrowsError(try decode(#"{"version":3,"layout":\#(l),"keys":[],"knobs":[]}"#), l)
    }
    XCTAssertThrowsError(try decode(#"{"version":4,"keys":[],"knobs":[]}"#))
  }

  func testShrinkingKeepsHiddenEntries() throws {
    var l = Layout(grid: Grid(columns: 4, rows: 3, knobs: [.left, .top]), keys: [], knobs: [])
    l[11] = ["⌘F", "찾기"]; l[Layout.knobIndex(1, 2)] = ["음소거", "조용히"]
    l.grid = Grid(columns: 1, rows: 1, knobs: [])
    XCTAssertEqual(l.visible, [0])
    let back = try JSONDecoder().decode(Layout.self, from: JSONEncoder().encode(l))
    XCTAssertEqual(back, l); XCTAssertEqual(back[11], ["⌘F", "찾기"]); XCTAssertEqual(back.knobs[1][2], ["음소거", "조용히"])
  }

  func testDeviceIDs() {
    var l = Layout(grid: Grid(columns: 2, rows: 1, knobs: [.left, .left, .left], keyIds: [2, 1]), keys: [], knobs: [])
    XCTAssertEqual(l.visible.map(l.deviceID), [2, 1] + Array(13...21))
    l.grid.keyIds = nil
    XCTAssertEqual([0, 1].map(l.deviceID), [1, 2])
  }

  // 가능한 모든 배열에서 칸이 창 안에 있고 서로 겹치지 않아야 한다.
  func testGeometryOfEveryGrid() {
    XCTAssertEqual(Geometry(Grid()).size, CGSize(width: 342, height: 137))
    var sides: [[KnobSide]] = [[]], all: [[KnobSide]] = [[]]
    for _ in 0..<Grid.maxKnobs { sides = sides.flatMap { s in KnobSide.allCases.map { s + [$0] } }; all += sides }
    var checked = 0
    for c in 1...Grid.maxSide { for r in 1...Grid.maxSide where c * r <= Grid.maxKeys { for k in all {
      let g = Geometry(Grid(columns: c, rows: r, knobs: k)), frames = g.keys + g.panels
      let inside = CGRect(origin: .zero, size: g.size).insetBy(dx: 7.99, dy: 7.99)
      var ok = g.keys.count == c * r && g.panels.count == k.count && frames.allSatisfy(inside.contains)
      for i in frames.indices { for j in frames.indices where j > i { let x = frames[i].intersection(frames[j]); if !x.isNull && x.width > 0.01 && x.height > 0.01 { ok = false } } }
      for (p, a) in zip(g.panels, g.actions) { ok = ok && a.count == 3 && a.allSatisfy { p.insetBy(dx: -0.01, dy: -0.01).contains($0) && $0.height >= 15 && $0.width >= 40 } }
      XCTAssertTrue(ok, "\(c)x\(r) \(k)"); checked += 1
    } } }
    XCTAssertGreaterThan(checked, 1000)
  }

  func testExampleSettings() throws {
    let l = try JSONDecoder().decode(Layout.self, from: Data(contentsOf: shared.appendingPathComponent("keys.example.json")))
    XCTAssertEqual(l.visible.count, 9)
    for i in l.visible { XCTAssertNotNil(packets(id: l.deviceID(i), shortcut: l[i].shortcut), l[i].shortcut) }
  }

  // 여러 키패드 중 어디에 저장할지. 확실하지 않으면 nil이어야 한다.
  func testPorts() {
    let a = USBPad(entry: 1, port: 10), b = USBPad(entry: 2, port: 20)
    var one = [PadInfo(file: "keys.json")]
    XCTAssertEqual(one.knownPort(0, connected: [a]), 10)
    XCTAssertNil(one.knownPort(0, connected: [a, b]))
    XCTAssertNil(one.knownPort(0, connected: []))
    one.assign(20, to: 0)
    XCTAssertEqual(one.knownPort(0, connected: [a, b]), 20)
    XCTAssertNil(one.knownPort(0, connected: [a]))

    var two = [PadInfo(file: "keys.json", name: "키패드 1", port: 10), PadInfo(file: "keys-2.json")]
    XCTAssertNil(two.knownPort(1, connected: [b]))
    two.assign(10, to: 1)
    XCTAssertEqual(two.map(\.port), [nil, 10])
    XCTAssertEqual(two.freeName(), "키패드 2")

    XCTAssertEqual([a, USBPad(entry: 3, port: 20)].added(since: [a, b]).map(\.port), [20])
    XCTAssertTrue([a].added(since: [a, b]).isEmpty)
  }

  func testIconTableMatchesShared() throws {
    let j = try XCTUnwrap(json("icons.json")["icons"] as? [[String: Any]])
    XCTAssertEqual(j.count, iconTable.count)
    for (a, b) in zip(j, iconTable) {
      XCTAssertEqual([a["name"], a["category"], a["title"]] as? [String], [b.name, b.category, b.title]); XCTAssertEqual(a["keywords"] as? [String], b.keywords)
    }
    XCTAssertEqual(Set(iconTable.map(\.name)).count, iconTable.count)
    for d in iconTable { XCTAssertEqual(Icon.of(Cell("", d.keywords[0])), .symbol(d), d.name) }
  }

  func testIconSuggestion() {
    func name(_ c: Cell) -> String? { switch Icon.of(c) { case .symbol(let d): return d.name; case .text(let s): return "글자 " + s; case nil: return nil } }
    for (label, want) in [("SVN 동기화", "sync"), ("SVN 업뎃", "update"), ("SVN 커밋", "commit"), ("리소스 열기", "open"), ("Git Pull", "pull"), ("주석", "comment"),
                          ("↺ 확대", "zoom_in"), ("● 원래대로", "zoom_reset"), ("실행 취소", "undo"), ("볼륨 올리기", "volume_up"), ("PULL", "pull"),
                          ("shortcut", nil), ("회의록", "camera"), ("메모", nil), ("", nil)] as [(String, String?)] { XCTAssertEqual(name(Cell("⌃A", label)), want, label) }
    XCTAssertEqual(name(Cell("볼륨-", "")), "volume_down")
    XCTAssertEqual(name(Cell("볼륨-", "조용하게")), "volume_down")
    XCTAssertEqual(name(Cell("", "커밋", icon: "save")), "save")
    XCTAssertNil(name(Cell("", "커밋", icon: "none")))
    XCTAssertEqual(name(Cell("", "커밋", icon: "text:ABCD")), "글자 ABC")
    XCTAssertEqual(name(Cell("", "커밋", icon: "text:👨‍👩‍👧")), "글자 👨‍👩‍👧")
    XCTAssertEqual(name(Cell("", "커밋", icon: "모르는이름")), "commit")
    XCTAssertEqual(Icon.search("COPY").map(\.name), ["copy"])
  }

  func testKeyColors() throws {
    var l = Layout(keys: [["", "SVN 동기화"], ["", "SVN 업뎃"], ["", "svn 커밋"], ["", "리소스 열기"], ["", "Git Pull"], ["", "주석"]], knobs: [])
    XCTAssertEqual(l.keyColors, [.teal, .teal, .teal, nil, nil, nil])
    l[4].color = "teal"; l[2].color = "none"
    XCTAssertEqual(l.keyColors, [.purple, .purple, nil, nil, .teal, nil])
    l[4].icon = "text:G"
    let data = try JSONEncoder().encode(l)
    XCTAssertEqual(try JSONDecoder().decode(Layout.self, from: data), l)
    XCTAssertEqual(String(decoding: data, as: UTF8.self).components(separatedBy: "\"icon\"").count, 2)
  }

  func testWindowStaysOnScreen() {
    let v = CGRect(x: 0, y: 0, width: 2560, height: 1410), size = CGSize(width: 342, height: 137)
    XCTAssertEqual(CGRect(origin: CGPoint(x: 2263, y: 51), size: size).moved(into: v).origin, CGPoint(x: 2218, y: 51))
    XCTAssertEqual(CGRect(origin: CGPoint(x: 100, y: 200), size: size).moved(into: v).origin, CGPoint(x: 100, y: 200))
    XCTAssertEqual(CGRect(origin: CGPoint(x: -50, y: 1400), size: size).moved(into: v).origin, CGPoint(x: 0, y: 1273))
  }

  func testUnsentKeys() throws {
    var l = Layout(keys: [["⌃⌥S", "가"], ["⌘C", "나"], ["", "빈칸"], ["메모", ""]], knobs: [[["볼륨+", ""]]])
    XCTAssertEqual(l.asSent, [1: "ctrl+alt+s", 2: "cmd+c", 13: "volume_up"])
    let sent = l.asSent
    XCTAssertEqual(l.unsent(sent), [])
    XCTAssertEqual(l.unsent([:]), [0, 1, Layout.knobIndex(0, 0)])
    l[0].label = "이름만 바꿈"; XCTAssertEqual(l.unsent(sent), [])
    l.swap(0, 1); XCTAssertEqual(l.unsent(sent), [0, 1]); XCTAssertEqual(l[1].label, "이름만 바꿈")
    l.swap(0, Layout.knobIndex(0, 0)); XCTAssertEqual(l.unsent(sent), [0, 1, Layout.knobIndex(0, 0)])
    l[0].shortcut = ""; XCTAssertEqual(l.unsent(sent), [1, Layout.knobIndex(0, 0)])
    // 1.3.1 이하가 저장한 창 목록도 읽는다.
    let old = try JSONDecoder().decode([PadInfo].self, from: Data(#"[{"file":"keys.json","name":"","port":7}]"#.utf8))
    XCTAssertEqual(old, [PadInfo(file: "keys.json", port: 7)]); XCTAssertNil(old[0].sent)
    let new = [PadInfo(file: "keys.json", sent: sent)]
    XCTAssertEqual(try JSONDecoder().decode([PadInfo].self, from: JSONEncoder().encode(new)), new)
  }
}
