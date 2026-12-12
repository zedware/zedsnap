$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
& (Join-Path $root 'build.ps1')
$target = 'i686-pc-windows-msvc'
$targetDir = Join-Path $root 'artifacts\core'
& cargo build --locked --offline --manifest-path (Join-Path $root 'core\Cargo.toml') --target $target --target-dir $targetDir
if ($LASTEXITCODE -ne 0) { throw 'Rust x86 build failed.' }

# Keep the test executable next to its DLL and outside the packaged runtime.
$test = Join-Path $targetDir "$target\debug\MosaicBridge.exe"
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
& $compiler /nologo /platform:x86 /reference:System.Drawing.dll "/out:$test" (Join-Path $PSScriptRoot 'MosaicBridge.cs')
if ($LASTEXITCODE -ne 0) { throw 'Bridge compilation failed.' }
& $test (Join-Path $root 'artifacts\runtime\zedsnap.exe')
if ($LASTEXITCODE -ne 0) { throw 'Mosaic comparison failed.' }
