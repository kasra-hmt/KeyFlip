#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
app="$work/KeyFlip.app"
data="$app/Contents/Resources/data"
exe="$app/Contents/MacOS/KeyFlip"
mkdir -p "$data" "$app/Contents/MacOS" "$work/Icon.iconset" dist
cp Info.plist "$app/Contents/"
plutil -lint Info.plist
cp ../data/{fa,en,ATTRIBUTION}.txt ../linux/extra-{fa,en}.txt "$data/"
# Earlier updaters require an exact list of bundle members. Embed the shared
# TSV as data without adding files to the archive or interpreting Swift syntax.
{
    printf 'let writingRulesBase64 = "'
    base64 < ../data/writing.tsv | tr -d '\r\n'
    printf '"\n'
} > "$work/WritingRules.swift"
sources=(Core.swift Editing.swift "$work/WritingRules.swift" Writing.swift Model.swift WritingPanel.swift Update.swift App.swift main.swift)
opts=(-swift-version 5 -import-objc-header Bridge.h -framework AppKit -framework Carbon -framework ApplicationServices -framework ServiceManagement)
echo "Testing on $(uname -m) / $(sw_vers -productVersion)"
xcrun clang -fobjc-arc -DKEYFLIP_TESTS -c Bridge.m -o "$work/test.o"
xcrun swiftc "${opts[@]}" -D KEYFLIP_TESTS "${sources[@]}" CoreTests.swift UpdateTests.swift ModelTests.swift Integration.swift "$work/test.o" -o "$work/check"
"$work/check" "$data" ../tests/KeyFlip-Test-30.html
echo "Building app resources"
xcrun swift Icon.swift "$work/Icon.iconset"
iconutil -c icns "$work/Icon.iconset" -o "$app/Contents/Resources/KeyFlip.icns"
for cpu in arm64 x86_64; do
    target="$cpu-apple-macos13.0"
    echo "Compiling $target"
    xcrun clang -fobjc-arc -O2 -target "$target" -c Bridge.m -o "$work/$cpu.o"
    xcrun swiftc "${opts[@]}" -O -target "$target" "${sources[@]}" "$work/$cpu.o" -o "$work/KeyFlip-$cpu"
done
xcrun lipo -create "$work/KeyFlip-arm64" "$work/KeyFlip-x86_64" -output "$exe"
xcrun lipo "$exe" -verify_arch arm64 x86_64
xcrun lipo "$exe" -archs
echo "Checking universal application and ad hoc signature"
codesign --force --sign - --timestamp=none "$app"
codesign --verify --strict --verbose=2 "$app"
"$exe" --self-check
zipfile="$PWD/dist/KeyFlip-macOS-1.7.0.zip"
ditto -c -k --norsrc --keepParent "$app" "$zipfile"
ditto -x -k "$zipfile" "$work/unpacked"
echo "Verifying the extracted application"
codesign --verify --strict "$work/unpacked/KeyFlip.app"
"$work/unpacked/KeyFlip.app/Contents/MacOS/KeyFlip" --self-check
# Give the updater test the same parent bundle identifier as a running KeyFlip.
probe="$work/parent/KeyFlip.app"
mkdir -p "$probe/Contents/MacOS"
cp Info.plist "$probe/Contents/"
cp "$work/check" "$probe/Contents/MacOS/KeyFlip"
codesign --force --sign - --timestamp=none "$probe"
"$probe/Contents/MacOS/KeyFlip" --verify-update "$zipfile"
shasum -a 256 "$zipfile"
