# Packt publish\ zusammen mit Installationsskripten und Doku in release\LuefterPilot-<Version>.zip.
# Aufruf über release.cmd (baut vorher mit Tests).
$ErrorActionPreference = 'Stop'
$wurzel = Split-Path $PSScriptRoot -Parent
$exe = Join-Path $wurzel 'publish\LuefterPilot.exe'
if (-not (Test-Path $exe)) { throw "Keine $exe gefunden. Zuerst build.cmd ausführen." }

$version = (Get-Item $exe).VersionInfo.ProductVersion -replace '\+.*$', ''
$name = "LuefterPilot-$version"
$ausgabe = Join-Path $wurzel 'release'
$stufe = Join-Path $ausgabe $name
$zip = Join-Path $ausgabe "$name.zip"

if (Test-Path $stufe) { Remove-Item $stufe -Recurse -Force }
if (Test-Path $zip) { Remove-Item $zip -Force }
New-Item -ItemType Directory -Force -Path (Join-Path $stufe 'publish') | Out-Null

Get-ChildItem (Join-Path $wurzel 'publish') -File | Where-Object { $_.Extension -in '.exe', '.dll' } |
    Copy-Item -Destination (Join-Path $stufe 'publish')
foreach ($datei in 'install.cmd', 'install.ps1', 'uninstall.cmd', 'uninstall.ps1', 'README.md', 'CHANGELOG.md',
                   'LICENSE', 'NOTICE', 'config-maximus-z790-mora.json') {
    Copy-Item (Join-Path $wurzel $datei) -Destination $stufe
}
Copy-Item (Join-Path $wurzel 'scripts') -Destination $stufe -Recurse
Copy-Item (Join-Path $wurzel 'docs') -Destination $stufe -Recurse
Remove-Item (Join-Path $stufe 'scripts\release.ps1') -Force

Compress-Archive -Path (Join-Path $stufe '*') -DestinationPath $zip
Remove-Item $stufe -Recurse -Force
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash
Write-Host ""
Write-Host "Release: $zip" -ForegroundColor Green
Write-Host "SHA256:  $hash"
