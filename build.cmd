@echo off
rem Baut LuefterPilot als einzelne EXE nach .\publish (braucht ein .NET SDK ab Version 8).
cd /d "%~dp0"
rem Tests auch ohne .NET-8-Runtime ausfuehren (z. B. nur .NET 11 SDK installiert)
set DOTNET_ROLL_FORWARD=Major
dotnet test tests\LuefterPilot.Tests\LuefterPilot.Tests.csproj -c Release || goto :fehler
dotnet publish src\LuefterPilot\LuefterPilot.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish || goto :fehler
echo.
echo Fertig: %~dp0publish\LuefterPilot.exe
pause
exit /b 0
:fehler
echo Build fehlgeschlagen.
pause
exit /b 1
