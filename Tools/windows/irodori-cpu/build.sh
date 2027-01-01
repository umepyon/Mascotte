#!/bin/bash
# Windows(MSYS2 の CLANG64)で、irodori-cpu の公式ソース v0.2.1 から worker を組み立てる。使い方: build.sh ソースのフォルダ 出す先.exe
# AVX2 のある CPU と、ない CPU(とても遅い)用。AVX-512 と AVX-VNNI の分は入れない。入れると、それがない CPU で止まるおそれがある
set -e
HERE=$(cd "$(dirname "$0")" && pwd); cd "$1"; OUT=$2; O=$(mktemp -d)
python - <<'P'
import re
p = 'src/kernels/dispatch.cpp'; s = open(p, encoding='utf8').read()
for n in ('avx512', 'avx512-vnni', 'avx512-skx', 'avx-vnni'):
    s, k = re.subn(r'\n        \{"%s", \w+, \w+\},' % n, '', s); assert k == 1, n
open(p, 'w', encoding='utf8', newline='\n').write(s)
P
F="-std=c++17 -O3 -DNDEBUG -D_USE_MATH_DEFINES -D_FILE_OFFSET_BITS=64 -Wno-unused-function -I$HERE -Isrc -Itools"
LIST=$(sed -n '/^add_library(irodori STATIC/,/^)/p' CMakeLists.txt | grep -o 'src/[^ ]*\.cpp')
A2=$(ls src/kernels/avx2*.cpp)
{ for f in $LIST tools/serve.cpp tools/worker.cpp $HERE/main.cpp; do echo "$f||"; done; for f in $A2 $HERE/no-vnni.cpp; do echo "$f|-mavx2 -mfma -mf16c -ffp-contract=off|"; done; } > $O/list
export F O; one() { IFS='|' read -r f x _ <<< "$1"; clang++ $F $x -c "$f" -o "$O/$(echo "$f" | tr '/:' '__').o" || { echo "だめ: $f"; exit 255; }; }; export -f one
xargs -a $O/list -d '\n' -P "$(nproc)" -I{} bash -c 'one "{}"'
clang++ -static -O3 $O/*.o -lshell32 -o "$OUT"; strip "$OUT"; ls -la "$OUT"
