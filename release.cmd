@echo off
rem Baut LuefterPilot (mit Tests) und packt release\LuefterPilot-<Version>.zip.
cd /d "%~dp0"
set LUEFTERPILOT_NOPAUSE=1
call build.cmd || goto :fehler
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\release.ps1" || goto :fehler
pause
exit /b 0
:fehler
echo Release fehlgeschlagen.
pause
exit /b 1
