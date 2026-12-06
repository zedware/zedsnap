[CmdletBinding()]
param(
    [string]$OutputDirectory,
    [string]$AssemblyName = 'zedsnap'
)
$ErrorActionPreference = 'Stop'

if (-not $OutputDirectory) {
    $OutputDirectory = Join-Path $PSScriptRoot 'artifacts\runtime'
}

$sourceRoot = Join-Path $PSScriptRoot 'src\ZedSnap'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$frameworkGac = Join-Path $env:WINDIR 'Microsoft.NET\assembly\GAC_MSIL'
$uiaClient = Join-Path $frameworkGac 'UIAutomationClient\v4.0_4.0.0.0__31bf3856ad364e35\UIAutomationClient.dll'
$uiaTypes = Join-Path $frameworkGac 'UIAutomationTypes\v4.0_4.0.0.0__31bf3856ad364e35\UIAutomationTypes.dll'
$windowsBase = Join-Path $frameworkGac 'WindowsBase\v4.0_4.0.0.0__31bf3856ad364e35\WindowsBase.dll'

if ($AssemblyName -notmatch '^[A-Za-z0-9._-]+$') {
    throw "Invalid assembly name: $AssemblyName"
}
if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw "C# compiler not found: $compiler"
}
foreach ($assembly in @($uiaClient, $uiaTypes, $windowsBase)) {
    if (-not (Test-Path -LiteralPath $assembly -PathType Leaf)) {
        throw "Required .NET Framework assembly not found: $assembly"
    }
}

$outputRoot = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $outputRoot -Force | Out-Null
$output = Join-Path $outputRoot "$AssemblyName.exe"
$resources = & (Join-Path $sourceRoot 'build-resources.ps1') `
    -IntermediateDirectory (Join-Path $PSScriptRoot 'artifacts\obj\resources') `
    -OutputDirectory $outputRoot -AssemblyName $AssemblyName -Compiler $compiler

& $compiler /nologo /target:winexe "/win32icon:$(Join-Path $sourceRoot 'Tray.ico')" /platform:x86 /optimize+ `
    "/win32manifest:$(Join-Path $sourceRoot 'ZedSnap.manifest')" `
    /reference:System.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll `
    /reference:Microsoft.CSharp.dll `
    "/reference:$uiaClient" "/reference:$uiaTypes" "/reference:$windowsBase" `
    "/resource:$(Join-Path $sourceRoot 'Tray.ico'),ZedSnap.Tray.ico" `
    "/resource:$resources,ZedSnap.Resources.Strings.resources" `
    "/out:$output" `
    (Join-Path $sourceRoot 'AnnotationInputIndicator.cs') `
    (Join-Path $sourceRoot 'TrayWindow.cs') (Join-Path $sourceRoot 'ZedSnap.cs') `
    (Join-Path $sourceRoot 'ScrollCapture.cs') `
    (Join-Path $sourceRoot 'ScrollCaptureUi.cs') `
    (Join-Path $sourceRoot 'ExcelSheetCapture.cs') (Join-Path $sourceRoot 'ExcelRangeCapture.cs') `
    (Join-Path $sourceRoot 'Strings.cs')
if ($LASTEXITCODE -ne 0) {
    throw "ZedSnap compilation failed with exit code $LASTEXITCODE"
}

Copy-Item -LiteralPath (Join-Path $sourceRoot 'ZedSnap.exe.config') `
    -Destination "$output.config" -Force
Write-Host "Built $output"
