@echo off
setlocal
cd /d "%~dp0"

where dotnet >nul 2>&1
if errorlevel 1 (
    echo [FOUT] dotnet niet gevonden. Installeer de .NET 8 SDK: https://dotnet.microsoft.com/download/dotnet/8.0
    pause
    exit /b 1
)

echo "%~dp0"| findstr /R "[;,]" >nul
if not errorlevel 1 (
    echo [FOUT] De mapnaam bevat een komma of puntkomma, dat kan MSBuild niet aan ^(MSB1006^).
    echo Verplaats de map naar bijvoorbeeld C:\SleekMail en start build.bat opnieuw.
    pause
    exit /b 1
)

echo SleekMail wordt gebouwd en gepubliceerd...
dotnet publish "SleekMail.csproj" -c Release > build-log.txt 2>&1

if errorlevel 1 (
    echo.
    echo [BUILD MISLUKT] Foutregels uit build-log.txt:
    echo ------------------------------------------------------------
    findstr /I /C:": error " /C:"error :" build-log.txt
    echo ------------------------------------------------------------
    echo Volledige uitvoer: build-log.txt
    pause
    exit /b 1
)

echo.
echo [GELUKT] Resultaat: publish\SleekMail.exe
pause
