// 화면 표시("⌃⌥S")와 공통 표기("ctrl+alt+s")를 서로 바꾼다.
// 이어서 입력하는 키는 공통 표기에서 빈칸으로 나눈다("1 2 3"). 화면에는 한 글자 키만 있으면 붙여서("123") 보여 준다.

public struct Shortcut: Equatable {
  public enum Kind: Equatable { case key(name: String, usb: UInt8, mods: UInt8), media(name: String, usb: UInt8), sequence([Shortcut]) }
  public let kind: Kind

  // 키 하나에 이어서 넣을 수 있는 개수. 키패드에 따라 앞의 sureStrokes개까지만 나온다.
  public static let maxStrokes = 10, sureStrokes = 5
  private init(kind: Kind) { self.kind = kind }
  // 이어서 입력할 키들. 하나면 그 키 그대로이고, 비었거나 너무 많거나 이을 수 없는 키가 있으면 nil
  public init?(strokes l: [Shortcut]) {
    guard (1...Self.maxStrokes).contains(l.count), l.allSatisfy(\.canChain) else { return nil }
    self = l.count == 1 ? l[0] : Shortcut(kind: .sequence(l))
  }
  // 이어서 입력할 수 있는 것은 보조키가 없거나 Shift만 붙은 키다.
  public var canChain: Bool { if case .key(_, _, let mods) = kind { return mods & ~2 == 0 }; return false }
  public var strokes: [Shortcut] { if case .sequence(let l) = kind { return l }; return canChain ? [self] : [] }

  // 표시 순서와 저장 순서
  static let mods: [(name: String, symbol: Character, bit: UInt8)] = [("ctrl", "⌃", 1), ("alt", "⌥", 4), ("shift", "⇧", 2), ("cmd", "⌘", 8)]
  static let byName = Dictionary(uniqueKeysWithValues: keyTable.map { ($0.name, $0) })
  static let bySymbol = Dictionary(uniqueKeysWithValues: keyTable.map { ($0.symbol, $0) })

  public init?(neutral s: String) {
    if let m = mediaTable.first(where: { $0.name == s }) { self.init(kind: .media(name: m.name, usb: m.usb)); return }
    if s.contains(" ") {
      let l = s.split(separator: " ", omittingEmptySubsequences: false).compactMap { Shortcut(neutral: String($0)) }
      guard l.count == s.filter({ $0 == " " }).count + 1 else { return nil }
      self.init(strokes: l); return
    }
    let parts = s.split(separator: "+", omittingEmptySubsequences: false).map(String.init)
    guard let last = parts.last, let k = Self.byName[last] else { return nil }
    var bits: UInt8 = 0
    for p in parts.dropLast() {
      guard let m = Self.mods.first(where: { $0.name == p }), bits & m.bit == 0 else { return nil }
      bits |= m.bit
    }
    self.init(kind: .key(name: k.name, usb: k.usb, mods: bits))
  }

  public init?(display: String) {
    let words = display.split(separator: " ").map(String.init), l = words.compactMap { Shortcut(one: $0) }
    if words.count > 1, l.count == words.count, let s = Shortcut(strokes: l) { self = s; return }
    let s = display.filter { $0 != " " }
    if let k = Shortcut(one: s) { self = k; return }
    let each = s.compactMap { Shortcut(one: String($0)) }
    guard each.count == s.count else { return nil }
    self.init(strokes: each)
  }
  // 이어지지 않은 단축키 하나의 화면 표시. 빈칸은 뺀 것
  private init?(one s: String) {
    if let m = mediaTable.first(where: { $0.symbol.filter { $0 != " " } == s }) { self.init(kind: .media(name: m.name, usb: m.usb)); return }
    var rest = Substring(s), bits: UInt8 = 0
    while let c = rest.first, let m = Self.mods.first(where: { $0.symbol == c }) { bits |= m.bit; rest = rest.dropFirst() }
    guard let k = Self.bySymbol[String(rest)] else { return nil }
    self.init(kind: .key(name: k.name, usb: k.usb, mods: bits))
  }

  public var neutral: String {
    switch kind {
    case .media(let name, _): return name
    case .key(let name, _, let bits): return (Self.mods.filter { bits & $0.bit != 0 }.map(\.name) + [name]).joined(separator: "+")
    case .sequence(let l): return l.map(\.neutral).joined(separator: " ")
    }
  }

  public var display: String {
    switch kind {
    case .media(let name, _): return mediaTable.first { $0.name == name }!.symbol
    case .key(let name, _, let bits): return String(Self.mods.filter { bits & $0.bit != 0 }.map(\.symbol)) + Self.byName[name]!.symbol
    case .sequence(let l):
      let each = l.map(\.display), short = each.joined()
      // F와 1을 붙이면 F1 키와 구분되지 않는다.
      return each.allSatisfy { $0.count == 1 } && Shortcut(one: short) == nil ? short : each.joined(separator: " ")
    }
  }
}
