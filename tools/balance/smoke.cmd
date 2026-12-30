@echo off
setlocal
cd /d "%~dp0"
set "OUT=%~dp0..\..\Builds\BalanceReports\smoke-%RANDOM%-%RANDOM%"
python balance.py "%OUT%" --mode 1v1 --pairs 1 --scale 1.5
set "STATUS=%ERRORLEVEL%"
echo Report: "%OUT%\report.md"
if exist "%OUT%\report.md" start "" notepad.exe "%OUT%\report.md"
pause
exit /b %STATUS%
