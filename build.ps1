$ErrorActionPreference = 'Stop'

$project = Join-Path $PSScriptRoot 'FreefallWin.csproj'
$vswhere = 'C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild = $null

if (Test-Path -LiteralPath $vswhere) {
    $matches = & $vswhere -latest -products '*' -find 'MSBuild\**\Bin\MSBuild.exe'
    $msbuild = $matches | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
}

if (-not $msbuild) {
    $candidates = @(
        'C:\Program Files\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\MSBuild.exe',
        'C:\Program Files (x86)\Microsoft Visual Studio\2019\BuildTools\MSBuild\Current\Bin\MSBuild.exe'
    )
    $msbuild = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
}

if (-not $msbuild) {
    throw 'Visual Studio MSBuild was not found. Install Visual Studio Build Tools with .NET Framework build support.'
}

& $msbuild $project /t:Rebuild /p:Configuration=Release /nologo /v:minimal
if ($LASTEXITCODE -ne 0) {
    throw "MSBuild failed with exit code $LASTEXITCODE."
}

Write-Output "Built: $(Join-Path $PSScriptRoot 'build\Release\FreefallWin.exe')"
