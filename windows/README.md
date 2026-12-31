# Windows 앱

C#과 WPF로 만들었습니다. 64비트 Windows 10(1903 이후)과 11이 대상이며, 이미 들어 있는 .NET Framework 4.8을 쓰므로 따로 설치할 것이 없습니다.

> **작업 중입니다.** 코드만 작성했고 아직 빌드와 테스트를 하지 않았습니다. 이어서 할 때는 GitHub의 Actions에서 windows를 직접 실행해 빌드부터 확인하고, 그다음 아래 **처음 시험하기** 순서로 실제 키패드를 시험합니다.

## 받기

GitHub의 **Actions → windows → 최근 성공한 실행 → KeypadOverlay-windows**에서 받아 압축을 풀고 `KeypadOverlay.exe`를 실행합니다. GitHub에 로그인해야 받을 수 있습니다. 서명하지 않은 파일이라 처음 실행할 때 Windows 경고가 나올 수 있습니다.

직접 만들려면 [.NET SDK](https://dotnet.microsoft.com/download) 8 이상을 설치하고 저장소 폴더에서 실행합니다.

```powershell
dotnet run --project windows/KeypadOverlay.Tests -c Release
dotnet build windows/KeypadOverlay -c Release -o out
```

## 처음 시험하기

1. 키패드를 꽂고 앱을 실행합니다. 창을 우클릭해 **키패드 연결 진단…** 을 엽니다. 이 기능은 키패드에 아무것도 쓰지 않습니다.
2. "저장할 준비가 됐습니다"가 나오면 다음으로 갑니다. 아니면 **복사**를 눌러 내용을 보관하고 여기서 멈춥니다.
3. **편집 모드**를 켜고 **아랫줄 가운데 키**를 클릭합니다. 단축키를 입력하고 **키패드에도 저장**을 체크한 뒤 저장합니다. macOS에서 실제로 확인한 키라 문제가 생겼을 때 원인을 찾기 쉽습니다.
4. 안내에 따라 그 키를 누르고, 나머지 키와 노브가 그대로인지도 확인합니다.
5. 잘 되면 노브와 미디어 키를 하나씩 시험합니다.

## macOS와 다른 점

- `cmd`는 Windows 키로 입력되고 화면에는 `Win`으로 나옵니다. macOS용으로 저장한 `cmd+z` 같은 단축키는 Windows에서 맞지 않습니다. 단축키는 키패드에 저장되므로 키패드를 다른 PC로 옮겨도 그대로입니다.
- 노브의 확대/축소는 `Ctrl`과 숫자 키패드 조합입니다.
- 편집 중 Windows 키 조합까지 읽으려고 키보드 훅을 씁니다. 편집 모드이거나 편집창이 열려 있고 이 앱이 맨 앞에 있을 때만 키를 처리하며, 저장하거나 내보내지 않습니다.
- 설정은 `%APPDATA%\KeypadOverlay\keys.json`에 있고 형식은 [macOS와 같습니다](../docs/settings.md).

## 폴더

| 폴더 | 내용 |
|---|---|
| `KeypadOverlay/Core` | 화면과 무관한 코드: 키 표, 단축키, 전송 데이터, 배열, 설정 |
| `KeypadOverlay/App` | 창, 편집, 키보드 입력, 키패드 전송 |
| `KeypadOverlay.Tests` | `shared/test-vectors.json` 비교를 포함한 테스트 |

`KeypadOverlay.exe --self-test 폴더`는 임시 설정과 가짜 전송으로 편집 흐름을 확인하고 결과와 화면 그림을 폴더에 남깁니다.
