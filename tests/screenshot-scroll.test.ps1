param([switch]$Fixture, [switch]$DesktopFixture, [switch]$NativeParking)
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$sourceRoot = Join-Path $repoRoot 'src\ZedSnap'
$testRoot = Join-Path $repoRoot 'artifacts\tests\screenshot-scroll'
New-Item -ItemType Directory -Path $testRoot -Force | Out-Null
$output = Join-Path $testRoot 'ScrollCaptureTests.exe'
$entryPoint = 'ScrollCaptureTests'
$targetType = 'exe'
if ($Fixture) {
    $output = Join-Path $testRoot 'ScrollCaptureFixture.exe'
    $entryPoint = 'ScrollCaptureFixture'
    $targetType = 'winexe'
}
if ($DesktopFixture) {
    $output = Join-Path $testRoot 'ChromeScrollFixture.exe'
    $entryPoint = 'ChromeScrollFixture'
    $targetType = 'winexe'
}
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$frameworkGac = Join-Path $env:WINDIR 'Microsoft.NET\assembly\GAC_MSIL'
$uiaClient = Join-Path $frameworkGac 'UIAutomationClient\v4.0_4.0.0.0__31bf3856ad364e35\UIAutomationClient.dll'
$uiaTypes = Join-Path $frameworkGac 'UIAutomationTypes\v4.0_4.0.0.0__31bf3856ad364e35\UIAutomationTypes.dll'
$windowsBase = Join-Path $frameworkGac 'WindowsBase\v4.0_4.0.0.0__31bf3856ad364e35\WindowsBase.dll'
if (-not (Test-Path -LiteralPath $compiler)) { throw "C# compiler not found: $compiler" }
foreach ($assembly in @($uiaClient, $uiaTypes, $windowsBase)) {
    if (-not (Test-Path -LiteralPath $assembly)) { throw "Required .NET Framework assembly not found: $assembly" }
}
$resources = & (Join-Path $sourceRoot 'build-resources.ps1') `
    -IntermediateDirectory (Join-Path $testRoot 'resources') -OutputDirectory $testRoot `
    -AssemblyName ([IO.Path]::GetFileNameWithoutExtension($output)) -Compiler $compiler
& $compiler /nologo "/target:$targetType" /platform:x86 /optimize+ "/main:$entryPoint" /out:$output `
    /reference:System.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll `
    /reference:Microsoft.CSharp.dll `
    "/reference:$uiaClient" "/reference:$uiaTypes" "/reference:$windowsBase" `
    "/resource:$(Join-Path $sourceRoot 'Tray.ico'),ZedSnap.Tray.ico" `
    "/resource:$resources,ZedSnap.Resources.Strings.resources" (Join-Path $sourceRoot 'Strings.cs') `
    (Join-Path $sourceRoot 'AnnotationInputIndicator.cs') `
    (Join-Path $sourceRoot 'TrayWindow.cs') (Join-Path $sourceRoot 'ZedSnap.cs') `
    (Join-Path $sourceRoot 'ExcelSheetCapture.cs') (Join-Path $sourceRoot 'ExcelRangeCapture.cs') `
    (Join-Path $sourceRoot 'ScrollCapture.cs') (Join-Path $sourceRoot 'ScrollCaptureUi.cs') `
    (Join-Path $PSScriptRoot 'ScrollCaptureTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Scrolling capture test compilation failed.' }
if ($Fixture -or $DesktopFixture) { Write-Host "Built interactive fixture: $output"; return }
& $output
if ($LASTEXITCODE -ne 0) { throw 'Scrolling capture tests failed.' }
if ($NativeParking) {
    & $output --native-parking
    if ($LASTEXITCODE -ne 0) { throw 'Native scrollbar parking tests failed.' }
}
