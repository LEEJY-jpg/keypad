// 키패드에 보낼 데이터를 만든다. 규칙은 docs/protocol.md 참고.

// key: 0-5는 키(윗줄 왼쪽부터), 6-8은 노브 왼쪽/누르기/오른쪽
public func packets(key: Int, shortcut: Shortcut) -> [[UInt8]]? {
  guard (0..<9).contains(key) else { return nil }
  let id = UInt8(key < 6 ? key + 1 : key + 7)  // 노브: 13 왼쪽, 14 누르기, 15 오른쪽
  let body: [[UInt8]]
  switch shortcut.kind {
  case .media(_, let usb): body = [[3, id, 0x12, usb, 0]]
  case .key(_, let usb, let mods): body = [[3, id, 0x11, 1, 0, 0, 0], [3, id, 0x11, 1, 1, mods, usb]]
  }
  return ([[0], [3, 0xFE, 1, 1, 1]] + body + [[3, 0xAA, 0xAA]]).map { $0 + [UInt8](repeating: 0, count: 64 - $0.count) }
}

public func packets(key: Int, shortcut display: String) -> [[UInt8]]? {
  Shortcut(display: display).flatMap { packets(key: key, shortcut: $0) }
}
