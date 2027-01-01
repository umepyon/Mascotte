#!/bin/zsh
# 配るフォルダを作る。使い方: まとめる.sh mac|windows 組み立てたもの キャラクターのフォルダ irodori-cpuのフォルダ 出す先
#   組み立てたもの … mac は NuruboMascot.app、windows は NuruboMascot.exe のあるフォルダ
#   キャラクターのフォルダ … 中に rinko、nero、iris があり、それぞれ model.vrm と voice.gguf が入っているもの
# 会話の記録、鍵、声のデータは入れない
set -e; export LC_ALL=en_US.UTF-8
OS=$1; APP=${2:A}; CH=${3:A}; VO=${4:A}; TO=${5:A}; ROOT=${0:A:h:h}
[ -e "$TO" ] && { echo "もうある: $TO"; exit 1; }
mkdir -p "$TO/Voice" "$TO/docs"
if [ "$OS" = mac ]; then ditto --norsrc --noextattr "$APP" "$TO/NuruboMascot.app"
else ditto --norsrc --noextattr "$APP" "$TO"; rm -rf "$TO"/*DoNotShip(N) "$TO"/*BackUpThisFolder*(N); fi
cp -R "$ROOT/AI" "$ROOT/TTS" "$ROOT/Characters" "$ROOT/LICENSE" "$ROOT/CHARACTERS.md" "$ROOT/THIRD_PARTY.md" "$ROOT/Tools/はじめに読んでください.txt" "$TO/"
cp -R "$ROOT/docs/images" "$ROOT"/docs/manual.*.md "$TO/docs/"; rm -f "$TO/Characters/README.md"
cp -R "$VO" "$TO/Voice/irodori-cpu"
for w in rinko nero iris; do cp "$CH/$w/model.vrm" "$CH/$w/voice.gguf" "$TO/Characters/$w/"; done
cp "$ROOT/settings.json" "$TO/"
if [ "$OS" = windows ]; then
  cp "$ROOT/Tools/windows/irodori.json" "$TO/TTS/irodori.json"
  echo "This irodori-cpu.exe was built for NuruboMascot from irodori-cpu v0.2.1 with changes (worker only, no AVX-512 / AVX-VNNI). See Tools/windows/irodori-cpu in the NuruboMascot repository." > "$TO/Voice/irodori-cpu/CHANGES.txt"
  python3 - "$TO/settings.json" <<'P'
import json, sys
j = json.load(open(sys.argv[1])); j.update(tts='voicevox', light=True); json.dump(j, open(sys.argv[1], 'w'), ensure_ascii=False, indent=2)
P
fi
find "$TO" -name .DS_Store -delete; du -sh "$TO"
