@echo off
rem Forditas Windowson, a Windowsba beepitett forditoval. Nem kell hozza telepiteni semmit.
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist ki mkdir ki
"%CSC%" /nologo /codepage:65001 /optimize+ /platform:anycpu /target:winexe /win32icon:src\ikon.ico /win32manifest:src\app.manifest /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Management.dll /out:ki\UsbVizsgalo.exe src\*.cs
if errorlevel 1 (echo Hiba a forditas kozben. & pause & exit /b 1)
echo Kesz: ki\UsbVizsgalo.exe
pause
