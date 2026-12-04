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
$selectionTests = Join-Path $PSScriptRoot 'artifacts\tests\SelectionResizeTests.exe'
& $compiler /nologo /target:exe /platform:x86 /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "/out:$selectionTests" `
    (Join-Path $PSScriptRoot 'tests\SelectionResizeTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Selection resize test compilation failed.' }
& $selectionTests (Join-Path $PSScriptRoot 'artifacts\runtime\zedsnap.exe')
if ($LASTEXITCODE -ne 0) { throw 'Selection resize tests failed.' }
$interactionTests = Join-Path $PSScriptRoot 'artifacts\tests\SelectionInteractionTests.exe'
& $compiler /nologo /target:exe /platform:x86 /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "/out:$interactionTests" (Join-Path $PSScriptRoot 'tests\SelectionInteractionTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Selection interaction test compilation failed.' }
& $interactionTests (Join-Path $PSScriptRoot 'artifacts\runtime\zedsnap.exe')
if ($LASTEXITCODE -ne 0) { throw 'Selection interaction tests failed.' }
$imeTests = Join-Path $PSScriptRoot 'artifacts\tests\AnnotationImeTests.exe'
& $compiler /nologo /target:exe /platform:x86 /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "/out:$imeTests" `
    (Join-Path $PSScriptRoot 'tests\AnnotationImeTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Annotation IME test compilation failed.' }
& $imeTests (Join-Path $PSScriptRoot 'artifacts\runtime\zedsnap.exe')
if ($LASTEXITCODE -ne 0) { throw 'Annotation IME tests failed.' }
$mosaicTests = Join-Path $PSScriptRoot 'artifacts\tests\MosaicTests.exe'
& $compiler /nologo /target:exe /platform:x86 /reference:System.Drawing.dll "/out:$mosaicTests" `
    (Join-Path $PSScriptRoot 'tests\MosaicTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Mosaic test compilation failed.' }
& $mosaicTests (Join-Path $PSScriptRoot 'artifacts\runtime\zedsnap.exe')
if ($LASTEXITCODE -ne 0) { throw 'Mosaic rendering tests failed.' }
$pinTests = Join-Path $PSScriptRoot 'artifacts\tests\PinTests.exe'
& $compiler /nologo /target:exe /platform:x86 /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "/out:$pinTests" `
    (Join-Path $PSScriptRoot 'tests\PinTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Pin test compilation failed.' }
& $pinTests (Join-Path $PSScriptRoot 'artifacts\runtime\zedsnap.exe')
if ($LASTEXITCODE -ne 0) { throw 'Pin window tests failed.' }
$pinProcessTests = Join-Path $PSScriptRoot 'artifacts\tests\PinProcessTests.exe'
& $compiler /nologo /target:exe /platform:x86 /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "/out:$pinProcessTests" `
    (Join-Path $PSScriptRoot 'tests\PinProcessTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Pin process test compilation failed.' }
& $pinProcessTests (Join-Path $PSScriptRoot 'artifacts\runtime\zedsnap.exe')
if ($LASTEXITCODE -ne 0) { throw 'Pin process tests failed.' }
Write-Host 'ZedSnap tests passed.'
