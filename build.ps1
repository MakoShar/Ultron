param(
    [ValidatePattern('^[a-zA-Z0-9_-]+\.exe$')]
    [string]$OutputName
)

$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    throw 'The Windows .NET Framework 4.x compiler was not found.'
}

$outputDirectory = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Force -Path $outputDirectory | Out-Null
$versioned = !$OutputName
$fileName = $OutputName
if ($versioned) {
    $archive = Join-Path $outputDirectory 'archive'
    New-Item -ItemType Directory -Force -Path $archive | Out-Null
    $versionPattern = '^Ultron V0\.00\.(\d{2})\.exe$'
    $currentReleases = @(Get-ChildItem -LiteralPath $outputDirectory -Filter '*.exe' -File |
        Where-Object { $_.Name -match $versionPattern })
    $highest = 0
    foreach ($release in $currentReleases + @(Get-ChildItem -LiteralPath $archive -Filter '*.exe' -File)) {
        if ($release.Name -match $versionPattern) {
            $highest = [Math]::Max($highest, [int]$Matches[1])
        }
    }
    if ($highest -ge 99) {
        throw 'Ultron V0.00.99 is the last build in the V0.00.xx series.'
    }
    $fileName = 'Ultron V0.00.{0:D2}.exe' -f ($highest + 1)
}
$output = Join-Path $outputDirectory $fileName
$sources = (Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs').FullName
$framework = Split-Path -Parent $compiler
$metadata = Join-Path $env:WINDIR 'System32\WinMetadata'
$references = @(
    '/reference:System.Drawing.dll'
    '/reference:System.Windows.Forms.dll'
    '/reference:System.Web.Extensions.dll'
    "/reference:$framework\WPF\System.Speech.dll"
    "/reference:$framework\System.Runtime.dll"
)
$references += 'Windows.Foundation', 'Windows.Graphics', 'Windows.Media', 'Windows.Storage' | ForEach-Object {
    "/reference:$metadata\$_.winmd"
}
$staging = Join-Path $outputDirectory ('.build-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $staging | Out-Null
$candidate = Join-Path $staging $fileName
try {
    & $compiler /nologo /warnaserror+ /optimize+ /target:winexe /platform:x64 "/out:$candidate" $references $sources
    if ($LASTEXITCODE -ne 0) {
        throw "Compilation failed with exit code $LASTEXITCODE."
    }

    if ($versioned) {
        [IO.File]::Move($candidate, $output)
        foreach ($release in $currentReleases) {
            [IO.File]::Move($release.FullName, (Join-Path $archive $release.Name))
        }
    } else {
        Move-Item -LiteralPath $candidate -Destination $output -Force
    }
} finally {
    if (Test-Path -LiteralPath $candidate) {
        Remove-Item -LiteralPath $candidate
    }
    Remove-Item -LiteralPath $staging
}
Write-Output $output
