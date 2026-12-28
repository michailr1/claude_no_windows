@echo off
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /codepage:65001 /nologo /target:winexe /platform:x64 /optimize+ /out:MiniBrowser.exe /reference:System.Windows.Forms.dll /reference:System.Drawing.dll MiniBrowser.cs
exit /b %errorlevel%
