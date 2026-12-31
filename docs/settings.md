# 설정 파일 형식

예시는 [keys.example.json](../shared/keys.example.json)입니다. macOS에서는 `~/Library/Application Support/KeypadOverlay/keys.json`, Windows에서는 `%APPDATA%\KeypadOverlay\keys.json`에 저장됩니다.

키패드 창을 추가하면 같은 폴더에 `keys-2.json`, `keys-3.json`처럼 창마다 파일이 생깁니다. 창 이름, USB 포트, 창 위치, 키패드에 마지막으로 보낸 단축키는 이 PC에서만 뜻이 있어 따로 저장합니다. macOS는 앱 환경설정, Windows는 같은 폴더의 `pads.json`입니다.

- `version`: 현재 3
- `layout`: 키패드 배열
  - `columns`, `rows`: 키의 가로·세로 칸 수. 각각 1~6이고, 곱해서 12까지
  - `knobs`: 노브마다 위치 하나씩(`left`, `right`, `top`, `bottom`). 3개까지이며, 순서가 키패드의 노브 번호
  - `keyIds`: 키 번호를 직접 지정할 때만 적음. 왼쪽 위부터 차례로 1~12를 겹치지 않게 칸 수만큼
- `keys`: 왼쪽 위부터 차례로. 배열보다 많으면 숨은 칸의 내용으로 보관
- `knobs`: 노브마다 왼쪽 돌리기, 누르기, 오른쪽 돌리기 순서로 3개씩. 배열보다 많으면 숨은 노브의 내용으로 보관
- 각 항목: `shortcut`(단축키), `label`(설명)
  - `icon`: 직접 고른 아이콘. [icons.json](../shared/icons.json)의 이름, `none`(없음), `text:PR`(이모지나 글자 3자까지). 없으면 설명을 보고 자동으로 고름
  - `color`: 직접 고른 묶음 색. `teal`, `purple`, `orange`, `blue`, `pink`, `green`, `none`(없음). 없으면 같은 단어로 시작하는 키끼리 같은 색. 키에만 쓰고 노브에는 쓰지 않음
  - `showShortcut`: 이 키에 단축키를 적을지(`true`, `false`). 없으면 앱 설정의 **키에 단축키 표시**를 따름. 키에만 쓰고 노브에는 쓰지 않음

`icon`과 `color`는 macOS 1.3.1, Windows 1.3.4부터, `showShortcut`은 두 앱 모두 1.3.7부터 씁니다. 그보다 이전 버전은 이 값을 무시하고, 그 버전에서 저장하면 지워집니다.

단축키는 `ctrl+alt+s`처럼 쓰거나 `volume_up` 같은 미디어 키 이름을 씁니다. 보조키는 `ctrl`, `alt`, `shift`, `cmd` 순서로 저장합니다. 쓸 수 있는 이름은 [keycodes.json](../shared/keycodes.json)에 있습니다.

이어서 입력하는 키는 `"1 2 3 4 5"`처럼 빈칸 하나로 나눕니다. 10개까지이고, 보조키는 `shift`만 쓸 수 있습니다. 1.3.6부터 쓰며, 이전 버전은 저장할 수 없는 단축키로 봅니다.

화면에는 OS에 맞게 보여 줍니다. 예를 들어 `ctrl+alt+s`는 macOS에서 `⌃⌥S`, Windows에서 `Ctrl+Alt+S`입니다.

두 앱 모두 버전 2와 `version`이 없는 예전 형식(`["⌃⌥S", "설명"]`)도 읽고, 다음에 저장할 때 새 형식으로 바꿉니다. 예전 형식은 3×2에 오른쪽 노브 1개로 읽습니다. 새 형식으로 바뀐 파일은 1.1 이하 버전에서 읽을 수 없습니다.
