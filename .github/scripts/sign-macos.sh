#!/bin/bash
# Run on an ephemeral macOS runner, after regression tests and before packaging.
set -euo pipefail
: "${MACOS_P12_BASE64:?}" "${MACOS_P12_PASSWORD:?}" "${APPLE_ID:?}"
: "${APPLE_TEAM_ID:?}" "${APPLE_APP_PASSWORD:?}" "${RUNNER_TEMP:?}"

cd "$(dirname "$0")/../.."
app="$PWD/platforms/macos/build/NaiWaPointer.app"
work=$(mktemp -d "$RUNNER_TEMP/naiwapointer.XXXXXXXX")
keychain="$work/signing.keychain-db"
cleanup() {
    security delete-keychain "$keychain" 2>/dev/null || true
    rm -rf "$work"
}
trap cleanup EXIT
password=$(openssl rand -hex 32)
printf '%s' "$MACOS_P12_BASE64" | base64 -D > "$work/certificate.p12"
security create-keychain -p "$password" "$keychain"
security unlock-keychain -p "$password" "$keychain"
security import "$work/certificate.p12" -P "$MACOS_P12_PASSWORD" -k "$keychain" -T /usr/bin/codesign
security set-key-partition-list -S apple-tool:,apple: -s -k "$password" "$keychain" >/dev/null
identity=$(security find-identity -v -p codesigning "$keychain" |
    awk -v team="($APPLE_TEAM_ID)" '/"Developer ID Application:/ && index($0, team) {print $2}')
if [[ ! "$identity" =~ ^[A-Fa-f0-9]{40}$ ]]; then
    echo "Expected one Developer ID Application identity for this team." >&2
    exit 1
fi
codesign --force --options runtime --timestamp --keychain "$keychain" --sign "$identity" "$app"
codesign --verify --strict --all-architectures "$app"
ditto -c -k --keepParent "$app" "$work/submit.zip"
xcrun notarytool submit "$work/submit.zip" --wait --output-format plist \
    --apple-id "$APPLE_ID" --team-id "$APPLE_TEAM_ID" --password "$APPLE_APP_PASSWORD" > "$work/result.plist"
plutil -p "$work/result.plist"
[[ $(plutil -extract status raw -o - "$work/result.plist") == Accepted ]]
xcrun stapler staple "$app"
xcrun stapler validate "$app"
spctl --assess --type execute --verbose "$app"
