$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$destination = Join-Path $PSScriptRoot 'bin\kokoro'
New-Item -ItemType Directory -Force -Path $destination | Out-Null
$packages = @(
    @{
        Tag = 'v1.13.8'
        File = 'sherpa-onnx-v1.13.8-win-x64-shared-MT-Release.tar.bz2'
        Hash = '6dffdc715a4465b989446a6105265d2cb345e7101591a17d35534b6758f6e8df'
        Ready = 'sherpa-onnx-v1.13.8-win-x64-shared-MT-Release\bin\sherpa-onnx-offline-tts.exe'
    },
    @{
        Tag = 'tts-models'
        File = 'kokoro-int8-multi-lang-v1_0.tar.bz2'
        Hash = '72c347230107ef8a31098ec4d468a605244beef5f1ed00db97efa13518800653'
        Ready = 'kokoro-int8-multi-lang-v1_0\voices.bin'
    }
)

foreach ($package in $packages) {
    if (Test-Path -LiteralPath (Join-Path $destination $package.Ready)) {
        continue
    }
    $archive = Join-Path $destination $package.File
    $url = 'https://github.com/k2-fsa/sherpa-onnx/releases/download/' + $package.Tag + '/' + $package.File
    if (!(Test-Path -LiteralPath $archive) -or (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $package.Hash) {
        & curl.exe --fail --location --silent --show-error --retry 2 --output $archive $url
        if ($LASTEXITCODE -ne 0) {
            throw "Could not download $($package.File)."
        }
    }
    if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $package.Hash) {
        throw "SHA-256 verification failed for $($package.File)."
    }
    & tar.exe -xf $archive -C $destination
    if ($LASTEXITCODE -ne 0) {
        throw "Could not extract $($package.File)."
    }
    Remove-Item -LiteralPath $archive
}

$engine = Join-Path $destination $packages[0].Ready
$model = Join-Path $destination 'kokoro-int8-multi-lang-v1_0'
$clips = Join-Path $model 'ultron-clips'
New-Item -ItemType Directory -Force -Path $clips | Out-Null
$lines = [ordered]@{
    'onyx-greeting.wav' = 'Ready when you are.'
    'onyx-reminder.wav' = 'Your reminder is due.'
}
foreach ($clip in $lines.GetEnumerator()) {
    $output = Join-Path $clips $clip.Key
    if (Test-Path -LiteralPath $output) {
        continue
    }
    $pending = $output + '.tmp.wav'
    $arguments = @(
        '--debug=0', '--provider=cpu', '--num-threads=2', '--sid=17', '--speed=0.92'
        "--kokoro-model=$model\model.int8.onnx"
        "--kokoro-voices=$model\voices.bin"
        "--kokoro-tokens=$model\tokens.txt"
        "--kokoro-data-dir=$model\espeak-ng-data"
        "--kokoro-lexicon=$model\lexicon-us-en.txt"
        "--output-filename=$pending"
        '--', $clip.Value
    )
    & $engine @arguments | Out-Null
    if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $pending)) {
        throw "Kokoro could not generate $($clip.Key)."
    }
    Move-Item -LiteralPath $pending -Destination $output
}
