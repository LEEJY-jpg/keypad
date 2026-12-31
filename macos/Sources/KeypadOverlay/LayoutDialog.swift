import AppKit
import KeypadCore

private let sideNames: [(KnobSide, String)] = [(.left, "왼쪽"), (.right, "오른쪽"), (.top, "위"), (.bottom, "아래")]
private let presets: [(String, Grid)] = [
  ("3×2, 노브 1개", Grid()),
  ("3×3, 노브 2개", Grid(columns: 3, rows: 3, knobs: [.right, .right])),
  ("4×3, 노브 2개", Grid(columns: 4, rows: 3, knobs: [.right, .right])),
  ("4×3, 노브 3개", Grid(columns: 4, rows: 3, knobs: [.right, .right, .right])),
  ("3×4, 노브 2개", Grid(columns: 3, rows: 4, knobs: [.top, .top])),
  ("3×1, 노브 1개", Grid(columns: 3, rows: 1, knobs: [.right])),
  ("4×1, 노브 없음", Grid(columns: 4, rows: 1, knobs: [])),
]

// 키 칸 수와 노브 위치를 정하는 창. 취소하면 nil을 돌려준다.
final class LayoutDialog: NSObject, NSTextFieldDelegate {
  private let alert = NSAlert(), layout: Layout
  private let preset = NSPopUpButton(frame: .zero, pullsDown: true)
  private let columns = NSPopUpButton(), rows = NSPopUpButton(), count = NSPopUpButton()
  private let sides = (0..<Grid.maxKnobs).map { _ in NSPopUpButton() }
  private let custom = NSButton(checkboxWithTitle: "키 번호 직접 지정", target: nil, action: nil)
  private let ids = NSTextField(), message = NSTextField(wrappingLabelWithString: ""), stage = NSView(), pad = Pad()

  init(_ l: Layout, white: Bool) { layout = l; super.init(); pad.white = white; build(); show(l.grid) }

  var grid: Grid {
    Grid(columns: columns.indexOfSelectedItem + 1, rows: rows.indexOfSelectedItem + 1,
         knobs: sides.prefix(count.indexOfSelectedItem).map { sideNames[$0.indexOfSelectedItem].0 },
         keyIds: custom.state == .on ? ids.stringValue.split { !$0.isNumber }.map { Int($0) ?? 0 } : nil)
  }

  func run() -> Grid? { alert.runModal() == .alertFirstButtonReturn && grid.problem == nil ? grid : nil }

  private func build() {
    alert.messageText = "키패드 배열"
    alert.informativeText = "창에 보이는 배열만 바뀝니다. 키패드에 저장된 단축키는 그대로입니다."
    alert.addButton(withTitle: "저장"); alert.addButton(withTitle: "취소").keyEquivalent = "\u{1b}"
    let box = NSView(frame: NSRect(x: 0, y: 0, width: 364, height: 368))
    func put(_ v: NSView, _ x: CGFloat, _ y: CGFloat, _ w: CGFloat, _ h: CGFloat = 26) { v.frame = NSRect(x: x, y: y, width: w, height: h); box.addSubview(v) }
    func label(_ s: String, _ x: CGFloat, _ y: CGFloat, _ w: CGFloat = 70) { put(NSTextField(labelWithString: s), x, y + 4, w, 18) }
    put(stage, 0, 212, 364, 156)
    stage.addSubview(pad); pad.preview = true
    preset.addItem(withTitle: "자주 쓰는 배열 고르기"); preset.addItems(withTitles: presets.map(\.0))
    put(preset, 0, 178, 364)
    for p in [columns, rows] { p.addItems(withTitles: (1...Grid.maxSide).map { "\($0)칸" }) }
    label("키 가로", 0, 146); put(columns, 70, 146, 86); label("세로", 176, 146, 40); put(rows, 216, 146, 86)
    count.addItems(withTitles: (0...Grid.maxKnobs).map { $0 == 0 ? "없음" : "\($0)개" })
    label("노브 개수", 0, 114); put(count, 70, 114, 86)
    label("위치 1~3", 0, 82)
    for (i, s) in sides.enumerated() { s.addItems(withTitles: sideNames.map { $0.1 }); put(s, 70 + CGFloat(i) * 98, 82, 98) }
    put(custom, 0, 52, 140, 20); put(ids, 146, 50, 218, 24)
    ids.placeholderString = "1 2 3 4 5 6"; ids.delegate = self
    message.font = .systemFont(ofSize: 11); put(message, 0, 0, 364, 44)
    preset.target = self; preset.action = #selector(pickPreset)
    for c in [columns, rows, count, custom] + sides as [NSControl] { c.target = self; c.action = #selector(changed) }
    alert.accessoryView = box
  }

  private func show(_ g: Grid) {
    columns.selectItem(at: g.columns - 1); rows.selectItem(at: g.rows - 1); count.selectItem(at: g.knobs.count)
    for (i, s) in sides.enumerated() { s.selectItem(at: sideNames.firstIndex { $0.0 == (i < g.knobs.count ? g.knobs[i] : .right) }!) }
    custom.state = g.keyIds == nil ? .off : .on
    ids.stringValue = (g.keyIds ?? Array(1...g.keyCount)).map(String.init).joined(separator: " ")
    changed()
  }

  @objc private func pickPreset() {
    let i = preset.indexOfSelectedItem - 1
    if presets.indices.contains(i) { show(presets[i].1) }
  }
  func controlTextDidChange(_ n: Notification) { changed() }

  @objc private func changed() {
    ids.isEnabled = custom.state == .on
    if custom.state == .off { ids.stringValue = (1...max(1, columns.indexOfSelectedItem + 1) * (rows.indexOfSelectedItem + 1)).map(String.init).joined(separator: " ") }
    for (i, s) in sides.enumerated() { s.isEnabled = i < count.indexOfSelectedItem }
    let g = grid, bad = g.problem
    alert.buttons[0].isEnabled = bad == nil
    message.stringValue = bad ?? (g.keyIds == nil ? "키 번호는 왼쪽 위부터 차례로 매깁니다. 저장한 키가 다른 자리에서 나오면 직접 지정하세요." : "왼쪽 위부터 차례로 키패드의 키 번호를 적습니다.")
    message.textColor = bad == nil ? .secondaryLabelColor : .systemRed
    guard bad == nil else { return }
    pad.layout_ = Layout(grid: g, keys: layout.keys, knobs: layout.knobs)
    let s = pad.geo.size, f = min(stage.frame.width / s.width, stage.frame.height / s.height, 1.2)
    pad.frame = NSRect(x: (stage.frame.width - s.width * f) / 2, y: (stage.frame.height - s.height * f) / 2, width: s.width * f, height: s.height * f)
    pad.needsDisplay = true; stage.needsDisplay = true
  }
}
