import Foundation

// 칸 하나. shortcut은 화면 표시("⌃⌥S")로 들고 있는다.
public struct Cell: Equatable, ExpressibleByArrayLiteral {
  public var shortcut: String, label: String
  public var icon: String   // 비어 있으면 자동, "none"이면 없음, "text:PR"이면 글자, 나머지는 iconTable의 이름
  public var color: String  // 비어 있으면 자동, "none"이면 없음, 나머지는 CellColor의 이름
  public var shows: Bool?   // 이 키에 단축키를 적을지. nil이면 설정을 따름
  public init(_ shortcut: String = "", _ label: String = "", icon: String = "", color: String = "", shows: Bool? = nil) { self.shortcut = shortcut; self.label = label; self.icon = icon; self.color = color; self.shows = shows }
  public init(arrayLiteral e: String...) { self.init(e.first ?? "", e.count > 1 ? e[1] : "") }
}

public enum Icon: Equatable {
  case symbol(IconDef), text(String)

  public static let maxText = 3
  public static func of(_ c: Cell) -> Icon? {
    switch c.icon {
    case "": return suggest(c).first.map(Icon.symbol)
    case "none": return nil
    case let s where s.hasPrefix("text:"): return .text(String(s.dropFirst(5).prefix(maxText)))
    // 새 버전에서 저장한 모르는 이름은 자동으로 고른다.
    default: return (iconTable.first { $0.name == c.icon } ?? suggest(c).first).map(Icon.symbol)
    }
  }

  // 설명에 든 단어로 고른다. 긴 단어, 앞에 나온 단어가 먼저다. 설명에 없으면 미디어 키 이름으로 고른다.
  public static func suggest(_ c: Cell) -> [IconDef] {
    let found = match(c.label)
    if !found.isEmpty { return found }
    guard let m = mediaTable.first(where: { $0.symbol == c.shortcut }) else { return [] }
    return match(m.title)
  }

  private static func match(_ label: String) -> [IconDef] {
    let text = label.lowercased()
    return iconTable.compactMap { d -> (IconDef, Int, Int)? in
      let hits = d.keywords.compactMap { k in find(k, in: text).map { (k.count, $0) } }
      return hits.max { ($0.0, -$0.1) < ($1.0, -$1.1) }.map { (d, $0.0, $0.1) }
    }.sorted { ($1.1, $0.2) < ($0.1, $1.2) }.map { $0.0 }
  }

  // 영어는 단어 단위로만 찾는다. "shortcut"에서 "cut"을 찾지 않게 하기 위해서다.
  private static func find(_ k: String, in text: String) -> Int? {
    var from = text.startIndex
    while let r = text.range(of: k, range: from..<text.endIndex) {
      let edge = { (c: Character?) in c.map { !($0.isASCII && $0.isLetter) } ?? true }
      let ascii = k.allSatisfy(\.isASCII)
      if !ascii || (edge(r.lowerBound == text.startIndex ? nil : text[text.index(before: r.lowerBound)]) && edge(r.upperBound == text.endIndex ? nil : text[r.upperBound])) {
        return text.distance(from: text.startIndex, to: r.lowerBound)
      }
      from = r.upperBound
    }
    return nil
  }

  // 이름, 제목, 단어에 검색어가 든 것
  public static func search(_ q: String) -> [IconDef] {
    let t = q.lowercased().trimmingCharacters(in: .whitespaces)
    return t.isEmpty ? iconTable : iconTable.filter { d in d.title.contains(t) || d.name.contains(t) || d.keywords.contains { $0.contains(t) } }
  }
}

public enum CellColor: String, CaseIterable {
  case teal, purple, orange, blue, pink, green
  public var title: String { ["teal": "청록", "purple": "보라", "orange": "주황", "blue": "파랑", "pink": "분홍", "green": "초록"][rawValue]! }
  public var rgb: UInt32 { ["teal": 0x0B5F4E, "purple": 0x4A3FA6, "orange": 0x8A3A17, "blue": 0x15508A, "pink": 0x8B2E52, "green": 0x35600F][rawValue]! }
}

public extension Layout {
  // 키마다 보여 줄 색. 고르지 않았으면 같은 단어로 시작하는 키("SVN 커밋", "SVN 동기화")끼리 같은 색을 준다.
  var keyColors: [CellColor?] {
    let shown = Array(keys.prefix(grid.keyCount))
    let group = shown.map { c -> String? in
      let w = c.label.split(separator: " ")
      return c.color.isEmpty && w.count > 1 ? w[0].lowercased() : nil
    }
    var free = CellColor.allCases.filter { c in !shown.contains { $0.color == c.rawValue } }, given: [String: CellColor] = [:]
    for g in group.compactMap({ $0 }) where given[g] == nil && group.filter({ $0 == g }).count > 1 && !free.isEmpty { given[g] = free.removeFirst() }
    return zip(shown, group).map { c, g in CellColor(rawValue: c.color) ?? g.flatMap { given[$0] } }
  }
}
