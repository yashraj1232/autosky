$ErrorActionPreference = 'Stop'

$vswhere = 'C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild = $null
if (Test-Path -LiteralPath $vswhere) {
    $matches = & $vswhere -latest -products '*' -find 'MSBuild\**\Bin\MSBuild.exe'
    $msbuild = $matches | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
}
if (-not $msbuild) {
    $candidate = 'C:\Program Files (x86)\Microsoft Visual Studio\2019\BuildTools\MSBuild\Current\Bin\MSBuild.exe'
    if (Test-Path -LiteralPath $candidate) {
        $msbuild = $candidate
    }
}
if (-not $msbuild) {
    throw 'Visual Studio MSBuild was not found.'
}

& $msbuild (Join-Path $PSScriptRoot 'tests\FreefallWin.Tests.csproj') /t:Rebuild /p:Configuration=Release /nologo /v:minimal
if ($LASTEXITCODE -ne 0) {
    throw "Test compilation failed with exit code $LASTEXITCODE."
}

$testExecutable = Join-Path $PSScriptRoot 'tests\bin\Release\FreefallWin.Tests.exe'
& $testExecutable
if ($LASTEXITCODE -ne 0) {
    throw "Safety checks failed with exit code $LASTEXITCODE."
}
