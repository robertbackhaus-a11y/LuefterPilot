@echo off
rem Entfernt LuefterPilot, Autostart und Startmenue-Eintrag. Die Konfiguration bleibt erhalten.
set LUEFTERPILOT_PAUSE=1
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0uninstall.ps1" %*
