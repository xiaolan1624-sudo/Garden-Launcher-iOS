#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
MOD="$ROOT/ModGarden"
SDK="${1:?Usage: build_native_linux.sh <sdk_dir> [out_dir]}"
OUT="${2:-$ROOT/build-native}"
mkdir -p "$OUT"

CLANG="$(command -v clang-18 || command -v clang)"
LLD="$(command -v ld64.lld-18 || command -v ld64.lld)"
LLVM_NM="$(command -v llvm-nm-18 || command -v llvm-nm)"

echo "[build_native_linux] CLANG=$CLANG LLD=$LLD SDK=$SDK"

"$CLANG" -c "$MOD/Embedded.m" \
  -ObjC -fobjc-arc -O2 -g -fno-objc-constant-literals -fasynchronous-unwind-tables \
  -Wall -Wextra -Wunguarded-availability-new \
  -Wno-unused-parameter -Wno-nullability-completeness \
  -isysroot "$SDK" -iframework "$SDK/System/Library/Frameworks" \
  -I "$MOD" -I "$MOD/vendor" \
  -target arm64-apple-ios16.0 -miphoneos-version-min=16.0 \
  -o "$OUT/Embedded.o"

"$CLANG" -x c -c "$MOD/vendor/stb_vorbis.c" \
  -O2 -Wno-unused-function -Wno-unused-variable -Wno-sign-compare \
  -Wno-implicit-function-declaration -Wno-parentheses \
  -isysroot "$SDK" -target arm64-apple-ios16.0 -miphoneos-version-min=16.0 \
  -o "$OUT/stb_vorbis.o"

"$CLANG" -x c -c "$MOD/vendor/miniz.c" \
  -O2 -Wno-unused-function -Wno-unused-variable -Wno-sign-compare \
  -isysroot "$SDK" -target arm64-apple-ios16.0 -miphoneos-version-min=16.0 \
  -o "$OUT/miniz.o"

"$LLD" "$OUT/Embedded.o" "$OUT/miniz.o" "$OUT/stb_vorbis.o" \
  -dylib -arch arm64 -syslibroot "$SDK" \
  -F "$SDK/System/Library/Frameworks" -L "$SDK/usr/lib" \
  -install_name "@rpath/SDVModGarden.framework/SDVModGarden" \
  -fixup_chains -headerpad 0x800 \
  -framework Foundation -framework CoreFoundation -lobjc \
  -framework CoreGraphics -framework UIKit -framework QuartzCore \
  -framework AVFoundation -framework PhotosUI -framework GameController \
  -framework UniformTypeIdentifiers -weak_framework CoreHaptics \
  -larchive.2 -lSystem -platform_version ios 16.0 16.5 \
  -o "$OUT/SDVModGarden"

file "$OUT/SDVModGarden"
sha256sum "$OUT/SDVModGarden"
echo "Exported symbols: $("$LLVM_NM" --defined-only --extern-only --just-symbol-name "$OUT/SDVModGarden" | sort -u | wc -l)"
