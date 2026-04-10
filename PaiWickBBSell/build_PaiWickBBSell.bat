@echo off
echo ========================================
echo  PaiWickBBSell v1.0 - Build und Deploy
echo ========================================
cd /d F:\Documents\ATASIndicator\PaiWickBBSell

dotnet build -c Release

if %ERRORLEVEL% EQU 0 (
    copy /Y "bin\Release\net10.0-windows\PaiWickBBSell.dll" "C:\Users\Bernd Schweigert\AppData\Roaming\ATAS\Indicators\"
    echo.
    echo ✅ Build und Deploy erfolgreich!
    echo DLL kopiert nach ATAS\Indicators\
) else (
    echo.
    echo ❌ Build FEHLER - bitte Log pruefen!
)
echo.
pause
