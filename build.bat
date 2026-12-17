@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (echo .NET Framework compiler not found & pause & exit /b 1)
"%CSC%" /nologo /target:winexe /codepage:65001 /win32icon:Factoria.ico /out:Factoria.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.Security.dll Factoria.cs Lightbox.cs Server.cs Announcements.cs AudioDuck.cs Jaam.cs Etryvoga.cs SmartSources.cs
if errorlevel 1 (pause & exit /b 1)
"%CSC%" /nologo /target:winexe /codepage:65001 /win32icon:Factoria.ico /out:Factoria_Setup.exe /r:System.Windows.Forms.dll /resource:Factoria.exe,Factoria.exe Setup.cs
if errorlevel 1 (pause & exit /b 1)
echo Factoria_Setup.exe created.
pause
