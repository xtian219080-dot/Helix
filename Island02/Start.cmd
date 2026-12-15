@echo off
setlocal
cd /d "%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" goto fail
"%CSC%" /nologo /codepage:65001 /target:winexe /platform:x64 /out:HelixIsland02.exe /r:System.Net.Http.dll /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll Island.cs
if errorlevel 1 goto fail
start "" /wait HelixIsland02.exe --test
if errorlevel 1 goto fail
if /I "%~1"=="test" exit /b 0
start "" HelixIsland02.exe
exit /b 0
:fail
echo Build or test failed. Check .NET Framework 4.8 and close HelixIsland02.
if /I not "%~1"=="test" pause
exit /b 1
