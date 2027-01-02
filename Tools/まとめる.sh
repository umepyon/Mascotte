#!/bin/zsh
# 配るフォルダを作る。使い方: まとめる.sh mac|windows 組み立てたもの キャラクターのフォルダ irodori-cpuのフォルダ 出す先
#   組み立てたもの … mac は Mascotte.app、windows は Mascotte.exe のあるフォルダ
#   キャラクターのフォルダ … 中に rinko、nero、iris があり、それぞれ model.vrm と voice.gguf が入っているもの
# 会話の記録、鍵、声のデータは入れない
set -e; export LC_ALL=en_US.UTF-8
OS=$1; APP=${2:A}; CH=${3:A}; VO=${4:A}; TO=${5:A}; ROOT=${0:A:h:h}
[ -e "$TO" ] && { echo "もうある: $TO"; exit 1; }
mkdir -p "$TO/docs"
# Macは、隣のファイルが見つからなくなることがあるので、使うものを全部アプリの中に入れる。Windowsは隣に置く
if [ "$OS" = mac ]; then ditto --norsrc --noextattr "$APP" "$TO/Mascotte.app"; IN="$TO/Mascotte.app/Contents/Resources/Mascotte"
else IN=$TO; ditto --norsrc --noextattr "$APP" "$TO"; rm -rf "$TO"/*DoNotShip(N) "$TO"/*BackUpThisFolder*(N); fi
mkdir -p "$IN/Voice"; cp -R "$ROOT/AI" "$ROOT/TTS" "$ROOT/Characters" "$IN/"
cp "$ROOT/README.md" "$ROOT/README.en.md" "$ROOT/LICENSE" "$ROOT/CHARACTERS.md" "$ROOT/THIRD_PARTY.md" "$ROOT/Tools/はじめに読んでください.txt" "$TO/"
cp -R "$ROOT/docs/images" "$ROOT"/docs/manual.*.md "$ROOT/docs/build.md" "$TO/docs/"; rm -f "$IN/Characters/README.md"
cp -R "$VO" "$IN/Voice/irodori-cpu"
for w in rinko nero iris; do cp "$CH/$w/model.vrm" "$CH/$w/voice.gguf" "$IN/Characters/$w/"; done
cp "$ROOT/settings.json" "$IN/"
# 声を作るアプリ。Macだけ(Windowsの部品は、声のファイルを作れない)
[ "$OS" = mac ] && "$ROOT/VoiceMaker/組み立てる.sh" "$CH" "$VO" "$TO/Irodoriの声.app"
if [ "$OS" = windows ]; then
  cp "$ROOT/Tools/windows/irodori.json" "$TO/TTS/irodori.json"
  echo "This irodori-cpu.exe was built for Mascotte from irodori-cpu v0.2.1 with changes (worker only, no AVX-512 / AVX-VNNI). See Tools/windows/irodori-cpu in the Mascotte repository." > "$TO/Voice/irodori-cpu/CHANGES.txt"
  python3 - "$TO/settings.json" <<'P'
import json, sys
j = json.load(open(sys.argv[1])); j.update(tts='voicevox', light=True); json.dump(j, open(sys.argv[1], 'w'), ensure_ascii=False, indent=2)
P
fi
# プログラムに残る、組み立てたパソコンのフォルダ名を消す。Macは中身が変わるので、署名し直す
find "$TO" -name Mascot.dll | while read -r f; do python3 - "$f" <<'P'
import sys
b = bytearray(open(sys.argv[1], 'rb').read()); i = b.find(b'RSDS'); e = b.find(b'\0', i + 24)
assert i > 0 and b.count(b'RSDS') == 1 and b[i + 24:e].endswith(b'Mascot.pdb')
b[i + 24:e] = b'Mascot.pdb'.ljust(e - i - 24, b'\0'); open(sys.argv[1], 'wb').write(b)
P
done
find "$TO" -name .DS_Store -delete
if [ "$OS" = mac ]; then codesign --force --preserve-metadata=identifier,entitlements,flags -s - "$TO/Mascotte.app"; codesign --verify --deep --strict "$TO/Mascotte.app"; fi
du -sh "$TO"
