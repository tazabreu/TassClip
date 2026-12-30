@echo off
setlocal
set "D=%LOCALAPPDATA%\TassClip"
if not exist "%D%" mkdir "%D%"
"%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /codepage:65001 /resource:"%~dp0Mobile.html",Mobile.html /win32icon:"%~dp0TassClip.ico" /out:"%D%\TassClip.exe" "%~dp0TassClip.cs" "%~dp0HistoryWindow.cs" "%~dp0Transfers.cs" "%~dp0PairCode.cs" "%~dp0Setup.cs"
if errorlevel 1 goto fail
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v TassClip /t REG_SZ /d "\"%D%\TassClip.exe\" --tray" /f
if errorlevel 1 goto fail
start "" "%D%\TassClip.exe" --setup
echo Confira o pareamento na bandeja. Leia o guia antes de ativar a conexao.
where tailscale.exe >nul 2>&1
if errorlevel 1 (
 echo Instale o Tailscale no PC e no iPhone e entre na mesma conta.
 echo https://tailscale.com/download
 pause
 exit /b 0
)
tailscale serve status
echo Se a porta 8443 ja estiver configurada, escolha N.
choice /c SN /m "Ativar Tailscale Serve privado na porta 8443"
if errorlevel 2 exit /b 0
tailscale serve --bg --https=8443 http://127.0.0.1:49361
pause
exit /b
:fail
echo Falha na instalacao. Feche o TassClip antes de reinstalar.
pause
exit /b 1


