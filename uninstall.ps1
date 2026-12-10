<#
  Entfernt LüfterPilot: beendet das Programm, entfernt Autostart und Startmenü-Eintrag
  und löscht die installierte EXE.

    uninstall.cmd                     (ruft dieses Skript mit Administratorrechten auf)
    uninstall.ps1 [-Ziel <Ordner>] [-MitKonfiguration]

  Die Konfiguration %AppData%\LuefterPilot bleibt erhalten, außer mit -MitKonfiguration.
#>
param(
    [switch]$Pause,
    [string]$Ziel,
    [switch]$MitKonfiguration
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'scripts\gemeinsam.ps1')
Assert-Admin -Skript $PSCommandPath -Argumente $PSBoundParameters

$bestehend = Get-AutostartPfad
if (-not $Ziel) {
    if ($bestehend) { $Ziel = Split-Path $bestehend -Parent }
    else { $Ziel = Join-Path $env:ProgramFiles 'LuefterPilot' }
}
$exe = Join-Path $Ziel 'LuefterPilot.exe'

# 1. Beenden (Lüfter gehen an das BIOS zurück)
$werkzeug = if (Test-Path $exe) { $exe } else { Join-Path $PSScriptRoot 'publish\LuefterPilot.exe' }
Stop-LuefterPilot -Exe $werkzeug

# 2. Autostart entfernen: Aufgabe, Run-Einträge, Autostart-Ordner
if (Test-Path $werkzeug) {
    try { Invoke-LuefterPilot -Exe $werkzeug -Argument '--autostart-aus' } catch { Write-Warning $_ }
}
Remove-AutostartReste
Write-Host "  Autostart entfernt."

# 3. Startmenü-Eintrag
Remove-Verknuepfung
Write-Host "  Startmenü-Eintrag entfernt."

# 4. EXE und mitinstallierte DLLs löschen, den Ordner nur, wenn er danach leer ist
$liste = Join-Path $Ziel $script:Dateiliste
$namen = @('LuefterPilot.exe')
if (Test-Path -LiteralPath $liste) {
    # nur reine Dateinamen, nie Pfade
    $namen += Get-Content -LiteralPath $liste | Where-Object { $_ -and $_ -notmatch '[\\/:]' -and $_ -ne '..' }
}
foreach ($name in $namen | Select-Object -Unique) {
    $datei = Join-Path $Ziel $name
    if (Test-Path -LiteralPath $datei -PathType Leaf) { Remove-Item -LiteralPath $datei -Force }
}
Write-Host "  LüfterPilot-Dateien in $Ziel gelöscht."
if ((Test-Path $Ziel) -and -not (Get-ChildItem $Ziel -Force | Select-Object -First 1)) {
    Remove-Item $Ziel -Force
    Write-Host "  Leeren Ordner $Ziel entfernt."
} elseif (Test-Path $Ziel) {
    Write-Host "  $Ziel enthält noch andere Dateien und bleibt stehen." -ForegroundColor Yellow
}

# 5. Konfiguration
$konfig = Join-Path $env:APPDATA 'LuefterPilot'
if ($MitKonfiguration -and (Test-Path $konfig)) {
    Remove-Item $konfig -Recurse -Force
    Write-Host "  Konfiguration $konfig gelöscht."
} elseif (Test-Path $konfig) {
    Write-Host "  Konfiguration bleibt erhalten: $konfig"
}
Write-Host ""
Write-Host "LüfterPilot ist entfernt. Die Lüfter steuert wieder das BIOS." -ForegroundColor Green
Pause-WennDoppelklick
