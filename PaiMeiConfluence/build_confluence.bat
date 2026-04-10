@echo off
setlocal EnableDelayedExpansion
title PaiMei Confluence – Build ^& Deploy


set PROJECT_DIR=F:\Documents\ATASIndicator\PaiMeiConfluence
set OUTPUT_DLL=%PROJECT_DIR%\bin\Release\PaiMeiConfluence.dll
set ATAS_DIR=%USERPROFILE%\AppData\Roaming\ATAS\Indicators


echo.
echo.


echo  [1/4] Prüfe Projektordner...
if not exist "%PROJECT_DIR%" (
    echo.
    echo  FEHLER: Projektordner nicht gefunden:
    echo  %PROJECT_DIR%
    echo.
    echo  Bitte Ordner anlegen und folgende Dateien hineinkopieren:
    echo    - WyckoffSignals.cs
    echo    - PrevCandleLevels.cs
    echo    - ImbalanceLevelsWH.cs
    echo    - PinBarProWH.cs
    echo    - ConfluenceStrategy.cs
    echo    - PaiMeiConfluence.csproj
    echo.
    pause
    exit /b 1
)

echo  [2/4] Prüfe .NET SDK...
dotnet --version >nul 2>&1
if %ERRORLEVEL% neq 0 (
    echo.
    echo  FEHLER: .NET SDK nicht gefunden!
    echo  Bitte installieren: https://dotnet.microsoft.com/download
    echo.
    pause
    exit /b 1
)
for /f "tokens=*" %%v in ('dotnet --version') do set DOTNET_VER=%%v
echo         .NET SDK: !DOTNET_VER!

:: ═══════════════════════════════════════════════════════
::  BUILD
:: ═══════════════════════════════════════════════════════

echo.
echo  [3/4] Kompiliere...
echo  ─────────────────────────────────────────────────
echo.

cd /d "%PROJECT_DIR%"
dotnet build PaiMeiConfluence.csproj -c Release --nologo

if %ERRORLEVEL% neq 0 (
    echo.
    echo  ─────────────────────────────────────────────────
    echo  FEHLER beim Kompilieren! Siehe Meldungen oben.
    echo.
    pause
    exit /b 1
)

echo.
echo  ─────────────────────────────────────────────────
echo  Kompilierung erfolgreich!

:: ═══════════════════════════════════════════════════════
::  DEPLOY
:: ═══════════════════════════════════════════════════════

echo.
echo  [4/4] Kopiere DLL nach ATAS...

if not exist "%ATAS_DIR%" (
    echo         Erstelle Zielordner...
    mkdir "%ATAS_DIR%"
)

copy /Y "%OUTPUT_DLL%" "%ATAS_DIR%\PaiMeiConfluence.dll" >nul
if %ERRORLEVEL% neq 0 (
    echo.
    echo  WARNUNG: Kopieren fehlgeschlagen. Bitte manuell kopieren:
    echo  Von: %OUTPUT_DLL%
    echo  Nach: %ATAS_DIR%\PaiMeiConfluence.dll
    echo.
) else (
    echo         DLL erfolgreich deployed nach:
    echo         %ATAS_DIR%\PaiMeiConfluence.dll
)

:: ═══════════════════════════════════════════════════════
::  FERTIG
:: ═══════════════════════════════════════════════════════

echo.
echo  ╔══════════════════════════════════════════════╗
echo  ║   FERTIG!                                    ║
echo  ║                                              ║
echo  ║   Nächste Schritte in ATAS:                  ║
echo  ║   1. Indikatoren-Liste aktualisieren         ║
echo  ║   2. "PaiMei Confluence Strategy" suchen     ║
echo  ║   3. Auf Chart ziehen und konfigurieren      ║
echo  ╚══════════════════════════════════════════════╝
echo.
pause
