@echo off
chcp 65001 >nul
setlocal

echo.
echo  =============================================
echo   PINGER DESKTOP - Windows EXE Derleyici
echo  =============================================
echo.

powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1" %*
if %ERRORLEVEL% NEQ 0 (
  echo.
  echo [HATA] Derleme basarisiz oldu. .NET 8 SDK kurulu oldugundan emin olun.
  pause
  exit /b 1
)

echo.
pause
endlocal
exit /b 0
