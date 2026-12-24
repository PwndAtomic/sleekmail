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
    echo Verplaats de map naar bijvoorbeeld C:\SleekMail en start build-setup.bat opnieuw.
    pause
    exit /b 1
)

echo ============================================================
echo  SleekMail-installatieprogramma maken
echo ============================================================
echo.
echo [1/3] SleekMail bouwen...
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
if not exist "publish\SleekMail.exe" (
    echo [FOUT] publish\SleekMail.exe is niet gevonden na het bouwen.
    pause
    exit /b 1
)

echo [2/3] Installatiebestanden voorbereiden...
if not exist "Setup\payload" mkdir "Setup\payload"
copy /y "publish\SleekMail.exe" "Setup\payload\SleekMail.exe" >nul
if errorlevel 1 (
    echo [FOUT] Kon SleekMail.exe niet kopieren naar Setup\payload.
    pause
    exit /b 1
)

echo [3/3] Setup-programma bouwen (dit kan een paar minuten duren)...
if exist "setup-output" rmdir /s /q "setup-output"
dotnet publish "Setup\SleekMail.Setup.csproj" -c Release -o "setup-output" > setup-log.txt 2>&1
if errorlevel 1 (
    echo.
    echo [SETUP-BUILD MISLUKT] Foutregels uit setup-log.txt:
    echo ------------------------------------------------------------
    findstr /I /C:": error " /C:"error :" setup-log.txt
    echo ------------------------------------------------------------
    echo Volledige uitvoer: setup-log.txt
    pause
    exit /b 1
)
if not exist "setup-output\SleekMail-Setup.exe" (
    echo [FOUT] setup-output\SleekMail-Setup.exe is niet gevonden na het bouwen.
    pause
    exit /b 1
)

copy /y "setup-output\SleekMail-Setup.exe" "SleekMail-Setup.exe" >nul

echo.
echo ============================================================
echo [GELUKT] Installatieprogramma: %~dp0SleekMail-Setup.exe
echo.
echo Kopieer alleen dit ene bestand naar de andere computer en
echo dubbelklik erop. Er is geen .NET of andere software nodig;
echo ontbreekt WebView2, dan wordt die automatisch geinstalleerd.
echo ============================================================
echo.
pause
