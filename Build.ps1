$ErrorActionPreference="Stop"
Set-Location -LiteralPath $PSScriptRoot
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /codepage:65001 /r:System.Web.Extensions.dll /win32icon:TassClip.ico /resource:Mobile.html,Mobile.html /out:TassClip.exe TassClip.cs HistoryWindow.cs Transfers.cs PairCode.cs PairWindow.cs Tailscale.cs Setup.cs
if($LASTEXITCODE){throw "Build failed"}
./Test.ps1
$ver=(Get-Item "$PSScriptRoot\TassClip.exe").VersionInfo.FileVersion
$parts=$ver.Split('.')
$sem="$($parts[0]).$($parts[1]).$($parts[2])"
$zip="TassClip-$sem.zip"
Copy-Item TassClip.exe TassClip-Setup.exe -Force
Compress-Archive -Path TassClip.exe,TassClip-Setup.exe,Guia.html,README.md,LICENSE -DestinationPath $zip -Force
(Get-FileHash $zip).Hash+"  $zip" | Set-Content SHA256SUMS.txt -Encoding ascii
