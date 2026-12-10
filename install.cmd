@echo off
rem Installiert bzw. aktualisiert LuefterPilot aus publish\ (vorher build.cmd ausfuehren).
set LUEFTERPILOT_PAUSE=1
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0install.ps1" %*
