import Foundation

// 메모리에서는 각 칸이 [화면 표시 단축키, 설명]이고, 파일에는 공통 표기로 저장한다.
// 노브는 왼쪽 돌리기, 누르기, 오른쪽 돌리기 순서.
public struct Layout: Codable, Equatable {
  public var keys: [[String]]
  public var knob: [[String]]

  public init(keys: [[String]], knob: [[String]]) { self.keys = keys; self.knob = knob }

  private enum CodingKeys: String, CodingKey { case version, keys, knob }
  private struct Entry: Codable { var shortcut: String; var label: String }

  public init(from d: Decoder) throws {
    let c = try d.container(keyedBy: CodingKeys.self)
    let version = try c.decodeIfPresent(Int.self, forKey: .version) ?? 1
    switch version {
    case 2:
      // 모르는 단축키 글자는 그대로 보여 준다.
      let read = { (k: CodingKeys) in try c.decode([Entry].self, forKey: k).map { [Shortcut(neutral: $0.shortcut)?.display ?? $0.shortcut, $0.label] } }
      keys = try read(.keys); knob = try read(.knob)
    case 1:  // 예전 형식: ["⌃⌥S", "설명"], 더 예전에는 노브에 설명만 있음
      keys = try c.decode([[String]].self, forKey: .keys)
      if let k = try? c.decode([[String]].self, forKey: .knob) { knob = k }
      else { knob = zip(["⌘Num+", "⌘Num0", "⌘Num-"], try c.decode([String].self, forKey: .knob)).map { [$0, $1] } }
    default:
      throw DecodingError.dataCorruptedError(forKey: .version, in: c, debugDescription: "지원하지 않는 설정 버전: \(version)")
    }
  }

  public func encode(to e: Encoder) throws {
    var c = e.container(keyedBy: CodingKeys.self)
    let entry = { (v: [String]) in Entry(shortcut: v.first.map { Shortcut(display: $0)?.neutral ?? $0 } ?? "", label: v.count > 1 ? v[1] : "") }
    try c.encode(2, forKey: .version)
    try c.encode(keys.map(entry), forKey: .keys)
    try c.encode(knob.map(entry), forKey: .knob)
  }
}
