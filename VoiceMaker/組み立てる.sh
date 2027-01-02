#!/bin/zsh
# 「Irodoriの声」(Mac用)を組み立てる。使い方: 組み立てる.sh キャラクターのフォルダ irodori-cpuのフォルダ 出すアプリ
#   キャラクターのフォルダ … 中に rinko、nero、iris があり、それぞれ voice.gguf が入っているもの
set -e; export LC_ALL=en_US.UTF-8
CH=${1:A}; VO=${2:A}; OUT=${3:A}; cd "${0:A:h}"
[ -e "$OUT" ] && { echo "もうある: $OUT"; exit 1; }
W=$(mktemp -d); A="$W/Irodoriの声.app"; R="$A/Contents/Resources"
mkdir -p "$A/Contents/MacOS" "$R/Voices" "$W/i.iconset"
swiftc -O -swift-version 5 -target arm64-apple-macosx14.0 main.swift -o "$A/Contents/MacOS/IrodoriKoe"
swiftc icon.swift -o "$W/icon" && "$W/icon" "$W/i.png"
for n in 16 32 128 256 512; do
  sips -z $n $n "$W/i.png" --out "$W/i.iconset/icon_${n}x${n}.png" >/dev/null
  sips -z $((n*2)) $((n*2)) "$W/i.png" --out "$W/i.iconset/icon_${n}x${n}@2x.png" >/dev/null
done
iconutil -c icns "$W/i.iconset" -o "$R/icon.icns"
cp "$VO/irodori-cpu" "$R/"; cp "$VO/LICENSE" "$R/irodori-cpu-LICENSE.txt"
# 中に持つ声は、配ってよい3人だけ
cp "$CH/rinko/voice.gguf" "$R/Voices/凛子.gguf"; cp "$CH/nero/voice.gguf" "$R/Voices/ネロ.gguf"; cp "$CH/iris/voice.gguf" "$R/Voices/アイリス.gguf"
cat > "$A/Contents/Info.plist" <<'P'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleIdentifier</key><string>local.nurubo.irodori-koe</string>
<key>CFBundleName</key><string>Irodoriの声</string>
<key>CFBundleExecutable</key><string>IrodoriKoe</string>
<key>CFBundleIconFile</key><string>icon</string>
<key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleShortVersionString</key><string>1.1</string>
<key>CFBundleDevelopmentRegion</key><string>ja</string>
<key>LSMinimumSystemVersion</key><string>14.0</string>
<key>NSHighResolutionCapable</key><true/>
</dict></plist>
P
codesign --force --deep -s - "$A"
mv "$A" "$OUT"; rm -rf "$W"
