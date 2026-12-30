$ErrorActionPreference="Stop"
Set-Location -LiteralPath $PSScriptRoot
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /codepage:65001 /win32icon:TassClip.ico /resource:Mobile.html,Mobile.html /out:TassClip.exe TassClip.cs HistoryWindow.cs Transfers.cs PairCode.cs Setup.cs
if($LASTEXITCODE){throw "Build failed"}
./Test.ps1
Copy-Item TassClip.exe TassClip-Setup.exe -Force
Compress-Archive -Path TassClip.exe,TassClip-Setup.exe,Guia.txt,README.md,LICENSE -DestinationPath TassClip-1.0.0.zip -Force
(Get-FileHash TassClip-1.0.0.zip).Hash+"  TassClip-1.0.0.zip" | Set-Content SHA256SUMS.txt -Encoding ascii
