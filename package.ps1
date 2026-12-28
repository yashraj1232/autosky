$ErrorActionPreference = 'Stop'

& (Join-Path $PSScriptRoot 'build.ps1')
if ($LASTEXITCODE -ne 0) {
    throw "Build failed with exit code $LASTEXITCODE."
}

$distDirectory = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Path $distDirectory -Force | Out-Null
$appPath = Join-Path $PSScriptRoot 'build\Release\FreefallWin.exe'
$readmePath = Join-Path $PSScriptRoot 'README.md'

$zipPath = Join-Path $distDirectory 'FreefallWin-0.1.0-win-x64.zip'
if (Test-Path -LiteralPath $zipPath) {
    Remove-Item -LiteralPath $zipPath -Force
}
Compress-Archive -Path $appPath, $readmePath -DestinationPath $zipPath -CompressionLevel Optimal
$hash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
$hashPath = $zipPath + '.sha256'
Set-Content -LiteralPath $hashPath -Value ($hash + '  ' + [System.IO.Path]::GetFileName($zipPath)) -Encoding ASCII

Write-Output "Package: $zipPath"
Write-Output "SHA-256: $hash"
