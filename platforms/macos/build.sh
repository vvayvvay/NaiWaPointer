#!/bin/bash
set -euo pipefail
if [[ $(uname -s) != Darwin ]]; then
    echo "请在 Mac 上运行此脚本。" >&2
    exit 1
fi
audio_dir=${NAIWAPOINTER_AUDIO_DIR:-"$(dirname "$0")/../../shared/audio"}
audio_dir=$(cd "$audio_dir" && pwd)
cd "$(dirname "$0")"

mkdir -p build
stage=$(mktemp -d "$PWD/build/.stage.XXXXXXXX")
app="$stage/NaiWaPointer.app"
resources="$app/Contents/Resources"
output="$PWD/build/NaiWaPointer.app"
cleanup() {
    if [[ -d "$stage/previous.app" && ! -e "$output" ]]; then
        mv "$stage/previous.app" "$output"
    fi
    rm -rf "$stage"
}
trap cleanup EXIT
mkdir -p "$app/Contents/MacOS" "$resources"
plutil -lint Info.plist
cp Info.plist "$app/Contents/"
cp ../../shared/poses.bin ../../LICENSE.md ../../NOTICE.md "$resources/"
for name in laugh-full.wav laugh-source.txt LICENCE; do
    if [[ ! -f "$audio_dir/$name" || ! -s "$audio_dir/$name" ]]; then
        echo "音频包中缺少有效的 $name 文件。" >&2
        exit 1
    fi
    cp "$audio_dir/$name" "$resources/"
done
if [[ -z "${NAIWAPOINTER_AUDIO_DIR:-}" ]]; then
    (cd "$resources" && shasum -a 256 -c "$audio_dir/laugh.sha256")
fi

sdk=$(xcrun --sdk macosx --show-sdk-path)
binary="$app/Contents/MacOS/NaiWaPointer"
for arch in arm64 x86_64; do
    xcrun swiftc -swift-version 5 -parse-as-library -O -module-name NaiWaPointer \
        -sdk "$sdk" -target "$arch-apple-macosx12.0" Sources/*.swift \
        -framework AppKit -framework AVFoundation -framework ImageIO -o "$stage/$arch"
done
xcrun lipo -create "$stage/arm64" "$stage/x86_64" -output "$binary"
xcrun lipo "$binary" -verify_arch arm64 x86_64

# NAI2 begins with the action count, then the first clip and its front-facing PNG.
atlas="$resources/poses.bin"
length=$(od -An -tu4 -j 16 -N 4 "$atlas" | tr -d '[:space:]')
[[ "$length" -gt 0 && "$length" -le 1048576 ]]
dd if="$atlas" of="$stage/frame.png" bs=1 skip=20 count="$length" 2>/dev/null
icons="$stage/NaiWaPointer.iconset"
mkdir "$icons"
sips -c 210 210 "$stage/frame.png" --out "$stage/icon.png" >/dev/null
for n in 16 32 128 256 512; do
    sips -z "$n" "$n" "$stage/icon.png" --out "$icons/icon_${n}x$n.png" >/dev/null
    sips -z "$((2*n))" "$((2*n))" "$stage/icon.png" --out "$icons/icon_${n}x$n@2x.png" >/dev/null
done
iconutil -c icns "$icons" -o "$resources/NaiWaPointer.icns"
codesign --force --sign - --timestamp=none "$app"
codesign --verify --strict --all-architectures "$app"
if [[ -e "$output" ]]; then mv "$output" "$stage/previous.app"; fi
mv "$app" "$output"
printf '已生成 %s\n' "$output"
