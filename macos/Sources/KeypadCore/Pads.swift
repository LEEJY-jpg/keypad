import Foundation

// 창 하나가 맡은 키패드. 배열과 단축키는 file에, 나머지는 이 PC에서만 뜻이 있어 앱 환경설정에 둔다.
public struct PadInfo: Codable, Equatable {
  public var file: String
  public var name: String
  public var port: UInt32?    // USB 포트 위치. 이 키패드에는 고유 번호가 없어 포트로 구분한다.
  public var origin: String?  // 창 위치
  // 키 번호마다 키패드에 마지막으로 저장한 단축키. 키패드에서 읽어 올 수 없어 앱이 기억한다. 없으면 아직 정하지 않은 것
  public var sent: [Int: String]?
  public var asked: Bool?     // 빈 배열을 눌러서 채울지 물어봤는지
  public var cap: String?     // 키캡 색. "white"면 흰색, 없으면 검정
  public init(file: String, name: String = "", port: UInt32? = nil, origin: String? = nil, sent: [Int: String]? = nil) { self.file = file; self.name = name; self.port = port; self.origin = origin; self.sent = sent }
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

public extension Layout {
  func neutral(_ i: Int) -> String? { Shortcut(display: self[i].shortcut)?.neutral }
  // 지금 표시가 키패드와 같다고 볼 때의 기록
  var asSent: [Int: String] { Dictionary(uniqueKeysWithValues: visible.compactMap { i in neutral(i).map { (deviceID(i), $0) } }) }
  // 키패드에 저장할 수 있는데 아직 저장하지 않은 칸
  func unsent(_ sent: [Int: String]) -> [Int] { visible.filter { i in neutral(i).map { $0 != sent[deviceID(i)] } ?? false } }
  mutating func swap(_ a: Int, _ b: Int) { (self[a], self[b]) = (self[b], self[a]) }
}
