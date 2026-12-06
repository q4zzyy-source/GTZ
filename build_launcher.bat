@echo off
rem Rebuilds "GTZ Launcher.exe" from Launcher\GTZLauncher.cs using the built-in .NET Framework compiler.
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /codepage:65001 /optimize+ /out:"GTZ Launcher.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll Launcher\GTZLauncher.cs
if errorlevel 1 (echo Build FAILED & pause & exit /b 1)
echo OK: GTZ Launcher.exe
