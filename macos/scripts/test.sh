#!/bin/bash
# 단위 테스트와 화면 자체 시험. 화면 시험은 창이 10여 초 동안 떴다 닫힌다.
# 키패드에 실제로 쓰지 않고 개인 설정도 바꾸지 않는다.
set -euo pipefail
cd "$(dirname "$0")/.."
swift test
"$(swift build --show-bin-path)/KeypadOverlay" --self-test
