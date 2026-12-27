#!/bin/bash
set -euo pipefail
if [[ $(uname -s) != Darwin ]]; then
    echo "请在 Mac 上运行此脚本。" >&2
    exit 1
fi
audio_dir=${NAIWAPOINTER_AUDIO_DIR:-"$(dirname "$0")/../../shared/audio"}
audio_dir=$(cd "$audio_dir" && pwd)
cd "$(dirname "$0")"
app="$PWD/build/NaiWaPointer.app"
if [[ ! -d "$app" ]]; then
    echo "请先运行 bash platforms/macos/test.sh。" >&2
    exit 1
fi

# Keep the tested bundle intact, including any Developer ID signature and ticket.
stage=$(mktemp -d "$PWD/build/.package.XXXXXXXX")
trap 'rm -rf "$stage"' EXIT
archive=NaiWaPointer-macOS-universal.zip
ditto -c -k --sequesterRsrc --keepParent "$app" "$stage/$archive"
ditto -x -k "$stage/$archive" "$stage/unpacked"
unpacked="$stage/unpacked/NaiWaPointer.app"
binary="$unpacked/Contents/MacOS/NaiWaPointer"
[[ -x "$binary" ]]
for name in LICENSE.md NOTICE.md; do
    cmp "../../$name" "$unpacked/Contents/Resources/$name"
done
for name in laugh-full.wav laugh-source.txt LICENCE; do
    cmp "$audio_dir/$name" "$unpacked/Contents/Resources/$name"
done
xcrun lipo "$binary" -verify_arch arm64 x86_64
codesign --verify --strict --all-architectures "$unpacked"
mv "$stage/$archive" "build/$archive"
printf '已生成 %s\n' "$PWD/build/$archive"
