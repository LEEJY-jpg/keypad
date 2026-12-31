import Foundation

// 키를 차례로 눌러 배열을 채우는 동안의 상태. 키패드에서 값을 읽어 올 수 없어서 쓴다.
public struct FillSession {
  public let old: Layout, order: [Int]
  public private(set) var got: [Int: String] = [:]  // 칸마다 들어온 단축키(화면 표시)
  public private(set) var step = 0                  // order에서 지금 누를 차례. 끝나면 order.count
  public init(_ l: Layout) { old = l; order = l.visible }

  public enum Result: Equatable { case filled, same(Int), unknown }
  public var current: Int? { order.indices.contains(step) ? order[step] : nil }
  public var skipped: [Int] { order.filter { got[$0] == nil } }

  // 다른 칸에 이미 넣은 값이면 넣지 않고 알린다. 노브를 여러 칸 돌리면 같은 입력이 이어서 들어오기 때문이다.
  public mutating func press(_ c: String?, force: Bool = false) -> Result {
    guard let i = current else { return .unknown }
    guard let c, let s = Shortcut(display: c) else { return .unknown }
    if !force, let j = order.first(where: { $0 != i && got[$0] == s.display }) { return .same(j) }
    got[i] = s.display; step += 1
    return .filled
  }
  public mutating func skip() { if let i = current { got[i] = nil; step += 1 } }
  public mutating func back() { step = max(0, step - 1) }
  public mutating func go(_ i: Int) { if let n = order.firstIndex(of: i) { step = n } }

  // 지금까지 채운 배열. 단축키가 전과 같으면 설명, 아이콘, 색을 그대로 두고, 다른 칸에 있던 단축키면 그 칸의 것을 가져온다.
  public var layout: Layout {
    var l = old
    for (i, c) in got {
      let same = { old.neutral($0) == Shortcut(display: c)?.neutral }
      if same(i) { continue }
      l[i] = order.first(where: same).map { old[$0] } ?? Cell(c, commonLabel(c))
    }
    return l
  }
  // 키패드에 저장된 것으로 기록할 값
  public var sent: [Int: String] { Dictionary(uniqueKeysWithValues: got.compactMap { i, c in Shortcut(display: c).map { (old.deviceID(i), $0.neutral) } }) }
}

// 어느 앱에서나 뜻이 거의 같은 단축키의 설명. 모르면 빈칸
public func commonLabel(_ display: String) -> String {
  guard let s = Shortcut(display: display) else { return "" }
  if case .media(let name, _) = s.kind { return mediaTable.first { $0.name == name }!.title }
  return commonLabels[s.neutral] ?? ""
}
let commonLabels = [
  "cmd+c": "복사", "cmd+v": "붙여넣기", "cmd+x": "오려두기", "cmd+a": "전체 선택", "cmd+z": "실행 취소", "shift+cmd+z": "다시 실행",
  "cmd+s": "저장", "cmd+o": "열기", "cmd+n": "새로 만들기", "cmd+p": "인쇄", "cmd+f": "찾기", "cmd+w": "창 닫기", "cmd+t": "새 탭",
  "cmd+num_plus": "확대", "cmd+equal": "확대", "shift+cmd+equal": "확대", "cmd+num_minus": "축소", "cmd+minus": "축소", "cmd+num_0": "원래 크기", "cmd+0": "원래 크기",
  "shift+cmd+3": "화면 캡처", "shift+cmd+4": "영역 캡처", "shift+cmd+5": "캡처 도구",
]

public extension Layout {
  var isBlank: Bool { visible.allSatisfy { self[$0].shortcut.isEmpty && self[$0].label.isEmpty } }
}
