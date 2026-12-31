import Foundation

// 창 하나가 맡은 키패드. 배열과 단축키는 file에, 나머지는 이 PC에서만 뜻이 있어 앱 환경설정에 둔다.
public struct PadInfo: Codable, Equatable {
  public var file: String
  public var name: String
  public var port: UInt32?    // USB 포트 위치. 이 키패드에는 고유 번호가 없어 포트로 구분한다.
  public var origin: String?  // 창 위치
  public init(file: String, name: String = "", port: UInt32? = nil, origin: String? = nil) { self.file = file; self.name = name; self.port = port; self.origin = origin }
}

// 연결된 키패드. entry는 꽂을 때마다 새로 생기는 번호
public struct USBPad: Equatable {
  public var entry: UInt64, port: UInt32
  public init(entry: UInt64, port: UInt32) { self.entry = entry; self.port = port }
}

public extension Array where Element == PadInfo {
  // i번째 창이 저장할 포트. 확실하지 않으면 nil이고, 그때는 사용자에게 물어야 한다.
  func knownPort(_ i: Int, connected: [USBPad]) -> UInt32? {
    if let p = self[i].port { return connected.contains { $0.port == p } ? p : nil }
    return count == 1 && connected.count == 1 ? connected[0].port : nil
  }

  // 포트 하나는 창 하나에만 속한다.
  mutating func assign(_ port: UInt32, to i: Int) {
    for j in indices where self[j].port == port { self[j].port = nil }
    self[i].port = port
  }

  func freeName() -> String { (1...).lazy.map { "키패드 \($0)" }.first { n in !contains { $0.name == n } }! }
}

public extension Array where Element == USBPad {
  // before 이후에 새로 꽂힌 것
  func added(since before: [USBPad]) -> [USBPad] { filter { n in !before.contains { $0.entry == n.entry } } }
}
