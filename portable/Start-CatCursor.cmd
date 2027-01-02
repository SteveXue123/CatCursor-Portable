@echo off
setlocal
set "REGKEY=HKCU\Software\CatCursor"
if not exist "%~dp0CatCursor.exe" goto missing
reg query "%REGKEY%" /v CursorStyle >nul 2>&1
if not errorlevel 1 goto launch
rem First run on this Windows account: recommended portable defaults.
reg add "%REGKEY%" /v FpsCap /t REG_DWORD /d 165 /f >nul
reg add "%REGKEY%" /v CursorStyle /t REG_DWORD /d 4 /f >nul
reg add "%REGKEY%" /v DotFill /t REG_DWORD /d 0 /f >nul
reg add "%REGKEY%" /v DotBorder /t REG_DWORD /d 16777215 /f >nul
reg add "%REGKEY%" /v DotFillDiameter /t REG_DWORD /d 14 /f >nul
reg add "%REGKEY%" /v DotBorderWidth /t REG_DWORD /d 2 /f >nul
reg add "%REGKEY%" /v DotDiameter /t REG_DWORD /d 18 /f >nul
:launch
start "" "%~dp0CatCursor.exe"
exit /b 0
:missing
echo CatCursor.exe is missing. Please extract the whole ZIP folder first.
pause
exit /b 1
