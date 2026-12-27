#!/bin/bash
set -euo pipefail
bash "$(dirname "$0")/build.sh"
cd "$(dirname "$0")"
app="$PWD/build/NaiWaPointer.app"
tests=$(mktemp -d "$PWD/build/.tests.XXXXXXXX")
trap 'rm -rf "$tests"' EXIT
xcrun swiftc -swift-version 5 Sources/Atlas.swift Sources/Motion.swift Tests/main.swift \
    -framework AVFoundation -framework ImageIO -o "$tests/Regression"
"$tests/Regression" "$app/Contents/Resources"
codesign --verify --strict --all-architectures "$app"
echo 'macOS 双架构构建、签名、资源与动作测试通过。'
