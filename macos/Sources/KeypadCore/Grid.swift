import CoreGraphics

public enum KnobSide: String, Codable, CaseIterable { case left, right, top, bottom }

// 키 칸 수, 노브 위치, 키 번호. 노브는 목록 순서가 곧 키패드의 노브 번호다.
public struct Grid: Codable, Equatable {
  public static let maxKeys = 12, maxKnobs = 3, maxSide = 6
  public var columns: Int
  public var rows: Int
  public var knobs: [KnobSide]
  public var keyIds: [Int]?  // 없으면 왼쪽 위부터 1, 2, 3...

  public init(columns: Int = 3, rows: Int = 2, knobs: [KnobSide] = [.right], keyIds: [Int]? = nil) {
    self.columns = columns; self.rows = rows; self.knobs = knobs; self.keyIds = keyIds
  }

  public var keyCount: Int { columns * rows }

  // 쓸 수 없는 배열이면 이유를 돌려준다.
  public var problem: String? {
    guard (1...Self.maxSide).contains(columns), (1...Self.maxSide).contains(rows) else { return "가로와 세로는 1~\(Self.maxSide)칸이어야 합니다." }
    guard keyCount <= Self.maxKeys else { return "키는 모두 \(Self.maxKeys)개까지 쓸 수 있습니다. 지금은 \(keyCount)개입니다." }
    guard knobs.count <= Self.maxKnobs else { return "노브는 \(Self.maxKnobs)개까지 쓸 수 있습니다." }
    if let ids = keyIds {
      guard ids.count == keyCount else { return "키 번호를 \(keyCount)개 적어 주세요. 지금은 \(ids.count)개입니다." }
      guard ids.allSatisfy({ (1...Self.maxKeys).contains($0) }) else { return "키 번호는 1~\(Self.maxKeys)만 쓸 수 있습니다." }
      guard Set(ids).count == ids.count else { return "같은 키 번호가 두 번 있습니다." }
    }
    return nil
  }
}

// 배율 1에서의 각 칸 위치. 원점은 왼쪽 위.
public struct Geometry {
  public private(set) var size = CGSize.zero
  public private(set) var keys: [CGRect] = []
  public private(set) var panels: [CGRect] = []    // 노브마다 하나
  public private(set) var actions: [[CGRect]] = [] // 노브마다 왼쪽, 누르기, 오른쪽

  // 노브 칸의 모양. dial: 위에 노브, 아래에 좌우 / columns: 가로로 셋 / rows: 세로로 셋
  public enum PanelStyle { case dial, columns, rows }
  public static func style(_ p: CGRect) -> PanelStyle { p.width >= 150 ? .columns : p.height >= 104 ? .dial : .rows }

  public init(_ g: Grid) {
    let margin: CGFloat = 8, gap: CGFloat = 6, sideWidth: CGFloat = 88, minHeight: CGFloat = 60, between: CGFloat = 4
    let key = CGSize(width: 74, height: 58), pitchX = key.width + 5, pitchY = key.height + 5
    let gridW = CGFloat(g.columns) * pitchX - 5, gridH = CGFloat(g.rows) * pitchY - 5
    let on = { (s: KnobSide) in g.knobs.indices.filter { g.knobs[$0] == s } }
    let span = { (n: Int, each: CGFloat) -> CGFloat in n == 0 ? 0 : CGFloat(n) * (each + between) - between }
    let centerW = max(gridW, span(on(.top).count, sideWidth), span(on(.bottom).count, sideWidth))
    // 위아래 노브: 넓으면 세 동작을 가로로, 좁으면 세로로 놓는다.
    let panelW = { (n: Int) in (centerW - CGFloat(n - 1) * between) / CGFloat(max(n, 1)) }
    let wide = { (n: Int) in panelW(n) >= 150 }
    let bandH = { (n: Int) -> CGFloat in n == 0 ? 0 : (wide(n) ? 50 : minHeight) }
    let topN = on(.top).count, bottomN = on(.bottom).count
    let top = topN == 0 ? 0 : bandH(topN) + gap, bottom = bottomN == 0 ? 0 : bandH(bottomN) + gap
    let bodyH = max(top + gridH + bottom, span(on(.left).count, minHeight), span(on(.right).count, minHeight))
    let left = on(.left).isEmpty ? 0 : sideWidth + gap, right = on(.right).isEmpty ? 0 : sideWidth + gap
    size = CGSize(width: margin * 2 + left + centerW + right, height: margin * 2 + bodyH)

    let x0 = margin + left, y0 = margin + (bodyH - top - gridH - bottom) / 2
    let kx = x0 + (centerW - gridW) / 2, ky = y0 + top
    keys = (0..<(g.columns * g.rows)).map { CGRect(x: kx + CGFloat($0 % g.columns) * pitchX, y: ky + CGFloat($0 / g.columns) * pitchY, width: key.width, height: key.height) }

    panels = Array(repeating: .zero, count: g.knobs.count)
    for (side, x) in [(KnobSide.left, margin), (.right, x0 + centerW + gap)] {
      let list = on(side), h = (bodyH - CGFloat(list.count - 1) * between) / CGFloat(max(list.count, 1))
      for (n, k) in list.enumerated() { panels[k] = CGRect(x: x, y: margin + CGFloat(n) * (h + between), width: sideWidth, height: h) }
    }
    for (side, y) in [(KnobSide.top, y0), (.bottom, ky + gridH + gap)] {
      let list = on(side), w = panelW(list.count)
      for (n, k) in list.enumerated() { panels[k] = CGRect(x: x0 + CGFloat(n) * (w + between), y: y, width: w, height: bandH(list.count)) }
    }
    actions = panels.map { p in
      let style = Self.style(p)
      return (0..<3).map { i in
        if style == .dial {
          let top = (p.height * 0.62).rounded(), w = (p.width - 6) / 2
          if i == 1 { return CGRect(x: p.minX + 2, y: p.minY + 2, width: p.width - 4, height: top - 2) }
          return CGRect(x: p.minX + 2 + CGFloat(i / 2) * (w + 2), y: p.minY + top, width: w, height: p.height - top - 2)
        }
        if style == .columns { let w = (p.width - 4) / 3; return CGRect(x: p.minX + 2 + CGFloat(i) * w, y: p.minY, width: w, height: p.height) }
        let pitch = (p.height - 11.5) / 3
        return CGRect(x: p.minX + 2, y: p.minY + 6 + CGFloat(i) * pitch, width: p.width - 4, height: pitch - 0.5)
      }
    }
  }
}

public extension CGRect {
  var area: CGFloat { width * height }
  func moved(into v: CGRect) -> CGRect {
    CGRect(x: max(v.minX, min(minX, v.maxX - width)), y: max(v.minY, min(minY, v.maxY - height)), width: width, height: height)
  }
}
