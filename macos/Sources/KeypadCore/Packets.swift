// 키패드에 보낼 데이터를 만든다. 규칙은 docs/protocol.md 참고.

// id: 키 1-12, 노브 13-21(노브마다 왼쪽, 누르기, 오른쪽)
public func packets(id: Int, shortcut: Shortcut) -> [[UInt8]]? {
  guard (1...21).contains(id) else { return nil }
  let id = UInt8(id), body: [[UInt8]]
  switch shortcut.kind {
  case .media(_, let usb): body = [[3, id, 0x12, usb, 0]]
  case .key, .sequence:
    let l = shortcut.strokes.isEmpty ? [shortcut] : shortcut.strokes, n = UInt8(l.count)
    body = [[3, id, 0x11, n, 0, 0, 0]] + l.enumerated().compactMap { i, s in
      if case .key(_, let usb, let mods) = s.kind { return [3, id, 0x11, n, UInt8(i + 1), mods, usb] }
      return nil
    }
  }
  return ([[0], [3, 0xFE, 1, 1, 1]] + body + [[3, 0xAA, 0xAA]]).map { $0 + [UInt8](repeating: 0, count: 64 - $0.count) }
}

public func packets(id: Int, shortcut display: String) -> [[UInt8]]? {
  Shortcut(display: display).flatMap { packets(id: id, shortcut: $0) }
}
