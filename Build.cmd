@echo off
setlocal
cd /d "%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
"%CSC%" /nologo /target:winexe /win32icon:Wrecklemetry.ico /optimize+ /out:Wrecklemetry.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll Analysis.cs LapViews.cs Pino.cs Wrecklemetry.cs Program.cs
if errorlevel 1 exit /b 1
if /i not "%~1"=="test" exit /b 0
set "TESTDIR=Checks\Run-%RANDOM%-%RANDOM%"
mkdir "%TESTDIR%" || exit /b 1
start "" /wait Wrecklemetry.exe --self-test "%TESTDIR%"
if errorlevel 1 (
    type "%TESTDIR%\check.txt"
    exit /b 1
)
type "%TESTDIR%\check.txt"
