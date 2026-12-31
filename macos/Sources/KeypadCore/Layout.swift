import Foundation

// 메모리에서는 단축키를 화면 표시로 들고, 파일에는 공통 표기로 저장한다.
// 배열을 줄여도 숨은 칸의 내용은 남겨 둔다. 노브 동작은 왼쪽 돌리기, 누르기, 오른쪽 돌리기 순서.
public struct Layout: Codable, Equatable {
  public var grid: Grid
  public private(set) var keys: [Cell]     // 항상 Grid.maxKeys개
  public private(set) var knobs: [[Cell]]  // 항상 Grid.maxKnobs개

  static let blank = Cell("")

  public init(grid: Grid = Grid(), keys: [Cell], knobs: [[Cell]]) {
    func fill<T>(_ a: [T], _ n: Int, _ v: T) -> [T] { Array(a.prefix(n)) + Array(repeating: v, count: max(0, n - a.count)) }
    self.grid = grid
    self.keys = fill(keys, Grid.maxKeys, Self.blank)
    self.knobs = fill(knobs.map { fill($0, 3, Self.blank) }, Grid.maxKnobs, [Self.blank, Self.blank, Self.blank])
  }

  // 칸 번호: 0-11은 키, 12부터는 노브 순서대로 세 동작씩
  public static func knobIndex(_ knob: Int, _ action: Int) -> Int { Grid.maxKeys + knob * 3 + action }
  public var visible: [Int] { Array(0..<grid.keyCount) + grid.knobs.indices.flatMap { k in (0..<3).map { Self.knobIndex(k, $0) } } }

  public subscript(i: Int) -> Cell {
    get { i < Grid.maxKeys ? keys[i] : knobs[(i - Grid.maxKeys) / 3][(i - Grid.maxKeys) % 3] }
    set { if i < Grid.maxKeys { keys[i] = newValue } else { knobs[(i - Grid.maxKeys) / 3][(i - Grid.maxKeys) % 3] = newValue } }
  }

  // 키패드에 보낼 번호: 키 1-12, 노브 13-21
  public func deviceID(_ i: Int) -> Int {
    if i < Grid.maxKeys, let ids = grid.keyIds, ids.indices.contains(i) { return ids[i] }
    return i + 1
  }

  public func place(_ i: Int) -> String {
    if i < Grid.maxKeys {
      let r = i / grid.columns, c = i % grid.columns
      if grid.columns == 3 && grid.rows == 2 { return ["윗줄", "아랫줄"][r] + " " + ["왼쪽", "가운데", "오른쪽"][c] + " 키" }
      return "\(r + 1)행 \(c + 1)열 키"
    }
    let n = (i - Grid.maxKeys) / 3
    return (grid.knobs.count > 1 ? "노브 \(n + 1) " : "노브 ") + ["왼쪽으로 돌리기", "누르기", "오른쪽으로 돌리기"][(i - Grid.maxKeys) % 3]
  }

  private enum CodingKeys: String, CodingKey { case version, layout, keys, knob, knobs }
  private struct Entry: Codable {
    var shortcut: String, label: String, icon: String?, color: String?, showShortcut: Bool?
    init(_ v: Cell) {
      shortcut = Shortcut(display: v.shortcut)?.neutral ?? v.shortcut; label = v.label
      icon = v.icon.isEmpty ? nil : v.icon; color = v.color.isEmpty ? nil : v.color; showShortcut = v.shows
    }
    // 모르는 단축키 글자는 그대로 보여 준다.
    var cell: Cell { Cell(Shortcut(neutral: shortcut)?.display ?? shortcut, label, icon: icon ?? "", color: color ?? "", shows: showShortcut) }
  }

  public init(from d: Decoder) throws {
    let c = try d.container(keyedBy: CodingKeys.self)
    let version = try c.decodeIfPresent(Int.self, forKey: .version) ?? 1
    switch version {
    case 3:
      let g = try c.decode(Grid.self, forKey: .layout)
      if let p = g.problem { throw DecodingError.dataCorruptedError(forKey: .layout, in: c, debugDescription: p) }
      self.init(grid: g, keys: try c.decode([Entry].self, forKey: .keys).map(\.cell), knobs: try c.decode([[Entry]].self, forKey: .knobs).map { $0.map(\.cell) })
    case 2:  // 3×2, 오른쪽 노브 하나
      let read = { (k: CodingKeys) in try c.decode([Entry].self, forKey: k).map(\.cell) }
      self.init(keys: try read(.keys), knobs: [try read(.knob)])
    case 1:  // ["⌃⌥S", "설명"], 더 예전에는 노브에 설명만 있음
      let cell = { (v: [String]) in Cell(v.first ?? "", v.count > 1 ? v[1] : "") }
      let keys = try c.decode([[String]].self, forKey: .keys).map(cell)
      if let k = try? c.decode([[String]].self, forKey: .knob) { self.init(keys: keys, knobs: [k.map(cell)]) }
      else { self.init(keys: keys, knobs: [zip(["⌘Num+", "⌘Num0", "⌘Num-"], try c.decode([String].self, forKey: .knob)).map { Cell($0, $1) }]) }
    default:
      throw DecodingError.dataCorruptedError(forKey: .version, in: c, debugDescription: "지원하지 않는 설정 버전: \(version)")
    }
  }

  public func encode(to e: Encoder) throws {
    var c = e.container(keyedBy: CodingKeys.self)
    // 보이는 칸은 모두, 숨은 칸은 내용이 있는 곳까지 저장
    let usedKeys = (keys.lastIndex { $0 != Self.blank } ?? -1) + 1
    let usedKnobs = (knobs.lastIndex { $0.contains { $0 != Self.blank } } ?? -1) + 1
    try c.encode(3, forKey: .version)
    try c.encode(grid, forKey: .layout)
    try c.encode(keys.prefix(max(grid.keyCount, usedKeys)).map(Entry.init), forKey: .keys)
    try c.encode(knobs.prefix(max(grid.knobs.count, usedKnobs)).map { $0.map(Entry.init) }, forKey: .knobs)
  }
}
