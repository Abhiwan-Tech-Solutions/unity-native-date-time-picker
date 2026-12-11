#!/usr/bin/env bash
# Builds a universal NDTP.bundle + its Unity .meta. Needs a Mac with Xcode command line tools.
# Usage: ./build_macos.sh [output_dir]   (default: ../../Plugins/macOS)
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
OUT="${1:-$HERE/../../Plugins/macOS}"
mkdir -p "$OUT"
clang++ -x objective-c++ -fobjc-arc -bundle \
  -arch arm64 -arch x86_64 -mmacosx-version-min=11.0 \
  -framework Cocoa -o "$OUT/NDTP.bundle" "$HERE/NDTP.mm"
codesign -s - -f "$OUT/NDTP.bundle" || true
cat > "$OUT/NDTP.bundle.meta" <<'META'
fileFormatVersion: 2
guid: be068c9cb703043bfd6130b63e0dbb41
PluginImporter:
  externalObjects: {}
  serializedVersion: 2
  iconMap: {}
  executionOrder: {}
  defineConstraints: []
  isPreloaded: 0
  isOverridable: 1
  isExplicitlyReferenced: 0
  validateReferences: 1
  platformData:
  - first:
      Any: 
    second:
      enabled: 0
      settings: {}
  - first:
      Editor: Editor
    second:
      enabled: 1
      settings:
        CPU: AnyCPU
        DefaultValueInitialized: true
        OS: OSX
  - first:
      Standalone: OSXUniversal
    second:
      enabled: 1
      settings:
        CPU: AnyCPU
  userData: 
  assetBundleName: 
  assetBundleVariant: 
META
echo "Built $OUT/NDTP.bundle"
