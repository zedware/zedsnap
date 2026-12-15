param(
    [Parameter(Mandatory = $true)][string]$IntermediateDirectory
)
$ErrorActionPreference = 'Stop'
# Run with Windows PowerShell/.NET Framework, as build.ps1 already documents.
# Use Microsoft's resource reader/writer so offline builds need no SDK resgen/al.
Add-Type -AssemblyName System.Windows.Forms
$intermediate = [IO.Path]::GetFullPath($IntermediateDirectory)
New-Item -ItemType Directory -Path $intermediate -Force | Out-Null
$baseName = 'ZedSnap.Resources.Strings'
$sourceRoot = Join-Path $PSScriptRoot 'Resources'
foreach ($requiredSource in @('Strings.resx', 'Strings.zh.resx', 'Strings.zh-Hant.resx', 'Strings.ja.resx')) {
    if (-not (Test-Path -LiteralPath (Join-Path $sourceRoot $requiredSource) -PathType Leaf)) {
        throw "Required UI resource source is missing: $requiredSource"
    }
}
$neutralPath = Join-Path $intermediate "$baseName.resources"
$resourceArgs = @()
foreach ($source in Get-ChildItem -LiteralPath $sourceRoot -Filter 'Strings*.resx' -File | Sort-Object Name) {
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
    $resourceArgs += "/resource:$resourcePath,$resourceName"
}
if (-not (Test-Path -LiteralPath $neutralPath -PathType Leaf)) { throw 'Neutral English resources are missing.' }
Write-Output $resourceArgs
