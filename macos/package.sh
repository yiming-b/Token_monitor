#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
version=$(cat VERSION)
[[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo "VERSION must contain major.minor.patch" >&2; exit 1; }
app="out/stage/Token Monitor.app"
bin="$app/Contents/MacOS/TokenMonitor"
res="$app/Contents/Resources"
pkg="out/TokenMonitor-$version-macos-universal.pkg"

build_package() {
mkdir -p "$res" "$(dirname "$bin")"
cp src/Assets/* "$res/"
sed "s/VERSION_NUMBER/$version/g" macos/Info.plist > "$app/Contents/Info.plist"
plutil -lint "$app/Contents/Info.plist"
cp src/Assets/monitor.png out/logo.png
mkdir -p out/Monitor.iconset
for size in 16 32 128 256 512; do
  sips -z "$size" "$size" out/logo.png --out "out/Monitor.iconset/icon_${size}x$size.png" >/dev/null
  sips -z "$((size*2))" "$((size*2))" out/logo.png --out "out/Monitor.iconset/icon_${size}x$size@2x.png" >/dev/null
done
iconutil -c icns out/Monitor.iconset -o "$res/Monitor.icns"
for arch in arm64 x86_64; do
  echo "Building $arch"
  xcrun --sdk macosx swiftc -parse-as-library -swift-version 5 -target "$arch-apple-macos13.0" -O -whole-module-optimization macos/*.swift -o "out/$arch"
done
lipo -create out/arm64 out/x86_64 -output "$bin"
codesign --force --sign - "$app"
codesign --verify --deep --strict "$app"
pkgbuild --analyze --root out/stage out/components.plist
plutil -replace 0.BundleIsRelocatable -bool NO out/components.plist
# Prepare executable scripts locally, including on checkouts made on Windows.
mkdir -p out/package-scripts
for script in preinstall postinstall; do
  /bin/sh -n "macos/installer/$script"
  /usr/bin/install -m 755 "macos/installer/$script" "out/package-scripts/$script"
done
pkgbuild --root out/stage --scripts out/package-scripts --component-plist out/components.plist --identifier com.yiming-b.TokenMonitor --version "$version" --install-location /Applications "$pkg"
}

case "${1:-}" in
  --build-only) build_package; exit 0 ;;
  --test-only) ;;
  "") build_package ;;
  *) echo "Usage: bash macos/package.sh [--build-only|--test-only]" >&2; exit 2 ;;
esac

tmp=$(mktemp -d)
pkgutil --expand-full "$pkg" "$tmp/check"
installed="$tmp/check/Payload/Token Monitor.app"
for script in preinstall postinstall; do
  test -x "$tmp/check/Scripts/$script"
  cmp "macos/installer/$script" "$tmp/check/Scripts/$script"
done
codesign --verify --deep --strict "$installed"
for key in CFBundleShortVersionString CFBundleVersion; do
  test "$(plutil -extract "$key" raw "$installed/Contents/Info.plist")" = "$version"
done
exe="$installed/Contents/MacOS/TokenMonitor"
lipo "$exe" -verify_arch arm64 x86_64
# Stop a blocked graphical test without waiting for the whole CI job timeout.
for test in --self-test --test-window; do
  echo "Testing $test"
  /usr/bin/perl -e 'alarm 45; exec @ARGV or die $!' "$exe" "$test"
done
mkdir -p "$tmp/profile"
echo '{"rate_limits":{"five_hour":{"used_percentage":17}},"ignored":"private"}' | "$exe" --claude-status "$tmp/profile"
grep -q five_hour "$tmp/profile/token-monitor.json"
! grep -q private "$tmp/profile/token-monitor.json"
shasum -a 256 "$pkg" | tee "$pkg.sha256"
