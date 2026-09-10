$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'tests\screenshot-i18n.test.ps1')
if ($LASTEXITCODE -ne 0) { throw 'ZedSnap localization tests failed.' }
& (Join-Path $PSScriptRoot 'tests\screenshot-scroll.test.ps1') -NativeParking
if ($LASTEXITCODE -ne 0) { throw 'ZedSnap scrolling capture tests failed.' }
& (Join-Path $PSScriptRoot 'build.ps1')
if ($LASTEXITCODE -ne 0) { throw 'ZedSnap build failed.' }
$selfTest = Start-Process -FilePath (Join-Path $PSScriptRoot 'artifacts\runtime\zedsnap.exe') `
    -ArgumentList '--self-test' -Wait -PassThru -WindowStyle Hidden
if ($selfTest.ExitCode -ne 0) {
    throw "ZedSnap executable self-test failed with exit code $($selfTest.ExitCode)."
}
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$mosaicTests = Join-Path $PSScriptRoot 'artifacts\tests\MosaicTests.exe'
& $compiler /nologo /target:exe /platform:x86 /reference:System.Drawing.dll "/out:$mosaicTests" `
    (Join-Path $PSScriptRoot 'tests\MosaicTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Mosaic test compilation failed.' }
& $mosaicTests (Join-Path $PSScriptRoot 'artifacts\runtime\zedsnap.exe')
if ($LASTEXITCODE -ne 0) { throw 'Mosaic rendering tests failed.' }
Write-Host 'ZedSnap tests passed.'
