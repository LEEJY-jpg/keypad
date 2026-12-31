# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## 개요

USB 매크로 키패드(`1189:8890`)의 배열을 작은 창으로 보여 주고, 단축키를 편집해 키패드에 저장하는 앱이다. 같은 기능을 macOS(Swift, AppKit)와 Windows(C#, WPF, .NET Framework 4.8)로 **따로 구현**했고 외부 라이브러리는 쓰지 않는다. 두 앱이 공유하는 것은 코드가 아니라 `shared/`의 데이터와 `docs/`의 규칙이다.

- 사용법과 알려진 제한: `README.md`, `windows/README.md`
- 전송 데이터 규칙: `docs/protocol.md`
- `keys.json` 형식과 버전별 호환: `docs/settings.md`

## 명령

```bash
macos/scripts/test.sh                      # 단위 테스트 + 화면 자체 시험 (창이 30초쯤 뜬다)
swift test --package-path macos                     # 단위 테스트만
swift test --package-path macos --filter testVectors  # 하나만
macos/scripts/build.sh                     # macos/build/KeypadOverlay.app
macos/scripts/install.sh                   # ~/Applications에 설치하고 실행 중인 앱을 새로 띄움
```

```powershell
dotnet run --project windows/KeypadOverlay.Tests -c Release   # 테스트 전체 (콘솔 프로그램이라 하나만 고를 수 없다)
dotnet build windows/KeypadOverlay -c Release -o out
out/KeypadOverlay.exe --self-test 폴더                         # 화면 자체 시험. 폴더에 log.txt와 화면 그림
```

- WPF라 Windows 앱은 맥에서 확인할 수 없다. `windows/`, `shared/`를 푸시하면 GitHub Actions(`windows.yml`)가 테스트, 빌드, 자체 시험을 한다. macOS용 CI는 없으므로 로컬에서 `test.sh`를 돌린다.
- 린터는 없다. Windows 쪽은 경고를 오류로 처리하고 C# 9까지만 쓴다.
- macOS 자체 시험은 디버그 빌드에만 들어 있다. `SNAP=<이미 있는 폴더>`를 주면 화면 그림을 남긴다.

## 구조

두 앱 모두 화면과 무관한 코어와 앱으로 나뉜다. 단위 테스트는 코어만 다루고, 창과 편집 흐름은 자체 시험이 다룬다.

| 역할 | macOS | Windows |
|---|---|---|
| 코어 | `Sources/KeypadCore` | `KeypadOverlay/Core` (테스트 프로젝트가 소스를 직접 포함) |
| 창 전체와 키 입력 분배 | `App.swift` | `Controller.cs`, `Keys.cs`(키보드 훅) |
| 키패드 하나를 맡은 창 | `PadWindow.swift` | `PadWindow.cs` |
| USB 전송 | `KeypadUSB.swift` (IOUSBHost) | `KeypadHid.cs` (HID `WriteFile`) |

### 두 앱을 함께 고칠 것

- 키 표와 아이콘 표는 각 앱 코드에 들어 있고, 테스트가 `shared/keycodes.json`, `shared/icons.json`과 같은지 확인한다. 하나를 바꾸면 JSON, `KeyTable`/`IconTable`의 Swift와 C#을 모두 고친다.
- 전송 데이터의 정답은 `shared/test-vectors.json`이고 두 테스트가 함께 쓴다. 규칙이 바뀌면 `docs/protocol.md`도 고친다.
- 설정 파일은 두 앱이 같은 형식을 쓴다. 필드를 더하면 `docs/settings.md`에 어느 버전부터인지 적는다. 버전 1, 2 파일도 계속 읽어야 한다.
- 버전은 `macos/Resources/Info.plist`(`CFBundleVersion`도 올림), `windows/KeypadOverlay/KeypadOverlay.csproj`, `app.manifest`, `windows/README.md`에 있다.

### 알아 둘 규칙

- **단축키 표기가 메모리에서 다르다.** 파일은 둘 다 `ctrl+alt+s` 같은 공통 표기지만, macOS의 `Cell.shortcut`은 화면 표시(`⌃⌥S`)이고 Windows는 공통 표기 그대로다. macOS에서는 `Shortcut(display:)`와 `Shortcut(neutral:)`을 구분해 쓴다.
- **칸 번호와 키패드 번호는 다르다.** 칸 번호는 0~11이 키, 12부터 노브마다 왼쪽·누르기·오른쪽이다. 보낼 때는 `deviceID`로 1~21로 바꾸며, `keyIds`가 있으면 키 번호가 달라진다. 배열을 줄여도 숨은 칸의 내용은 지우지 않는다.
- **키패드의 값은 읽을 수 없다.** 그래서 마지막으로 보낸 값(`sent`, 키패드 번호 기준)을 기억해 두고, 지금 값과 다르면 "보내지 않음"(주황색 점)으로 표시한다. 보내기 직전에 기록을 지우고 성공하면 다시 적어, 도중에 실패한 칸은 점이 남는다.
- **키패드에는 고유 번호가 없어 USB 포트로 구분한다.** `knownPort`가 확실하지 않다고 하면 짐작하지 않고 사용자에게 묻는다.
- 배열과 단축키는 `keys.json`(창마다 `keys-2.json`…)에, 이 PC에서만 뜻이 있는 것(이름, 포트, 창 위치, `sent`, macOS의 키캡 색 `cap`)은 macOS는 UserDefaults, Windows는 `pads.json`에 둔다.
- 키패드는 이어서 입력하는 키를 여러 번의 키 입력으로 보내므로, 앱이 0.25초 동안 모아 한 단축키로 넘긴다(`App.collect`, Windows는 `Controller`의 `burst`).

### 실제 키패드와 개인 설정 보호

자체 시험은 임시 설정과 가짜 전송으로 돈다. 바꿔 끼우는 지점은 macOS의 전역 변수(`ud`, `configURL`, `sendToPad`, `connectedPads`, `discard`, `autoOffer`)와 Windows의 `KeypadHid.Send`/`Ports`, `Controller.Discard`, `Controller` 생성자다. USB, 설정, 파일 삭제를 건드리는 새 코드는 이 지점을 거쳐야 시험이 실제 키패드나 설정을 바꾸지 않는다.

`KEYPAD_CFG`는 설정 파일 위치만 바꾸고 UserDefaults는 분리하지 않는다. 실제 전송도 막지 않는다.

실제 기기로 확인한 범위는 좁다(`README.md`의 "알려진 제한"). 가짜 전송으로만 시험한 것을 문서에 확인했다고 적지 않는다.
