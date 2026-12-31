import AppKit
import KeypadCore

// 설정 창. 위쪽은 모든 창에 함께 적용하는 모양, 아래쪽은 고른 키패드의 설정
final class Settings: NSObject, NSWindowDelegate {
  private unowned let app: App
  let window = NSWindow(contentRect: .zero, styleMask: [.titled, .closable], backing: .buffered, defer: false)
  private static let scales = [80, 100, 140]
  private static let modes = [(2, "항상 위"), (1, "일반 창처럼 (다른 창에 가려짐)"), (0, "바탕화면에 붙이기 (맨 아래)")]
  private let size = NSSegmentedControl(labels: ["작게", "보통", "크게"], trackingMode: .selectOne, target: nil, action: nil)
  private let opacity = NSSlider(value: 100, minValue: 30, maxValue: 100, target: nil, action: nil), percent = NSTextField(labelWithString: "100%")
  private let keys = NSButton(checkboxWithTitle: "키에 단축키 표시", target: nil, action: nil)
  private let mode = NSPopUpButton(), which = NSPopUpButton()
  private let name = NSTextField(labelWithString: ""), shape = NSTextField(labelWithString: ""), usb = NSTextField(labelWithString: "")
  private let cap = NSSegmentedControl(labels: ["검정", "흰색"], trackingMode: .selectOne, target: nil, action: nil)
  private let knob = NSPopUpButton(frame: .zero, pullsDown: true)
  private var portButton = NSButton(), removeButton = NSButton(), whichRow: NSGridRow!, nameRow: NSGridRow!, knobRow: NSGridRow!
  private var grid: NSGridView!, timer: Timer?, current: PadWindow?

  init(_ a: App) {
    app = a; super.init()
    func button(_ t: String, _ s: Selector) -> NSButton { let b = NSButton(title: t, target: self, action: s); b.bezelStyle = .rounded; return b }
    func line(_ v: NSView...) -> NSStackView { let s = NSStackView(views: v); s.spacing = 8; return s }
    func label(_ t: String) -> NSTextField { NSTextField(labelWithString: t) }
    func head(_ t: String) -> NSTextField { let l = label(t); l.font = .boldSystemFont(ofSize: 13); return l }
    size.target = self; size.action = #selector(pickSize); opacity.target = self; opacity.action = #selector(slide)
    opacity.widthAnchor.constraint(equalToConstant: 200).isActive = true
    keys.toolTip = "키마다 다르게 하려면 그 키를 고칠 때 정합니다."; keys.target = self; keys.action = #selector(toggleKeys)
    percent.font = .monospacedDigitSystemFont(ofSize: 13, weight: .regular)
    for (v, t) in Self.modes { mode.addItem(withTitle: t); mode.lastItem!.tag = v }
    mode.target = self; mode.action = #selector(pickMode); which.target = self; which.action = #selector(pickPad)
    cap.target = self; cap.action = #selector(pickCap)
    knob.target = self; knob.action = #selector(restoreKnob(_:))
    portButton = button("다시 지정…", #selector(resetPort)); removeButton = button("이 창 없애기…", #selector(removePad))
    let line1 = NSBox(); line1.boxType = .separator
    grid = NSGridView(views: [
      [head("모양"), NSGridCell.emptyContentView],
      [label("크기"), size],
      [label("불투명도"), line(opacity, percent)],
      [label("창 위치"), mode],
      [NSGridCell.emptyContentView, keys],
      [line1, NSGridCell.emptyContentView],
      [head("키패드"), NSGridCell.emptyContentView],
      [label("창"), which],
      [label("이름"), line(name, button("바꾸기…", #selector(rename)))],
      [label("배열"), line(shape, button("바꾸기…", #selector(editLayout)))],
      [label("키캡 색"), cap],
      [label("단축키"), button("키를 눌러 채우기…", #selector(fill))],
      [label("노브"), knob],
      [label("USB"), line(usb, portButton)],
      [label("설정 파일"), line(button("파일로 편집", #selector(openFile)), button("다시 불러오기", #selector(reload)))],
      [NSGridCell.emptyContentView, line(button("키패드 창 추가…", #selector(addPad)), removeButton)],
    ])
    grid.column(at: 0).xPlacement = .trailing; grid.rowAlignment = .none; grid.rowSpacing = 10; grid.columnSpacing = 12
    for r in 0..<grid.numberOfRows { grid.row(at: r).yPlacement = .center }
    for r in [0, 6] { grid.mergeCells(inHorizontalRange: NSRange(location: 0, length: 2), verticalRange: NSRange(location: r, length: 1)); grid.cell(atColumnIndex: 0, rowIndex: r).xPlacement = .leading }
    grid.mergeCells(inHorizontalRange: NSRange(location: 0, length: 2), verticalRange: NSRange(location: 5, length: 1)); grid.cell(atColumnIndex: 0, rowIndex: 5).xPlacement = .fill
    whichRow = grid.row(at: 7); nameRow = grid.row(at: 8); knobRow = grid.row(at: 12)
    let box = NSView(); grid.translatesAutoresizingMaskIntoConstraints = false; box.addSubview(grid)
    NSLayoutConstraint.activate([grid.leadingAnchor.constraint(equalTo: box.leadingAnchor, constant: 22), grid.trailingAnchor.constraint(equalTo: box.trailingAnchor, constant: -22),
                                 grid.topAnchor.constraint(equalTo: box.topAnchor, constant: 18), grid.bottomAnchor.constraint(equalTo: box.bottomAnchor, constant: -18), box.widthAnchor.constraint(greaterThanOrEqualToConstant: 400)])
    window.title = "키패드 배열 창 설정"; window.contentView = box; window.isReleasedWhenClosed = false; window.level = .floating; window.delegate = self
  }

  func show(_ p: PadWindow) {
    let first = !window.isVisible
    current = p; refresh()
    if first { window.center() }
    NSApp.activate(ignoringOtherApps: true); window.makeKeyAndOrderFront(nil)
    // 열려 있는 동안 USB 연결 상태를 갱신한다.
    if timer == nil { timer = Timer.scheduledTimer(withTimeInterval: 1.5, repeats: true) { [weak self] _ in self?.refreshPort() } }
  }
  func windowWillClose(_ n: Notification) { timer?.invalidate(); timer = nil; current = nil }

  // 지금 고른 창. 없어졌으면 첫 창
  private var pad: PadWindow { app.pads.first { $0 === current } ?? app.pads[0] }

  func refresh() {
    guard current != nil, app.pads.count == app.infos.count, !app.pads.isEmpty else { return }
    size.selectedSegment = Self.scales.firstIndex(of: app.scale) ?? -1
    opacity.integerValue = app.opacity; percent.stringValue = "\(app.opacity)%"
    mode.selectItem(withTag: app.mode); keys.state = app.showKeys ? .on : .off
    let p = pad, many = app.pads.count > 1, g = p.pad.layout_.grid
    which.removeAllItems()
    for i in app.infos { which.menu!.addItem(NSMenuItem(title: i.name, action: nil, keyEquivalent: "")) }
    which.selectItem(at: p.index); whichRow.isHidden = !many; nameRow.isHidden = !many; removeButton.isHidden = !many
    name.stringValue = p.info.name; cap.selectedSegment = p.pad.white ? 1 : 0
    shape.stringValue = p.pad.valid ? "키 \(g.columns)×\(g.rows), 노브 \(g.knobs.count)개" : "설정 파일을 읽지 못했습니다"
    knob.removeAllItems(); knob.addItem(withTitle: "확대/축소로 되돌리기")
    for k in g.knobs.indices { knob.addItem(withTitle: g.knobs.count == 1 ? "이 노브 되돌리기…" : "노브 \(k + 1) 되돌리기…"); knob.lastItem!.tag = k }
    knobRow.isHidden = g.knobs.isEmpty || !p.pad.valid
    refreshPort()
    window.contentView!.layoutSubtreeIfNeeded()
    // 왼쪽 위를 그대로 두고 내용에 맞춘다.
    let want = window.frameRect(forContentRect: NSRect(origin: .zero, size: window.contentView!.fittingSize)).size, o = window.frame
    if want != o.size { window.setFrame(NSRect(x: o.minX, y: o.maxY - want.height, width: want.width, height: want.height), display: true) }
  }
  private func refreshPort() {
    guard current != nil, app.pads.count == app.infos.count else { return }
    let now = connectedPads(), port = pad.info.port, many = app.pads.count > 1
    let t: String
    if let port { t = now.contains { $0.port == port } ? "연결됨" : "지정한 포트에 연결되지 않음" }
    else if now.isEmpty { t = "연결되지 않음" }
    else if many || now.count > 1 { t = "아직 지정하지 않음 · 보낼 때 물어봄" }
    else { t = "연결됨" }
    if usb.stringValue != t { usb.stringValue = t }
    portButton.isEnabled = many || port != nil || now.count > 1
  }

  @objc private func pickSize() { app.setScale(Self.scales[size.selectedSegment]) }
  @objc private func slide() { let v = Int((opacity.doubleValue / 5).rounded()) * 5; app.setOpacity(v); percent.stringValue = "\(v)%" }
  @objc private func pickMode() { app.setMode(mode.selectedTag()) }
  @objc private func pickCap() { pad.setWhite(cap.selectedSegment == 1) }
  @objc private func toggleKeys() { app.setShowKeys(keys.state == .on) }
  @objc private func pickPad() { current = app.pads[which.indexOfSelectedItem]; refresh() }

  // 안내창이 뜨는 동작은 끝난 뒤 설정 창으로 돌아온다.
  private func run(_ f: () -> Void) { f(); refresh(); if window.isVisible, app.editingPad == nil { window.makeKey() } }
  @objc private func rename() { run(pad.rename) }
  @objc private func editLayout() { run(pad.editLayout) }
  @objc private func fill() { pad.startFill() }
  @objc private func resetPort() { run(pad.resetPort) }
  @objc private func openFile() { pad.edit() }
  @objc private func reload() { run(pad.reload) }
  @objc private func addPad() { let n = app.pads.count; run(app.addPad); if app.pads.count > n { current = app.pads.last; refresh() } }
  @objc private func removePad() { run(pad.removeSelf) }
  @objc private func restoreKnob(_ p: NSPopUpButton) { let k = p.selectedItem?.tag ?? 0; run { pad.restoreKnob(k) } }

  // 편집 모드가 켜져 있어도 이 창에서 누른 키는 편집에 쓰지 않는다. 처리했으면 true
  func handle(_ e: NSEvent) -> Bool {
    guard e.keyCode == 53 || (e.keyCode == 13 && e.modifierFlags.contains(.command)) else { return false }
    window.close(); return true
  }
}
