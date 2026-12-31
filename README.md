# Keypad Overlay

키 6개와 노브가 있는 USB 매크로 키패드(`1189:8890`)의 배열을 작은 창으로 띄워 두고, 단축키를 편집해 키패드에 직접 저장하는 앱입니다.

![아이콘](assets/icon.png)

| 폴더 | 내용 |
|---|---|
| `macos/` | macOS 앱 (Swift, AppKit) |
| `windows/` | Windows 앱 (아직 없음) |
| `shared/` | 두 앱이 함께 쓰는 키 코드 표, 설정 예시, 정답 목록 |
| `docs/` | [키패드 통신 규칙](docs/protocol.md), [설정 파일 형식](docs/settings.md) |
| `assets/` | 아이콘과 아이콘을 그리는 코드 |

## macOS

macOS 13 이상과 Xcode가 필요합니다.

```bash
macos/scripts/test.sh                  # 테스트
macos/scripts/build.sh                 # macos/build/KeypadOverlay.app 만들기
macos/scripts/install.sh --autostart   # 설치, 실행, 로그인 때 자동 실행
```

창을 우클릭하면 크기, 불투명도, 창 위치, 편집 모드를 고를 수 있습니다.

편집 모드에서 키를 누르거나 칸을 클릭하면 편집창이 열립니다. **키패드에도 저장**을 체크해야 실제 단축키가 바뀝니다.

## 알려진 제한

- 키패드에 저장된 값을 읽어 오는 방법이 없어, 저장한 뒤 직접 눌러 확인합니다.
- 키 하나에 단축키 하나만 저장합니다. 여러 키를 이어서 누르는 매크로는 지원하지 않습니다.
- 실제 기기로 확인한 쓰기는 아랫줄 가운데 키의 단축키뿐입니다. 나머지 키, 노브, 미디어 키는 가짜 전송으로만 시험했습니다.

## 출처

통신 규칙은 [ch57x-keyboard-tool](https://github.com/kriomant/ch57x-keyboard-tool)(MIT 또는 Apache-2.0)을 참고했습니다. 앱 코드는 따로 작성했습니다.
