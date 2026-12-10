<#
  Installiert bzw. aktualisiert LüfterPilot und richtet den Autostart ein.

    install.cmd                       (ruft dieses Skript mit Administratorrechten auf)
    install.ps1 [-Ziel <Ordner>] [-OhneAutostart] [-NichtStarten]

  Zielordner: -Ziel, sonst der Ordner der bestehenden Autostart-Aufgabe, sonst
  %ProgramFiles%\LuefterPilot. Die Konfiguration in %AppData%\LuefterPilot bleibt unberührt.
#>
param(
    [switch]$Pause,
    [string]$Ziel,
    [switch]$OhneAutostart,
    [switch]$NichtStarten
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'scripts\gemeinsam.ps1')
Assert-Admin -Skript $PSCommandPath -Argumente $PSBoundParameters

$quelle = Join-Path $PSScriptRoot 'publish\LuefterPilot.exe'
if (-not (Test-Path $quelle)) {
    Fehler "Keine $quelle gefunden. Zuerst build.cmd ausführen."
}

$bestehend = Get-AutostartPfad
if (-not $Ziel) {
    if ($bestehend) { $Ziel = Split-Path $bestehend -Parent }
    else { $Ziel = Join-Path $env:ProgramFiles 'LuefterPilot' }
}
$Ziel = [IO.Path]::GetFullPath($Ziel)
$exe = Join-Path $Ziel 'LuefterPilot.exe'
Write-Host "LüfterPilot wird nach $Ziel installiert."

# 1. Laufende Instanz sauber beenden (Lüfter gehen an das BIOS zurück)
Stop-LuefterPilot -Exe $quelle

# 2. Ordner absichern, dann EXE und native DLLs kopieren
New-Item -ItemType Directory -Force -Path $Ziel | Out-Null
if (-not (Test-InProgramFiles $Ziel)) {
    Protect-Ordner $Ziel
    Write-Host "  Rechte von $Ziel eingeschränkt: nur Administratoren dürfen dort schreiben."
}
$dateien = Get-ChildItem -LiteralPath (Split-Path $quelle -Parent) -File |
    Where-Object { $_.Extension -in '.exe', '.dll' }
foreach ($d in $dateien) { Copy-Item -LiteralPath $d.FullName -Destination (Join-Path $Ziel $d.Name) -Force }
Set-Content -LiteralPath (Join-Path $Ziel $script:Dateiliste) -Value (@($dateien.Name) + $script:Dateiliste) -Encoding UTF8
Write-Host "  $($dateien.Count) Dateien kopiert ($((Get-Item $exe).VersionInfo.ProductVersion))."

# 3. Verknüpfung im Startmenü
New-Verknuepfung -Ziel $exe
Write-Host "  Startmenü-Eintrag angelegt."

# 4. Autostart: genau eine Aufgabe „LuefterPilot“, alte Einträge werden entfernt
if ($OhneAutostart) {
    Invoke-LuefterPilot -Exe $exe -Argument '--autostart-aus'
    Write-Host "  Autostart ausgeschaltet."
} else {
    Invoke-LuefterPilot -Exe $exe -Argument '--autostart-ein'
    Write-Host "  Autostart eingerichtet (Aufgabenplanung, beim Anmelden, ohne UAC-Abfrage)."
}

# 5. Alte Installation an anderem Ort melden (nicht löschen)
if ($bestehend -and -not [string]::Equals($bestehend, $exe, 'OrdinalIgnoreCase') -and (Test-Path $bestehend)) {
    Write-Host ""
    Write-Host "Hinweis: Die bisherige EXE $bestehend wird nicht mehr gestartet und kann gelöscht werden." -ForegroundColor Yellow
}

# 6. Starten
if (-not $NichtStarten) {
    Start-Process -FilePath $exe -ArgumentList '--minimized' -WorkingDirectory $Ziel
    Write-Host "  LüfterPilot gestartet (Infobereich)."
}
Write-Host ""
Write-Host "Fertig." -ForegroundColor Green
Pause-WennDoppelklick
