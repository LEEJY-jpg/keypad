// 화면 표시("⌃⌥S")와 공통 표기("ctrl+alt+s")를 서로 바꾼다.

public struct Shortcut: Equatable {
  public enum Kind: Equatable { case key(name: String, usb: UInt8, mods: UInt8), media(name: String, usb: UInt8) }
  public let kind: Kind

  // 표시 순서와 저장 순서
  static let mods: [(name: String, symbol: Character, bit: UInt8)] = [("ctrl", "⌃", 1), ("alt", "⌥", 4), ("shift", "⇧", 2), ("cmd", "⌘", 8)]
  static let byName = Dictionary(uniqueKeysWithValues: keyTable.map { ($0.name, $0) })
  static let bySymbol = Dictionary(uniqueKeysWithValues: keyTable.map { ($0.symbol, $0) })

  public init?(neutral s: String) {
    if let m = mediaTable.first(where: { $0.name == s }) { kind = .media(name: m.name, usb: m.usb); return }
    let parts = s.split(separator: "+", omittingEmptySubsequences: false).map(String.init)
    guard let last = parts.last, let k = Self.byName[last] else { return nil }
    var bits: UInt8 = 0
    for p in parts.dropLast() {
      guard let m = Self.mods.first(where: { $0.name == p }), bits & m.bit == 0 else { return nil }
      bits |= m.bit
    }
    kind = .key(name: k.name, usb: k.usb, mods: bits)
  }

  public init?(display: String) {
    let s = display.filter { $0 != " " }
    if let m = mediaTable.first(where: { $0.symbol.filter { $0 != " " } == s }) { kind = .media(name: m.name, usb: m.usb); return }
    var rest = Substring(s), bits: UInt8 = 0
    while let c = rest.first, let m = Self.mods.first(where: { $0.symbol == c }) { bits |= m.bit; rest = rest.dropFirst() }
    guard let k = Self.bySymbol[String(rest)] else { return nil }
    kind = .key(name: k.name, usb: k.usb, mods: bits)
  }

  public var neutral: String {
    switch kind {
    case .media(let name, _): return name
    case .key(let name, _, let bits): return (Self.mods.filter { bits & $0.bit != 0 }.map(\.name) + [name]).joined(separator: "+")
    }
  }

  public var display: String {
    switch kind {
    case .media(let name, _): return mediaTable.first { $0.name == name }!.symbol
    case .key(let name, _, let bits): return String(Self.mods.filter { bits & $0.bit != 0 }.map(\.symbol)) + Self.byName[name]!.symbol
    }
  }
}
