#!/bin/zsh
# 入力欄とふきだしの部品を組み立てる(MascotTalk.m か Ear.swift を直したとき)
cd "$(dirname "$0")"; B=../Assets/Plugins/macOS/MascotTalk.bundle/Contents; mkdir -p $B/MacOS
W=$(mktemp -d); export -n SDKROOT 2>/dev/null; unset SDKROOT
for a in arm64 x86_64; do
  xcrun --sdk macosx clang -c -fobjc-arc -O2 -arch $a -mmacosx-version-min=12.0 MascotTalk.m -o $W/talk-$a.o || exit 1
  xcrun --sdk macosx swiftc -O -swift-version 5 -parse-as-library -target $a-apple-macosx12.0 -module-name MascotEar -emit-library -Xlinker -bundle Ear.swift $W/talk-$a.o -framework Cocoa -o $W/out-$a || exit 1
done
lipo -create $W/out-arm64 $W/out-x86_64 -output $B/MacOS/MascotTalk
cat > $B/Info.plist <<'P'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict><key>CFBundleIdentifier</key><string>com.nurubo.mascot.talk</string><key>CFBundleName</key><string>MascotTalk</string><key>CFBundleExecutable</key><string>MascotTalk</string><key>CFBundlePackageType</key><string>BNDL</string><key>CFBundleVersion</key><string>1</string></dict></plist>
P
codesign -f -s - ../Assets/Plugins/macOS/MascotTalk.bundle
