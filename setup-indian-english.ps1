$ErrorActionPreference = 'Stop'
$destination = Join-Path $PSScriptRoot 'bin\speech'
New-Item -ItemType Directory -Force -Path $destination | Out-Null

$packages = @(
    @{
        Name = 'vosk-win64-0.3.45.zip'
        Url = 'https://github.com/alphacep/vosk-api/releases/download/v0.3.45/vosk-win64-0.3.45.zip'
        Hash = 'F1DCC9CCA460630F81EA8F71794F69C80BED6556D2A4E6237B5785E1D2DFF34B'
        Ready = 'vosk-win64-0.3.45\libvosk.dll'
    },
    @{
        Name = 'vosk-model-small-en-in-0.4.zip'
        Url = 'https://alphacephei.com/vosk/models/vosk-model-small-en-in-0.4.zip'
        Hash = '20663DCAC4D5CB783A579C54D98339344A688E4EC6E1B4A4B059FD1235454CC7'
        Ready = 'vosk-model-small-en-in-0.4\am\final.mdl'
    }
)

foreach ($package in $packages) {
    if (Test-Path -LiteralPath (Join-Path $destination $package.Ready)) {
        continue
    }
    $archive = Join-Path $destination $package.Name
    if (!(Test-Path -LiteralPath $archive) -or (Get-FileHash -LiteralPath $archive).Hash -ne $package.Hash) {
        & curl.exe --fail --location --silent --show-error --retry 2 --output $archive $package.Url
        if ($LASTEXITCODE -ne 0) {
            throw "Could not download $($package.Name)."
        }
    }
    if ((Get-FileHash -LiteralPath $archive).Hash -ne $package.Hash) {
        throw "SHA-256 verification failed for $($package.Name)."
    }
    & tar.exe -xf $archive -C $destination
    if ($LASTEXITCODE -ne 0) {
        throw "Could not extract $($package.Name)."
    }
    Remove-Item -LiteralPath $archive
}
