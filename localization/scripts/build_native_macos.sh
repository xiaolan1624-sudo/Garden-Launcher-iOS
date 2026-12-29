#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
MOD="$ROOT/ModGarden"
OUT="${1:-$ROOT/build-native}"
mkdir -p "$OUT"

CLANG="$(xcrun --sdk iphoneos --find clang)"
SDK="$(xcrun --sdk iphoneos --show-sdk-path)"

echo "[build_native_macos] SDK=$SDK"

"$CLANG" -c "$MOD/Embedded.m" \
  -arch arm64 -ObjC -fobjc-arc -O2 -g -fno-objc-constant-literals -fasynchronous-unwind-tables \
  -Wall -Wextra -Wunguarded-availability-new \
  -Wno-unused-parameter -Wno-nullability-completeness \
  -isysroot "$SDK" -iframework "$SDK/System/Library/Frameworks" \
  -I "$MOD" -I "$MOD/vendor" \
  -miphoneos-version-min=16.0 \
  -o "$OUT/Embedded.o"

"$CLANG" -x c -c "$MOD/vendor/stb_vorbis.c" \
  -arch arm64 -O2 -miphoneos-version-min=16.0 \
  -Wno-unused-function -Wno-unused-variable -Wno-sign-compare \
  -Wno-implicit-function-declaration -Wno-parentheses \
  -isysroot "$SDK" \
  -o "$OUT/stb_vorbis.o"

"$CLANG" -x c -c "$MOD/vendor/miniz.c" \
  -arch arm64 -O2 -miphoneos-version-min=16.0 \
  -Wno-unused-function -Wno-unused-variable -Wno-sign-compare \
  -isysroot "$SDK" \
  -o "$OUT/miniz.o"

"$CLANG" "$OUT/Embedded.o" "$OUT/miniz.o" "$OUT/stb_vorbis.o" \
  -dynamiclib -arch arm64 -isysroot "$SDK" \
  -miphoneos-version-min=16.0 \
  -install_name "@rpath/SDVModGarden.framework/SDVModGarden" \
  -Wl,-fixup_chains -Wl,-headerpad,0x800 \
  -framework Foundation -framework CoreFoundation -lobjc \
  -framework CoreGraphics -framework UIKit -framework QuartzCore \
  -framework AVFoundation -framework PhotosUI -framework GameController \
  -framework UniformTypeIdentifiers -weak_framework CoreHaptics \
  -larchive.2 \
  -o "$OUT/SDVModGarden"

file "$OUT/SDVModGarden"
otool -L "$OUT/SDVModGarden"
echo "Exported symbols: $(nm -gU "$OUT/SDVModGarden" | wc -l)"
shasum -a 256 "$OUT/SDVModGarden"
