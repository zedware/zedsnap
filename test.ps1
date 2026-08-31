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
Write-Host 'ZedSnap tests passed.'
