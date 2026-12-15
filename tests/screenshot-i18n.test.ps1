$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$sourceRoot = Join-Path $repoRoot 'src\ZedSnap'
$testRoot = Join-Path $repoRoot 'artifacts\tests\screenshot-i18n'
New-Item -ItemType Directory -Path $testRoot -Force | Out-Null
# Validate source parity and placeholders before ResourceReader can hide duplicate keys.
$maps = @()
foreach ($name in @('Strings.resx', 'Strings.zh.resx', 'Strings.zh-Hant.resx', 'Strings.ja.resx')) {
    [xml]$document = [IO.File]::ReadAllText((Join-Path $sourceRoot "Resources\$name"))
    $map = @{}
    foreach ($node in $document.root.data) {
        $key = [string]$node.name
        if ($map.ContainsKey($key)) { throw "Duplicate key in ${name}: $key" }
        $map[$key] = [string]$node.value
    }
    $maps += $map
}
foreach ($translation in $maps[1..($maps.Count - 1)]) {
    if (Compare-Object @($maps[0].Keys) @($translation.Keys)) { throw 'Translated resource keys differ from English.' }
    foreach ($key in $maps[0].Keys) {
        $english = @([regex]::Matches($maps[0][$key], '\{\d+(?:[^}]*)\}') | ForEach-Object Value)
        $localized = @([regex]::Matches($translation[$key], '\{\d+(?:[^}]*)\}') | ForEach-Object Value)
        if (($english -join '|') -ne ($localized -join '|')) { throw "Format placeholders differ: $key" }
    }
}
foreach ($file in Get-ChildItem -LiteralPath $sourceRoot -Filter '*.cs' -File) {
    $code = [IO.File]::ReadAllText($file.FullName)
    foreach ($match in [regex]::Matches($code, 'Strings\.(?:Get|Format|Error)\("([^"]+)"')) {
        if (-not $maps[0].ContainsKey($match.Groups[1].Value)) { throw "Missing UI resource: $($match.Value)" }
    }
}
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$resourceArgs = & (Join-Path $sourceRoot 'build-resources.ps1') `
    -IntermediateDirectory (Join-Path $testRoot 'resources')
$output = Join-Path $testRoot 'ScreenshotLocalizationTests.exe'
& $compiler /nologo /target:exe /platform:x86 /optimize+ /out:$output `
    @resourceArgs `
    (Join-Path $sourceRoot 'Strings.cs') (Join-Path $PSScriptRoot 'ScreenshotLocalizationTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Localization test compilation failed.' }
& $output
if ($LASTEXITCODE -ne 0) { throw 'Localization tests failed.' }
# Fresh directory: verify the standalone exe carries all embedded translations with no sidecar files.
$standaloneDirectory = Join-Path $testRoot ('standalone-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $standaloneDirectory | Out-Null
$standaloneProgram = Join-Path $standaloneDirectory 'ScreenshotLocalizationTests.exe'
Copy-Item -LiteralPath $output -Destination $standaloneProgram
& $standaloneProgram --standalone
if ($LASTEXITCODE -ne 0) { throw 'Standalone embedded localization test failed.' }
