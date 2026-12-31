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

  func testVectors() throws {
    let j = try json("test-vectors.json"), size = try XCTUnwrap(j["packetSize"] as? Int)
    let controls = ["key1", "key2", "key3", "key4", "key5", "key6", "knob_left", "knob_press", "knob_right"]
    let vectors = try XCTUnwrap(j["vectors"] as? [[String: Any]])
    XCTAssertFalse(vectors.isEmpty)
    for v in vectors {
      let name = v["shortcut"] as! String, key = try XCTUnwrap(controls.firstIndex(of: v["control"] as! String))
      let want = (v["packets"] as! [String]).map { p in hex(p) + [UInt8](repeating: 0, count: size - p.count / 2) }
      XCTAssertEqual(packets(key: key, shortcut: try XCTUnwrap(Shortcut(neutral: name))), want, name)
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

  func testOldSettingsAreReadAndSavedAsVersion2() throws {
    let oldest = #"{"keys":[["⌃⌥S","동기화"],["메모"]],"knob":["확대","원래대로","축소"]}"#
    let a = try JSONDecoder().decode(Layout.self, from: Data(oldest.utf8))
    XCTAssertEqual(a.knob, [["⌘Num+", "확대"], ["⌘Num0", "원래대로"], ["⌘Num-", "축소"]])
    let old = #"{"keys":[["⌃⌥S","동기화"]],"knob":[["볼륨-","내리기"]]}"#
    XCTAssertEqual(try JSONDecoder().decode(Layout.self, from: Data(old.utf8)).knob, [["볼륨-", "내리기"]])
    let out = try JSONEncoder().encode(a), text = String(decoding: out, as: UTF8.self)
    XCTAssertTrue(text.contains("ctrl+alt+s") && text.contains("cmd+num_plus") && text.contains("메모"), text)
    let b = try JSONDecoder().decode(Layout.self, from: out)
    XCTAssertEqual(b.keys, [["⌃⌥S", "동기화"], ["메모", ""]]); XCTAssertEqual(b.knob, a.knob)
    XCTAssertThrowsError(try JSONDecoder().decode(Layout.self, from: Data(#"{"version":3,"keys":[],"knob":[]}"#.utf8)))
  }

  func testExampleSettings() throws {
    let l = try JSONDecoder().decode(Layout.self, from: Data(contentsOf: shared.appendingPathComponent("keys.example.json")))
    XCTAssertEqual(l.keys.count, 6); XCTAssertEqual(l.knob.count, 3)
    for (i, e) in (l.keys + l.knob).enumerated() { XCTAssertNotNil(packets(key: i, shortcut: e[0]), e[0]) }
  }
}
