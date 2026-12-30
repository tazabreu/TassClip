$ErrorActionPreference='Stop'
$check=Start-Process "$PSScriptRoot\TassClip.exe" --smoke -Wait -PassThru -WindowStyle Hidden
if($check.ExitCode -ne 0){throw "History test failed"}
Write-Host "History OK"
$p=Start-Process "$PSScriptRoot\TassClip.exe" --test -PassThru -WindowStyle Hidden
try {
 Start-Sleep -Milliseconds 600
 if($p.HasExited){throw "Startup failed"}
 $url='http://127.0.0.1:49362/clip'
 $headers=@{Authorization='Bearer fixture'}
 $sample="São Paulo 🏃🏾`nhttps://example.com/?a=1&b=2"
 function Check-Status($method,$body,$expected,$auth){
   $res=Invoke-WebRequest $url -Method $method -Body $body -Headers $auth -SkipHttpErrorCheck -NoProxy
   if($res.StatusCode -ne $expected){throw $res.StatusCode}
   Write-Host "$method $expected OK"
   $res.Content
 }
 Check-Status GET $null 401 @{}
 Check-Status POST ([Text.Encoding]::UTF8.GetBytes($sample)) 200 $headers
 if((Check-Status GET $null 200 $headers) -cne $sample){throw 'Mismatch'}
 Check-Status POST ([byte[]]::new(65537)) 413 $headers
 Check-Status POST ([byte[]](65,0)) 400 $headers
 $url="http://127.0.0.1:49362/"
 if((Check-Status GET $null 200 @{}) -notmatch "TassClip"){throw "Web"}
 $url+="pair"
 if((Check-Status POST $null 200 @{Authorization="Bearer pair-test"}) -ne "fixture"){throw "Pair"}
 Check-Status POST $null 401 @{Authorization="Bearer pair-test"}
 $url="http://127.0.0.1:49362/file"
 $headers["X-Name"]="foto.png"
 $bytes=[IO.File]::ReadAllBytes("$PSScriptRoot\TassClip.png")
 Check-Status POST $bytes 200 $headers
 $reply=Invoke-WebRequest $url -Headers $headers -NoProxy
 if(![Linq.Enumerable]::SequenceEqual[byte]($bytes,$reply.Content)){throw "File mismatch"}
 Check-Status GET $null 404 $headers
 Write-Host "File OK"
} finally {if(!$p.HasExited){$p.Kill()}}


