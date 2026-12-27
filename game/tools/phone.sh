#!/bin/bash
# 打包 Unity 版，用 Wi-Fi 裝到 iPhone。不用接線；手機要開著，並和這台 Mac 在同一個 Wi-Fi。先關掉 Unity。
# 用法：game/tools/phone.sh          重新打包再安裝（十幾分鐘）
#       game/tools/phone.sh install  只把上次打包好的裝上去
# 手機名稱不是 Tim Net 時：PHONE="名稱" game/tools/phone.sh
cd "$(dirname "$0")/../../unity" || exit 1
PHONE="${PHONE:-Tim Net}"; LOG="$PWD/Build/log"; mkdir -p "$LOG"
fail() { echo "$1，紀錄在 $2"; grep -E "error:|error CS" "$2" | sort -u | head -8; exit 1; }
if [ "$1" != install ]; then
  version=$(sed -n 's/^m_EditorVersion: //p' ProjectSettings/ProjectVersion.txt)
  echo "Unity 輸出中…"
  "/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath "$PWD" -buildTarget iOS -executeMethod ProjectTools.ExportIPhone -logFile "$LOG/unity.log" || fail "Unity 輸出失敗" "$LOG/unity.log"
  echo "打包中…"
  xcodebuild -project Build/iOS/Unity-iPhone.xcodeproj -scheme Unity-iPhone -configuration Release -destination 'generic/platform=iOS' -derivedDataPath Build/DerivedData \
    -archivePath Build/RoadLife.xcarchive CODE_SIGNING_ALLOWED=NO DEVELOPMENT_TEAM=T64L35LXD9 archive > "$LOG/archive.log" 2>&1 || fail "打包失敗" "$LOG/archive.log"
  # signed only now: the archive itself needs no certificate
  cat > "$LOG/phone.plist" <<'P'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict><key>method</key><string>release-testing</string><key>destination</key><string>export</string><key>teamID</key><string>T64L35LXD9</string><key>signingStyle</key><string>automatic</string></dict></plist>
P
  xcodebuild -exportArchive -archivePath Build/RoadLife.xcarchive -exportPath Build/Phone -exportOptionsPlist "$LOG/phone.plist" -allowProvisioningUpdates > "$LOG/sign.log" 2>&1 || fail "簽署失敗" "$LOG/sign.log"
fi
echo "安裝到 ${PHONE}…"
xcrun devicectl device install app --device "$PHONE" --timeout 300 Build/Phone/ProductName.ipa > "$LOG/install.log" 2>&1 || { tail -5 "$LOG/install.log"; echo "裝不上去：確認手機開著，並連著同一個 Wi-Fi"; exit 1; }
echo "裝好了"
