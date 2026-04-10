@echo off
setlocal


REM  build_pinbarprowh.bat
REM  Kompiliert PinBarProWH und kopiert die DLL nach ATAS
REM  Voraussetzung: PinBarProWH.csproj liegt im selben Verzeichnis

set PROJECT_DIR=F:\Documents\AtasIndicator\PinBarProWH
set CSPROJ=%PROJECT_DIR%\PinBarProWH.csproj
set OUTPUT=%PROJECT_DIR%\bin\Release
set ATAS_DIR=%APPDATA%\ATAS\Indicators

REM --- Prüfen ob .csproj vorhanden -------------------------------------
if not exist "%CSPROJ%" (
    echo  [FEHLER] Projektdatei nicht gefunden:
    echo           %CSPROJ%
    echo.
    echo  Bitte PinBarProWH.csproj in denselben Ordner kopieren!
    pause
    exit /b 1
)

REM --- Kompilieren ------------------------------------------------------
echo  [BUILD] Kompiliere PinBarProWH ...
echo.
dotnet build "%CSPROJ%" -c Release --nologo
echo.

if errorlevel 1 (
    echo  [FEHLER] Kompilierung fehlgeschlagen!
    pause
    exit /b 1
)

REM --- DLL nach ATAS kopieren ------------------------------------------
if not exist "%ATAS_DIR%" (
    echo  [WARN] ATAS-Indicatorordner nicht gefunden:
    echo         %ATAS_DIR%
    echo  Bitte DLL manuell kopieren aus:
    echo         %OUTPUT%\PinBarProWH.dll
) else (
    echo  [COPY] Kopiere DLL nach ATAS ...
    copy /Y "%OUTPUT%\PinBarProWH.dll" "%ATAS_DIR%\PinBarProWH.dll"
    echo  [OK]   DLL erfolgreich installiert.
)

echo.
echo   Fertig! Indikator in ATAS neu laden:
echo   Indikatoren-Manager ^> PinBarProWH – PaiMei

echo.
pause
