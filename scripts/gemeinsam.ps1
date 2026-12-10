# Gemeinsame Funktionen für install.ps1 und uninstall.ps1
$script:Aufgabe = 'LuefterPilot'
$script:Verknuepfung = Join-Path ([Environment]::GetFolderPath('Programs')) 'LüfterPilot.lnk'
# Liste der installierten Dateien im Installationsordner (für uninstall.ps1)
$script:Dateiliste = 'LuefterPilot.dateien.txt'

function Fehler([string]$Text) {
    Write-Host $Text -ForegroundColor Red
    Pause-WennDoppelklick
    exit 1
}

function Pause-WennDoppelklick {
    if ($Pause -or $env:LUEFTERPILOT_PAUSE -eq '1') { Read-Host 'Enter zum Schließen' | Out-Null }
}

function Assert-Admin([string]$Skript, $Argumente) {
    $id = [Security.Principal.WindowsIdentity]::GetCurrent()
    if ((New-Object Security.Principal.WindowsPrincipal $id).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { return }
    $liste = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$Skript`"")
    foreach ($k in $Argumente.Keys) {
        $v = $Argumente[$k]
        if ($v -is [switch] -or $v -is [bool]) { if ($v) { $liste += "-$k" } }
        else { $liste += "-$k"; $liste += "`"$v`"" }
    }
    if ($liste -notcontains '-Pause') { $liste += '-Pause' }  # Admin-Fenster offen halten
    Start-Process powershell.exe -Verb RunAs -ArgumentList $liste
    exit 0
}

# EXE, auf die die Autostart-Aufgabe zeigt, oder $null
function Get-AutostartPfad {
    $t = Get-ScheduledTask -TaskName $script:Aufgabe -TaskPath '\' -ErrorAction SilentlyContinue
    if (-not $t) { return $null }
    $pfad = $t.Actions | Where-Object { $_.Execute } | Select-Object -First 1 -ExpandProperty Execute
    if ($pfad) { return $pfad.Trim().Trim('"') }
    return $null
}

function Invoke-LuefterPilot([string]$Exe, [string]$Argument) {
    $p = Start-Process -FilePath $Exe -ArgumentList $Argument -Wait -PassThru
    if ($p.ExitCode -ne 0) { throw "$Exe $Argument meldet Fehler $($p.ExitCode)" }
}

# Beendet LüfterPilot sauber. Ältere Versionen ohne --beenden muss man über das Tray-Menü beenden.
function Stop-LuefterPilot([string]$Exe) {
    if (-not (Get-Process LuefterPilot -ErrorAction SilentlyContinue)) { return }
    Write-Host "  LüfterPilot läuft, wird beendet ..."
    if (Test-Path $Exe) {
        $p = Start-Process -FilePath $Exe -ArgumentList '--beenden' -Wait -PassThru
        if ($p.ExitCode -eq 0) { Start-Sleep -Milliseconds 500; return }
    }
    while (Get-Process LuefterPilot -ErrorAction SilentlyContinue) {
        Write-Host "  Bitte LüfterPilot über das Tray-Menü (Rechtsklick auf das Lüfter-Symbol) mit 'Beenden' schließen." -ForegroundColor Yellow
        Read-Host '  Danach Enter drücken' | Out-Null
    }
}

# Fallback, falls keine EXE mehr da ist: Aufgabe, Run-Einträge, Autostart-Ordner
function Remove-AutostartReste {
    Unregister-ScheduledTask -TaskName $script:Aufgabe -TaskPath '\' -Confirm:$false -ErrorAction SilentlyContinue
    foreach ($schluessel in 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run', 'HKLM:\Software\Microsoft\Windows\CurrentVersion\Run') {
        $k = Get-Item $schluessel -ErrorAction SilentlyContinue
        if (-not $k) { continue }
        foreach ($name in $k.GetValueNames()) {
            if ("$($k.GetValue($name))" -like '*LuefterPilot.exe*') { Remove-ItemProperty -Path $schluessel -Name $name -ErrorAction SilentlyContinue }
        }
    }
    foreach ($ordner in [Environment]::GetFolderPath('Startup'), [Environment]::GetFolderPath('CommonStartup')) {
        Get-ChildItem $ordner -Filter '*.lnk' -ErrorAction SilentlyContinue |
            Where-Object { $_.Name -like 'LuefterPilot*' -or $_.Name -like 'LüfterPilot*' } |
            Remove-Item -Force -ErrorAction SilentlyContinue
    }
}

# Liegt der Ordner unter Program Files, sind die geerbten Rechte schon richtig.
function Test-InProgramFiles([string]$Ordner) {
    foreach ($basis in $env:ProgramFiles, ${env:ProgramFiles(x86)}) {
        if ($basis -and $Ordner.StartsWith($basis.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)) { return $true }
    }
    return $false
}

# Die Autostart-Aufgabe startet die EXE mit Administratorrechten ohne UAC-Abfrage. Darf ein
# normales Programm den Ordner beschreiben (Standard bei Ordnern direkt unter C:\), könnte es
# die EXE oder eine DLL austauschen und so Administratorrechte bekommen. Darum: Besitzer
# Administratoren, Vollzugriff nur Administratoren und SYSTEM, Benutzer lesen und ausführen.
function Protect-Ordner([string]$Ordner) {
    $admins = New-Object Security.Principal.SecurityIdentifier 'S-1-5-32-544'
    $acl = New-Object Security.AccessControl.DirectorySecurity
    $acl.SetAccessRuleProtection($true, $false)
    $acl.SetOwner($admins)
    foreach ($eintrag in @(('S-1-5-32-544', 'FullControl'), ('S-1-5-18', 'FullControl'), ('S-1-5-32-545', 'ReadAndExecute'))) {
        $sid = New-Object Security.Principal.SecurityIdentifier $eintrag[0]
        $acl.AddAccessRule((New-Object Security.AccessControl.FileSystemAccessRule($sid, $eintrag[1], 'ContainerInherit,ObjectInherit', 'None', 'Allow')))
    }
    Set-Acl -LiteralPath $Ordner -AclObject $acl
    # Vorhandene Dateien: Besitzer Administratoren, nur noch geerbte Rechte
    if (Get-ChildItem -LiteralPath $Ordner -Force | Select-Object -First 1) {
        & icacls.exe (Join-Path $Ordner '*') /setowner '*S-1-5-32-544' /T /C /Q | Out-Null
        & icacls.exe (Join-Path $Ordner '*') /reset /T /C /Q | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "icacls meldet Fehler $LASTEXITCODE" }
    }
}

function New-Verknuepfung([string]$Ziel) {
    $shell = New-Object -ComObject WScript.Shell
    $lnk = $shell.CreateShortcut($script:Verknuepfung)
    $lnk.TargetPath = $Ziel
    $lnk.WorkingDirectory = Split-Path $Ziel -Parent
    $lnk.Description = 'Lüftersteuerung'
    $lnk.Save()
}

function Remove-Verknuepfung {
    foreach ($ordner in [Environment]::GetFolderPath('Programs'), [Environment]::GetFolderPath('CommonPrograms')) {
        Get-ChildItem $ordner -Filter '*.lnk' -ErrorAction SilentlyContinue |
            Where-Object { $_.Name -like 'LuefterPilot*' -or $_.Name -like 'LüfterPilot*' } |
            Remove-Item -Force -ErrorAction SilentlyContinue
    }
}
