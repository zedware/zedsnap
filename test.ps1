$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'tests\screenshot-i18n.test.ps1')
if ($LASTEXITCODE -ne 0) { throw 'ZedSnap localization tests failed.' }
& (Join-Path $PSScriptRoot 'tests\screenshot-scroll.test.ps1') -NativeParking
if ($LASTEXITCODE -ne 0) { throw 'ZedSnap scrolling capture tests failed.' }
& (Join-Path $PSScriptRoot 'build.ps1')
if ($LASTEXITCODE -ne 0) { throw 'ZedSnap build failed.' }
& (Join-Path $PSScriptRoot 'artifacts\runtime\zedsnap.exe') --self-test
if ($LASTEXITCODE -ne 0) { throw 'ZedSnap executable self-test failed.' }
Write-Host 'ZedSnap tests passed.'
