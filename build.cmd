@echo off
rem Baut LuefterPilot als einzelne EXE nach .\publish (braucht ein .NET SDK ab Version 8).
cd /d "%~dp0"
rem Tests auch ohne .NET-8-Runtime ausfuehren (z. B. nur .NET 11 SDK installiert)
set DOTNET_ROLL_FORWARD=Major
dotnet test tests\LuefterPilot.Tests\LuefterPilot.Tests.csproj -c Release || goto :fehler
rem Native DLLs (WPF) liegen neben der EXE statt in ihr: In der EXE eingebettet wuerden sie bei
rem jedem Start nach %%TEMP%%\.net entpackt, einen fuer jedes Programm beschreibbaren Ordner,
rem und von dort in den Admin-Prozess geladen.
if exist publish rmdir /s /q publish
dotnet publish src\LuefterPilot\LuefterPilot.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:DebugType=None -o publish || goto :fehler
echo.
echo Fertig: %~dp0publish\LuefterPilot.exe
if not "%LUEFTERPILOT_NOPAUSE%"=="1" pause
exit /b 0
:fehler
echo Build fehlgeschlagen.
if not "%LUEFTERPILOT_NOPAUSE%"=="1" pause
exit /b 1
