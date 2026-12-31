# 설정 파일 형식

예시는 [keys.example.json](../shared/keys.example.json)입니다. macOS에서는 `~/Library/Application Support/KeypadOverlay/keys.json`에 저장됩니다.

- `version`: 현재 2
- `keys`: 윗줄 왼쪽부터 6개
- `knob`: 왼쪽 돌리기, 누르기, 오른쪽 돌리기 순서로 3개
- 각 항목: `shortcut`(단축키), `label`(설명)

단축키는 `ctrl+alt+s`처럼 쓰거나 `volume_up` 같은 미디어 키 이름을 씁니다. 보조키는 `ctrl`, `alt`, `shift`, `cmd` 순서로 저장합니다. 쓸 수 있는 이름은 [keycodes.json](../shared/keycodes.json)에 있습니다.

화면에는 OS에 맞게 보여 줍니다. 예를 들어 `ctrl+alt+s`는 macOS에서 `⌃⌥S`입니다.

macOS 앱은 `version`이 없는 예전 형식(`["⌃⌥S", "설명"]`)도 읽고, 다음에 저장할 때 새 형식으로 바꿉니다. 새 형식으로 바뀐 파일은 1.0 버전에서 읽을 수 없습니다.
