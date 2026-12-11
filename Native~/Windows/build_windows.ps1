# Builds NDTP.dll (x64) + its Unity .meta. Needs Visual Studio Build Tools and CMake.
# Usage: ./build_windows.ps1 [output_dir]   (default: ../../Plugins/Windows/x86_64)
param([string]$Out = "")
$ErrorActionPreference = "Stop"
if (-not $Out) { $Out = Join-Path $PSScriptRoot "../../Plugins/Windows/x86_64" }
$build = Join-Path $PSScriptRoot "build"
cmake -S $PSScriptRoot -B $build -A x64
if ($LASTEXITCODE -ne 0) { throw "cmake configure failed" }
cmake --build $build --config Release
if ($LASTEXITCODE -ne 0) { throw "cmake build failed" }
New-Item -ItemType Directory -Force $Out | Out-Null
Copy-Item (Join-Path $build "Release/NDTP.dll") (Join-Path $Out "NDTP.dll") -Force

$meta = @'
fileFormatVersion: 2
guid: 14c4ab70bd009ee03264841c17632bcd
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
        CPU: x86_64
        DefaultValueInitialized: true
        OS: Windows
  - first:
      Standalone: Win64
    second:
      enabled: 1
      settings:
        CPU: x86_64
  userData: 
  assetBundleName: 
  assetBundleVariant: 
'@
[System.IO.File]::WriteAllText((Join-Path $Out "NDTP.dll.meta"), ($meta -replace "`r`n", "`n"))
Write-Host "Built $Out/NDTP.dll"
