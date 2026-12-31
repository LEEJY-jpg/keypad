# 키패드 통신 규칙

대상은 USB `1189:8890`입니다. [ch57x-keyboard-tool](https://github.com/kriomant/ch57x-keyboard-tool) v1.7.0의 k8890 방식을 참고했습니다.

- 인터페이스 1(HID, subclass 0, protocol 0), interrupt OUT 엔드포인트 `0x02`
- 메시지 하나는 64바이트이고, 남는 자리는 0으로 채웁니다.

## 보내는 순서

| 순서 | 내용 (16진수) | 뜻 |
|---|---|---|
| 1 | `00` | 시작 |
| 2 | `03 fe 01 01 01` | 레이어 1 선택 |
| 3 | 아래 표 | 동작 지정 |
| 4 | `03 aa aa` | 저장 |

| 동작 | 3번에서 보내는 메시지 |
|---|---|
| 단축키 | `03 <번호> 11 01 00 00 00`, 이어서 `03 <번호> 11 01 01 <보조키> <키 코드>` |
| 미디어 키 | `03 <번호> 12 <코드> 00` |

보조키는 ctrl 1, shift 2, alt 4, cmd(Windows 키) 8을 더한 값입니다. 코드는 [keycodes.json](../shared/keycodes.json)에 있습니다.

## 번호

| 위치 | 이름 | 번호 |
|---|---|---|
| 왼쪽 위부터 차례로 | `key1` ~ `key12` | 1 ~ 12 |
| 노브 1 왼쪽 / 누르기 / 오른쪽 | `knob_left` `knob_press` `knob_right` | 13, 14, 15 |
| 노브 2 | `knob2_left` `knob2_press` `knob2_right` | 16, 17, 18 |
| 노브 3 | `knob3_left` `knob3_press` `knob3_right` | 19, 20, 21 |

실제 기기로 확인한 번호는 3×2 키패드의 `key5`(5)뿐입니다. 기기에 따라 키 순서가 다를 수 있습니다.

새 앱을 만들 때는 [test-vectors.json](../shared/test-vectors.json)과 결과가 같은지 먼저 시험하세요.
