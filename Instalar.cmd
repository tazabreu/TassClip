@echo off
setlocal
set "D=%LOCALAPPDATA%\TassClip"
if not exist "%D%" mkdir "%D%"
"%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /codepage:65001 /r:System.Web.Extensions.dll /resource:"%~dp0Mobile.html",Mobile.html /win32icon:"%~dp0TassClip.ico" /out:"%D%\TassClip.exe" "%~dp0TassClip.cs" "%~dp0HistoryWindow.cs" "%~dp0Transfers.cs" "%~dp0PairCode.cs" "%~dp0PairWindow.cs" "%~dp0Tailscale.cs" "%~dp0Setup.cs"
if errorlevel 1 goto fail
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v TassClip /t REG_SZ /d "\"%D%\TassClip.exe\" --tray" /f
if errorlevel 1 goto fail
start "" "%D%\TassClip.exe" --setup
echo TassClip instalado. A janela de pareamento guia os proximos passos.
exit /b 0
:fail
echo Falha na instalacao. Feche o TassClip antes de reinstalar.
pause
exit /b 1


