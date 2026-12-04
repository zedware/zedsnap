param(
    [Parameter(Mandatory = $true)][string]$IntermediateDirectory,
    [Parameter(Mandatory = $true)][string]$OutputDirectory,
    [Parameter(Mandatory = $true)][string]$AssemblyName,
    [string]$Compiler = (Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe')
)
$ErrorActionPreference = 'Stop'
# Run with Windows PowerShell/.NET Framework, as build.ps1 already documents.
# Use Microsoft's resource reader/writer so offline builds need no SDK resgen/al.
Add-Type -AssemblyName System.Windows.Forms
$intermediate = [IO.Path]::GetFullPath($IntermediateDirectory)
$outputRoot = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $intermediate -Force | Out-Null
$baseName = 'ZedSnap.Resources.Strings'
$sourceRoot = Join-Path $PSScriptRoot 'Resources'
foreach ($requiredSource in @('Strings.resx', 'Strings.zh.resx', 'Strings.zh-Hant.resx', 'Strings.ja.resx')) {
    if (-not (Test-Path -LiteralPath (Join-Path $sourceRoot $requiredSource) -PathType Leaf)) {
        throw "Required UI resource source is missing: $requiredSource"
    }
}
$neutralPath = Join-Path $intermediate "$baseName.resources"
foreach ($source in Get-ChildItem -LiteralPath $sourceRoot -Filter 'Strings*.resx' -File) {
    $cultureName = $source.BaseName.Substring('Strings'.Length).TrimStart('.')
    if ($cultureName) {
        $cultureName = [Globalization.CultureInfo]::GetCultureInfo($cultureName).Name
        $resourceName = "$baseName.$cultureName.resources"
    } else {
        $resourceName = "$baseName.resources"
    }
    $resourcePath = Join-Path $intermediate $resourceName
    $reader = New-Object System.Resources.ResXResourceReader($source.FullName)
    $writer = New-Object System.Resources.ResourceWriter($resourcePath)
    try {
        foreach ($entry in $reader.GetEnumerator()) {
            if ($entry.Value -isnot [string]) { throw "Only string resources are supported: $($entry.Key)" }
            $writer.AddResource([string]$entry.Key, [string]$entry.Value)
        }
        $writer.Generate()
    } finally {
        $writer.Dispose()
        $reader.Dispose()
    }
    if ($cultureName) {
        $cultureDirectory = Join-Path $outputRoot $cultureName
        New-Item -ItemType Directory -Path $cultureDirectory -Force | Out-Null
        # Generated build metadata, not shipped source. Both assemblies use the
        # compiler's default 0.0.0.0 version, required for satellite resolution.
        $metadataPath = Join-Path $intermediate "Satellite.$cultureName.g.cs"
        [IO.File]::WriteAllText($metadataPath,
            "[assembly: System.Reflection.AssemblyCulture(`"$cultureName`")]`r`n[assembly: System.Reflection.AssemblyVersion(`"0.0.0.0`")]`r`n")
        $satellitePath = Join-Path $cultureDirectory "$AssemblyName.resources.dll"
        & $Compiler /nologo /target:library /platform:anycpu /optimize+ `
            "/out:$satellitePath" "/resource:$resourcePath,$resourceName" $metadataPath | Out-Host
        if ($LASTEXITCODE -ne 0) { throw "Satellite resource compilation failed: $cultureName" }
    }
}
if (-not (Test-Path -LiteralPath $neutralPath -PathType Leaf)) { throw 'Neutral English resources are missing.' }
Write-Output $neutralPath
