@echo off
setlocal

set PROJECT_DIR=F:\Documents\ATASIndicator\HvnLvnLevelsWH
set CSPROJ=%PROJECT_DIR%\HvnLvnLevelsWH.csproj
set OUTPUT=%PROJECT_DIR%\bin\Release
set ATAS_DIR=%LOCALAPPDATA%\O.T.S\ATAS\Indicators

echo.
echo  ╔══════════════════════════════════════╗
echo  ║   HvnLvnLevelsWH Builder  v1.0-WH   ║
echo  ╚══════════════════════════════════════╝
echo.

if not exist "%CSPROJ%" (
    echo  [FEHLER] Projektdatei nicht gefunden:
    echo           %CSPROJ%
    echo.
    echo  Bitte HvnLvnLevelsWH.csproj in denselben Ordner kopieren!
    pause
    exit /b 1
)

echo  [BUILD] Kompiliere HvnLvnLevelsWH ...
echo.
dotnet build "%CSPROJ%" -c Release --nologo
echo.

if errorlevel 1 (
    echo  [FEHLER] Kompilierung fehlgeschlagen!
    pause
    exit /b 1
)

for /r "%OUTPUT%" %%f in (HvnLvnLevelsWH.dll) do set DLL_PATH=%%f

if not defined DLL_PATH (
    echo  [FEHLER] DLL nicht gefunden unter %OUTPUT%
    pause
    exit /b 1
)

echo  [FOUND] DLL: %DLL_PATH%

if not exist "%ATAS_DIR%" (
    echo  [WARN] ATAS-Indikatorenordner nicht gefunden:
    echo         %ATAS_DIR%
    echo  Bitte DLL manuell kopieren:
    echo         %DLL_PATH%
) else (
    echo  [COPY] Kopiere DLL nach ATAS ...
    copy /Y "%DLL_PATH%" "%ATAS_DIR%\HvnLvnLevelsWH.dll"
    echo  [OK]   DLL erfolgreich installiert.
)

echo.
echo  ═══════════════════════════════════════════════════
echo   Fertig! Indikator in ATAS neu laden:
echo   Indikatoren-Manager ^> HVN/LVN Levels WH
echo  ═══════════════════════════════════════════════════
echo.
pause
