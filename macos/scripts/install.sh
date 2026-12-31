#!/bin/bash
# 앱을 빌드해 ~/Applications에 설치하고 실행한다. 이미 있는 개인 설정은 건드리지 않는다.
#   --autostart   로그인할 때 자동 실행 등록
#   --no-launch   실행 중인 앱을 끄거나 새로 띄우지 않음
set -euo pipefail
cd "$(dirname "$0")/.."
AUTOSTART=0; LAUNCH=1
for a in "$@"; do case "$a" in
  --autostart) AUTOSTART=1 ;; --no-launch) LAUNCH=0 ;;
  *) echo "모르는 옵션: $a" >&2; exit 2 ;;
esac; done

scripts/build.sh
APP="$HOME/Applications/KeypadOverlay.app"
CFG="$HOME/Library/Application Support/KeypadOverlay/keys.json"

if [ "$LAUNCH" = 1 ]; then pkill -x KeypadOverlay && sleep 1 || true; fi
mkdir -p "$HOME/Applications" "$(dirname "$CFG")"
rm -rf "$APP"
cp -R build/KeypadOverlay.app "$APP"
[ -e "$CFG" ] || cp ../shared/keys.example.json "$CFG"

if [ "$AUTOSTART" = 1 ]; then
  PLIST="$HOME/Library/LaunchAgents/local.keypad-overlay.plist"
  mkdir -p "$(dirname "$PLIST")"
  cat > "$PLIST" <<P
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>Label</key><string>local.keypad-overlay</string>
<key>ProgramArguments</key><array><string>/usr/bin/open</string><string>-g</string><string>$APP</string></array>
<key>RunAtLoad</key><true/>
</dict></plist>
P
  echo "다음 로그인부터 자동으로 실행됩니다."
fi
if [ "$LAUNCH" = 1 ]; then open "$APP"; fi
echo "설치됨: $APP"
